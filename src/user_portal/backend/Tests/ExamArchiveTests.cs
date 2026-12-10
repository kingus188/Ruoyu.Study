using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Http;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class ExamArchiveTests
{
    [Fact]
    public async Task PhotoUploadForwardsTheIntactMultipartOnlyAfterOwnershipCheck()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        var exam = Guid.NewGuid();
        var path = $"/api/students/{student}/exams/{exam}";
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        factory.OriginalsConfiguration["SharedOriginals:PortalKey"] = "fixture-key-for-exam-archive-with-32-bytes";
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        using var denied = new MultipartFormDataContent { { new StringContent("a"), "title" } };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsync($"/api/students/{Guid.NewGuid()}/exams/{exam}", denied)).StatusCode);
        Assert.Empty(factory.Originals.Calls);
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Midterm"), "title" },
            { new ByteArrayContent([1, 2, 3]), "pages", "original.png" }
        };
        var expected = await form.ReadAsByteArrayAsync();
        factory.Originals.Respond = async (request, ct) =>
        {
            Assert.Equal(path, request.RequestUri!.AbsolutePath);
            Assert.Equal(expected, await request.Content!.ReadAsByteArrayAsync(ct));
            return AiTutorFactory.Response("""{"success":true}""");
        };
        (await client.PutAsync(path, form)).EnsureSuccessStatusCode();
        Assert.Single(factory.Originals.Calls);
        Assert.Empty(factory.Emenda.Invocations);
    }

    [Fact]
    public async Task ExplicitAnalysisBindsVerifiedPagesBeforeStartingAndResumesOnRetry()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid().ToString();
        var path = $"/api/students/{student}/exams/{Guid.NewGuid()}";
        factory.Students.Add(new StudentInfo { Id = student });
        factory.OriginalsConfiguration["SharedOriginals:PortalKey"] = "fixture-key-for-exam-archive-with-32-bytes";
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        var job = new EmendaJob(Guid.NewGuid(), student, 8, "AwaitingStart", 0, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, [], []);
        var bound = false;
        factory.Originals.Respond = (request, _) =>
        {
            var route = request.RequestUri!.AbsolutePath;
            if (route == path)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { data = new { pageCount = 2, analysisJob = bound ? job.Id : (Guid?)null } }) });
            if (route.StartsWith(path + "/pages/"))
                return Task.FromResult(AiTutorFactory.Response(route[^1].ToString(), media: "image/png"));
            Assert.Equal(path + "/analysis/" + job.Id, route);
            bound = true;
            return Task.FromResult(AiTutorFactory.Response("""{"success":true}"""));
        };
        factory.Emenda.Setup(x => x.UploadAsync(student, It.IsAny<IReadOnlyList<IFormFile>>(), It.IsAny<CancellationToken>()))
            .Returns(async (string _, IReadOnlyList<IFormFile> files, CancellationToken ct) =>
            {
                using var bytes = new MemoryStream();
                foreach (var file in files) await file.CopyToAsync(bytes, ct);
                Assert.Equal("12", Encoding.UTF8.GetString(bytes.ToArray()));
                return job;
            });
        factory.Emenda.Setup(x => x.GetJobAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(job with { Status = "Queued" });
        factory.Emenda.Setup(x => x.StartAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(() =>
        {
            Assert.True(bound);
            return job with { Status = "Queued" };
        });
        (await client.PostAsync(path + "/analysis", null)).EnsureSuccessStatusCode();
        (await client.PostAsync(path + "/analysis", null)).EnsureSuccessStatusCode();
        factory.Emenda.Verify(x => x.UploadAsync(student, It.IsAny<IReadOnlyList<IFormFile>>(), It.IsAny<CancellationToken>()), Times.Once);
        factory.Emenda.Verify(x => x.StartAsync(job.Id, It.IsAny<CancellationToken>()), Times.Once);
    }
}
