using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeReviewBff.Shared;

namespace Ruoyu.Study.Mistake.Service.Tests;

public sealed class LegacyReturnBffPostgresTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RealProducerHttpClientAndControllerOnlyReportDurableCompletionAsync(bool capturing)
    {
        await using var f = await SourceIntakeFixture.CreateAsync(sourceStrict: true);
        f.LegacyReturnsEnabled = true;
        var id = await LegacyReturnPostgresTests.ReadyAsync(f);
        await f.StartAsync();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Copy = (a,b) => f.Source.Files.CopyObjectAsync(a,b);
        if (capturing) f.BeforeRead = async _ => { entered.TrySetResult(); await release.Task; };
        else f.Copy = async (a,b) => { entered.TrySetResult(); await release.Task; await f.Source.Files.CopyObjectAsync(a,b); };
        var running = f.LegacyService().ReturnAsync(id, f.Actor.ToString(), "Reason", "", 7, 1);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
        f.Client!.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.Token("teacher"));
        var actual = new MistakeHttpClient(f.Client, NullLogger<MistakeHttpClient>.Instance);
        var resolver = new Mock<ISubjectResolver>();
        resolver.Setup(r => r.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns([1]);
        var controller = new MistakeReviewController(actual, new Mock<IStudentHttpClient>().Object, resolver.Object,
            NullLogger<MistakeReviewController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub",f.Actor.ToString()),new Claim("role","teacher")], "fixture")) } }
        };
        var request = new Ruoyu.Study.MistakeReviewBff.Shared.Models.ReviewMistakeItemRequest
            { Id = id.ToString(), ReviewStatus = 3, Subject = 1, Grade = 7, RootCause = "", ReturnReason = "Reason" };
        await VerifyAsync(false);
        release.SetResult(); Assert.True((await running).Success);
        await VerifyAsync(true);

        async Task VerifyAsync(bool completed)
        {
            var result = Assert.IsType<OkObjectResult>(await controller.ReviewItem(request, CancellationToken.None));
            var json = JsonSerializer.SerializeToElement(result.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.Equal(completed, json.GetProperty("success").GetBoolean());
            if (!completed) Assert.Equal("退回处理中，请稍后重试", json.GetProperty("message").GetString());
            var output = Environment.GetEnvironmentVariable("LEGACY_RETURN_UI_EVIDENCE");
            if (!string.IsNullOrEmpty(output)) { Directory.CreateDirectory(output); await File.WriteAllTextAsync(Path.Combine(output,completed ? "completed.json" : "pending.json"),json.GetRawText()); }
        }
    }
}
