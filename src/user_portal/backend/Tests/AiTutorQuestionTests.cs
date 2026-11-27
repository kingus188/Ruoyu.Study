using Emenda.HttpContracts;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class AiTutorQuestionTests
{
    private const string Student = "11111111-1111-1111-1111-111111111111";
    private const string Image = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC";
    private static AiTutorFactory Factory()
    {
        var f = new AiTutorFactory(); f.Students.Add(new StudentInfo { Id = Student }); return f;
    }
    private static AiTutorLearningLeases.Lease Open(AiTutorFactory factory)
    {
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "account-canary")], "fixture")) };
        return factory.Services.GetRequiredService<AiTutorLearningLeases>().Open(context, Student, default);
    }
    private static HttpRequestMessage Prepare(string token, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/ai-tutor/learning/questions/prepare")
        { Content = JsonContent.Create(body ?? new { image = Image, regions = new[] { new { x1 = 0, y1 = 0, x2 = 1000, y2 = 1000 } } }) };
        request.Headers.Add(AiTutorLearningLeases.Header, token); return request;
    }

    [Fact]
    public async Task Preparation_ReturnsCompleteSourceRegionWithoutWritingAnyLearningRecord()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        using var response = await client.SendAsync(Prepare(lease.Token));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var image = Assert.Single(json.RootElement.GetProperty("images").EnumerateArray());
        Assert.Equal(1, image.GetProperty("width").GetInt32()); Assert.Equal(1, image.GetProperty("height").GetInt32());
        Assert.StartsWith("data:image/jpeg;base64,", image.GetProperty("image").GetString());
        Assert.Empty(f.Uploads.Invocations); Assert.Empty(f.Mistakes.Invocations);
        f.Students.Clear(); using var revoked = await client.SendAsync(Prepare(lease.Token)); Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
    }

    [Theory]
    [InlineData("{\"x1\":0,\"y1\":0,\"x2\":1001,\"y2\":1000}")]
    [InlineData("{\"x1\":0,\"y1\":0,\"x2\":0,\"y2\":1000}")]
    [InlineData("{\"x1\":\"bad\",\"y1\":0,\"x2\":1000,\"y2\":1000}")]
    public async Task Preparation_RejectsInvalidRegions(string region)
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        using var request = Prepare(lease.Token);
        request.Content = new StringContent("{\"image\":" + JsonSerializer.Serialize(Image) + ",\"regions\":[" + region + "]}", Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request); Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Preparation_RejectsBrowserAndExpiredCapabilitiesBeforeReadingImage()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        using var unknown = await client.SendAsync(Prepare(new string('a', 64))); Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        using var browser = Prepare(lease.Token); browser.Headers.Add("Origin", "https://browser.invalid");
        using var rejected = await client.SendAsync(browser); Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        lease.Dispose(); using var closed = await client.SendAsync(Prepare(lease.Token)); Assert.Equal(HttpStatusCode.Unauthorized, closed.StatusCode);
    }

    [Fact]
    public async Task ClearWaitsForTheCollectionBarrierAndBusyClearDoesNotStopTasks()
    {
        using var f = Factory(); f.CollectMistakes = true; using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AiTutorFactory.Token());
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"error\":{\"code\":\"CONVERSATION_BUSY\",\"message\":\"Busy\"}}", 409));
        using var busy = await client.DeleteAsync($"/api/ai-tutor/tutoring/conversations?studentId={Student}");
        Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode); Assert.Empty(f.Collections.Calls);
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"deletedCount\":1}"));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Collections.Respond = async (request, ct) =>
        {
            Assert.Equal("/api/mistakes/conversation-collections/stop", request.RequestUri!.AbsolutePath);
            Assert.Equal(new string('c', 64), request.Headers.GetValues("X-Question-Collection-Key").Single());
            entered.SetResult(); await release.Task.WaitAsync(ct);
            return AiTutorFactory.Response("{\"success\":true,\"data\":{\"stopped\":true}}");
        };
        var clear = client.DeleteAsync($"/api/ai-tutor/tutoring/conversations?studentId={Student}");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(3)); Assert.False(clear.IsCompleted); release.SetResult();
        using var result = await clear; Assert.Equal(HttpStatusCode.OK, result.StatusCode);
    }

    [Fact]
    public async Task ClearReportsPartialCompletionWhenTaskStopCannotBeConfirmed()
    {
        using var f = Factory(); f.CollectMistakes = true; using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AiTutorFactory.Token());
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"deletedCount\":1}"));
        f.Collections.Respond = (_, _) => throw new HttpRequestException("Lost stop response");
        using var response = await client.DeleteAsync($"/api/ai-tutor/tutoring/conversations?studentId={Student}");
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode); Assert.Contains("QUESTION_STOP_FAILED", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task History_ProjectsSourceBasedMetadataAndDropsUnknownPrivateFields()
    {
        using var f = Factory(); using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AiTutorFactory.Token());
        var id = "22222222-2222-4222-8222-222222222222";
        var question = new { id, subject = 2, statement = "x+1=3", sourcePositions = new[] { 0 }, assetIds = Array.Empty<string>(), outcome = "unknown", knowledgePoints = Array.Empty<string>() };
        var message = new { role = "user", content = "Explain x+1=3", position = 0,
            meta = new { version = 1, status = "prepared", PRIVATE = "hidden", problems = new[] { question } } };
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(JsonSerializer.Serialize(new {
            id, title = "Question", createdAt = "2026-11-05T00:00:00Z", updatedAt = "2026-11-05T00:00:00Z",
            messages = new[] { message }
        })));
        using var response = await client.GetAsync($"/api/ai-tutor/tutoring/conversations/{id}?studentId={Student}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(); Assert.Contains("meta", body); Assert.Contains("sourcePositions", body); Assert.DoesNotContain("PRIVATE", body);
    }

    [Fact]
    public async Task CompleteAutomaticSnapshotsAreReadableButInactiveSnapshotsRemainHidden()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        var id = Guid.NewGuid().ToString("D");
        var item = new Ruoyu.Study.MistakeBff.HttpClients.MistakeItemDto { Id = id, StudentId = Student, Subject = 2,
            CreatedAt = "2026-11-18T00:00:00Z", ConversationActive = true,
            ReviewStatus = Ruoyu.Study.MistakeBff.HttpClients.MistakeReviewStatus.PendingReview,
            ConversationSource = new Emenda.HttpContracts.ConversationQuestionSnapshot { Statement = "2 + 2?", StudentAttempt = new(0, "5", null), Evidence = "2 + 2 = 4" },
            SourceKind = Ruoyu.Study.MistakeBff.HttpClients.MistakeSourceKind.Conversation,
            Content = new() { Version = 1, Statement = "2 + 2?", StudentAnswer = "5", Evidence = "2 + 2 = 4" } };
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(id, Moq.It.IsAny<CancellationToken>())).ReturnsAsync(item);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/ai-tutor/learning/mistakes/{id}");
        request.Headers.Add(AiTutorLearningLeases.Header, lease.Token);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(); Assert.Contains("2 + 2?", body); Assert.Contains("automatic", body);
        item.ConversationActive = false;
        using var second = new HttpRequestMessage(HttpMethod.Get, $"/api/ai-tutor/learning/mistakes/{id}");
        second.Headers.Add(AiTutorLearningLeases.Header, lease.Token);
        using var denied = await client.SendAsync(second); Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
    }

    [Theory]
    [InlineData(403, 404)]
    [InlineData(404, 404)]
    [InlineData(503, 502)]
    public async Task StatusMapsEmptyProviderFailureWithoutLeakingOrThrowing(int upstream, int expected)
    {
        using var f = Factory(); f.CollectMistakes = true; using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        f.Collections.Respond = (_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)upstream));
        using var response = await client.GetAsync($"/api/ai-tutor/tutoring/question-operations/{Guid.NewGuid()}?studentId={Student}");
        Assert.Equal((HttpStatusCode)expected, response.StatusCode);
    }

    [Theory]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(503)]
    public async Task ClearReportsPartialCompletionWhenStopHasEmptyFailureBody(int upstream)
    {
        using var f = Factory(); f.CollectMistakes = true; using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"deletedCount\":1}"));
        f.Collections.Respond = (_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)upstream));
        using var response = await client.DeleteAsync($"/api/ai-tutor/tutoring/conversations?studentId={Student}");
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("QUESTION_STOP_FAILED", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AnalysisConflictTellsTutorToRereadChangedEvidence()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        var id = Guid.NewGuid().ToString("D");
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(new Ruoyu.Study.MistakeBff.HttpClients.MistakeItemDto {
            Id = id, StudentId = Student, ReviewStatus = Ruoyu.Study.MistakeBff.HttpClients.MistakeReviewStatus.Confirmed });
        f.Collections.Respond = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict) { Content = new StringContent("not JSON") });
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/ai-tutor/learning/mistakes/{id}/analysis") {
            Content = JsonContent.Create(new { evidenceHash = new string('a', 64), version = 1, model = "high", content = "Explanation" }) };
        request.Headers.Add(AiTutorLearningLeases.Header, lease.Token);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("EVIDENCE_CHANGED", await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain("OUTCOME_UNKNOWN", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void OrdinaryLearningReadsDoNotExposeAnAnalysisForOutdatedEvidence()
    {
        var source = new Emenda.HttpContracts.ConversationQuestionSnapshot { Statement = "2 + 2 = ?", StudentAttempt = new(0, "5", null), Evidence = "2 + 2 = 4" };
        var item = new Ruoyu.Study.MistakeBff.HttpClients.MistakeItemDto { Id = Guid.NewGuid().ToString("D"), Subject = 2,
            ReviewStatus = Ruoyu.Study.MistakeBff.HttpClients.MistakeReviewStatus.Confirmed, RootCause = "Original" };
        item.ConversationSource = source with { Analysis = new(source.EvidenceHash(item.Subject, (int)item.ReviewStatus, item.RootCause, []), 1, "high", "Previous model explanation") };
        var valid = JsonSerializer.SerializeToElement(AiTutorMistakeReader.Detail(item));
        Assert.Equal(JsonValueKind.Object, valid.GetProperty("storedAnalysis").ValueKind);
        item.RootCause = "Teacher correction";
        var changed = JsonSerializer.SerializeToElement(AiTutorMistakeReader.Detail(item));
        Assert.Equal(JsonValueKind.Null, changed.GetProperty("storedAnalysis").ValueKind);
    }
}
