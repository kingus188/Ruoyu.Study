using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class AiTutorMistakeWriteTests
{
    private const string Student = "11111111-1111-1111-1111-111111111111";
    private const string Upload = "22222222-2222-2222-2222-222222222222";
    private const string Image = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC";
    private static AiTutorFactory Factory()
    {
        var factory = new AiTutorFactory();
        factory.Students.Add(new StudentInfo { Id = Student });
        factory.Uploads.Setup(client => client.StageImageAsync(It.IsAny<byte[]>(), "image/png", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StageImageResult { Success = true, StagingPath = "staging/PRIVATE/image" });
        factory.Uploads.Setup(client => client.UploadImagesByPathsAsync(Student, It.IsAny<List<string>>(), It.IsAny<List<string>>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadImagesResult { Success = true, Record = Record() });
        return factory;
    }
    private static UploadRecordDto Record(string student = Student) => new() { Id = Upload, StudentId = student, Status = 1 };
    private static AiTutorLearningLeases.Lease Open(AiTutorFactory factory, bool expired = false)
    {
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim("sub", "account-canary"), new Claim("exp", DateTimeOffset.UtcNow.AddMinutes(expired ? -1 : 5).ToUnixTimeSeconds().ToString())], "fixture")) };
        return factory.Services.GetRequiredService<AiTutorLearningLeases>().Open(context, Student, default);
    }
    private static HttpRequestMessage Save(string token, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/ai-tutor/learning/mistakes")
            { Content = JsonContent.Create(body ?? new { image = Image }) };
        request.Headers.Add(AiTutorLearningLeases.Header, token);
        return request;
    }

    [Fact]
    public async Task Save_UsesCanonicalStudentAndOriginalBytesAndReturnsPendingReceipt_OncePerImage()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        var image = Convert.FromBase64String(Image.Split(',')[1]);
        var hash = Convert.ToHexStringLower(SHA256.HashData(image));
        using var first = await client.SendAsync(Save(lease.Token));
        using var repeated = await client.SendAsync(Save(lease.Token));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode); Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        var body = await first.Content.ReadAsStringAsync();
        Assert.Contains("submitted", body); Assert.Contains("PENDING", body); Assert.DoesNotContain("PRIVATE", body);
        Assert.Equal("no-store", first.Headers.CacheControl?.ToString());
        f.Uploads.Verify(call => call.StageImageAsync(It.Is<byte[]>(bytes => bytes.SequenceEqual(image)), "image/png", It.IsAny<CancellationToken>()), Times.Once);
        f.Uploads.Verify(call => call.UploadImagesByPathsAsync(Student, It.Is<List<string>>(paths => paths.Single() == "staging/PRIVATE/image"),
            It.Is<List<string>>(hashes => hashes.Single() == hash), null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Save_RequiresActiveCapabilityAndCurrentAssociationBeforeReadingOrWriting()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f); using var expired = Open(f, expired: true);
        foreach (var token in new[] { new string('f', 64), expired.Token })
        {
            using var denied = await client.SendAsync(Save(token)); Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }
        using var browser = Save(lease.Token); browser.Headers.Add("Sec-Fetch-Site", "same-origin");
        using var rejected = await client.SendAsync(browser); Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        f.Students.Clear();
        using var revoked = await client.SendAsync(Save(lease.Token)); Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        Assert.Empty(f.Uploads.Invocations);
    }

    [Theory]
    [InlineData("{\"image\":\"https://private.invalid/image\"}")]
    [InlineData("{\"image\":\"data:image/png;base64,INVALID\"}")]
    [InlineData("{\"image\":\"data:image/png;base64,aGVsbG8=\"}")]
    [InlineData("{\"image\":\"data:image/jpeg;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC\"}")]
    [InlineData("{\"image\":\"data:image/png;base64,\"}")]
    [InlineData("{\"image\":null}")]
    [InlineData("{\"studentId\":\"other\",\"image\":\"x\"}")]
    [InlineData("{")]
    public async Task Save_RejectsInvalidImagesAndScopeOverridesBeforeSideEffects(string body)
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        using var request = Save(lease.Token); request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Empty(f.Uploads.Invocations);
    }

    [Fact]
    public async Task Duplicate_IsResolvedOnlyWithinTheSelectedStudentAndNeverCreatesAnotherSubmission()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        f.Uploads.Setup(call => call.UploadImagesByPathsAsync(Student, It.IsAny<List<string>>(), It.IsAny<List<string>>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadImagesResult { Success = false, Duplicates = [new() { ImageIndex = 0, UploadRecordId = Upload }] });
        f.Uploads.Setup(call => call.GetUploadRecordStrictAsync(Student, Upload, It.IsAny<CancellationToken>())).ReturnsAsync(Record());
        using var response = await client.SendAsync(Save(lease.Token));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Contains("already_submitted", await response.Content.ReadAsStringAsync());
        using var next = Open(f);
        f.Uploads.Setup(call => call.GetUploadRecordStrictAsync(Student, Upload, It.IsAny<CancellationToken>())).ReturnsAsync(Record("other"));
        using var foreign = await client.SendAsync(Save(next.Token)); Assert.Equal(HttpStatusCode.BadGateway, foreign.StatusCode);
    }

    [Fact]
    public async Task UnknownCommit_IsNotReportedAsSuccessOrRetriedWithinTheOperation()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        f.Uploads.Setup(call => call.UploadImagesByPathsAsync(Student, It.IsAny<List<string>>(), It.IsAny<List<string>>(), null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("PRIVATE upstream URL"));
        for (var index = 0; index < 2; index++)
        {
            using var response = await client.SendAsync(Save(lease.Token));
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync(); Assert.Contains("OUTCOME_UNKNOWN", body); Assert.DoesNotContain("PRIVATE", body);
        }
        f.Uploads.Verify(call => call.UploadImagesByPathsAsync(Student, It.IsAny<List<string>>(), It.IsAny<List<string>>(), null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Save_RejectsUnsupportedMediaAndOversizedBodiesBeforeStaging()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        using var wrongMedia = Save(lease.Token); wrongMedia.Content = new StringContent("image");
        using var unsupported = await client.SendAsync(wrongMedia); Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupported.StatusCode);
        using var tooLarge = Save(lease.Token); tooLarge.Content = new StringContent(new string('x', 6_100_001), Encoding.UTF8, "application/json");
        using var oversized = await client.SendAsync(tooLarge); Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);
        Assert.Empty(f.Uploads.Invocations);
    }

    [Fact]
    public async Task ClosingCapability_DuringCommitRejectsLateSuccessWithoutRetrying()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var committed = new TaskCompletionSource<UploadImagesResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Uploads.Setup(call => call.UploadImagesByPathsAsync(Student, It.IsAny<List<string>>(), It.IsAny<List<string>>(), null, It.IsAny<CancellationToken>()))
            .Returns(() => { entered.TrySetResult(); return committed.Task; });
        var saving = client.SendAsync(Save(lease.Token));
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            lease.Dispose(); committed.TrySetResult(new UploadImagesResult { Success = true, Record = Record() });
            using var response = await saving.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
            Assert.Contains("OUTCOME_UNKNOWN", await response.Content.ReadAsStringAsync());
            using var retry = await client.SendAsync(Save(lease.Token)); Assert.Equal(HttpStatusCode.Unauthorized, retry.StatusCode);
            f.Uploads.Verify(call => call.UploadImagesByPathsAsync(Student, It.IsAny<List<string>>(), It.IsAny<List<string>>(), null, It.IsAny<CancellationToken>()), Times.Once);
        }
        finally
        {
            committed.TrySetResult(new UploadImagesResult { Success = true, Record = Record() });
            using var response = await saving.WaitAsync(TimeSpan.FromSeconds(3));
        }
    }
}
