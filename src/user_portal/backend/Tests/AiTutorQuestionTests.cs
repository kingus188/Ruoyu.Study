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
    public async Task ClearForwardsTutorResultsWithoutCallingTheMistakeService()
    {
        // Conversation collection was retired (Emenda mistake-http-v11): clearing history has no mistake task to stop.
        using var f = Factory(); using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AiTutorFactory.Token());
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"error\":{\"code\":\"CONVERSATION_BUSY\",\"message\":\"Busy\"}}", 409));
        using var busy = await client.DeleteAsync($"/api/ai-tutor/tutoring/conversations?studentId={Student}");
        Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode);
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"deletedCount\":1}"));
        using var cleared = await client.DeleteAsync($"/api/ai-tutor/tutoring/conversations?studentId={Student}");
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        f.Mistakes.VerifyNoOtherCalls();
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
    public async Task OnlyConfirmedMistakesAreReadable()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        var id = Guid.NewGuid().ToString("D");
        var item = new Ruoyu.Study.MistakeBff.HttpClients.MistakeItemDto { Id = id, StudentId = Student, Subject = 2,
            CreatedAt = "2026-11-18T00:00:00Z", RootCause = "Carried the wrong digit",
            ReviewStatus = Ruoyu.Study.MistakeBff.HttpClients.MistakeReviewStatus.Confirmed,
            SourceKind = Ruoyu.Study.MistakeBff.HttpClients.MistakeSourceKind.Legacy, Content = new() { Version = 1 } };
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(id, Moq.It.IsAny<CancellationToken>())).ReturnsAsync(item);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/ai-tutor/learning/mistakes/{id}");
        request.Headers.Add(AiTutorLearningLeases.Header, lease.Token);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Carried the wrong digit", await response.Content.ReadAsStringAsync());
        item.ReviewStatus = Ruoyu.Study.MistakeBff.HttpClients.MistakeReviewStatus.PendingReview;
        using var second = new HttpRequestMessage(HttpMethod.Get, $"/api/ai-tutor/learning/mistakes/{id}");
        second.Headers.Add(AiTutorLearningLeases.Header, lease.Token);
        using var denied = await client.SendAsync(second); Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/ai-tutor/tutoring/question-operations/{0}")]
    [InlineData("POST", "/api/ai-tutor/learning/mistakes/{0}/analysis")]
    public async Task RetiredCollectionAndAnalysisRoutesAreNotMapped(string method, string route)
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AiTutorFactory.Token());
        using var request = new HttpRequestMessage(new HttpMethod(method), string.Format(route, Guid.NewGuid()) + $"?studentId={Student}")
        { Content = method == "POST" ? JsonContent.Create(new { evidenceHash = new string('a', 64), version = 1, model = "high", content = "x" }) : null };
        request.Headers.Add(AiTutorLearningLeases.Header, lease.Token);
        using var response = await client.SendAsync(request);
        Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, response.StatusCode.ToString());
        f.Mistakes.VerifyNoOtherCalls();
    }

    [Fact]
    public void LearningDetailCarriesNoConversationEvidence()
    {
        var item = new Ruoyu.Study.MistakeBff.HttpClients.MistakeItemDto { Id = Guid.NewGuid().ToString("D"), Subject = 2,
            ReviewStatus = Ruoyu.Study.MistakeBff.HttpClients.MistakeReviewStatus.Confirmed, RootCause = "Original",
            Content = new() { Version = 1, Statement = "2 + 2 = ?" } };
        var detail = JsonSerializer.SerializeToElement(AiTutorMistakeReader.Detail(item));
        // questionText stays a required null member of the AI Tutor learning wire.
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("questionText").ValueKind);
        foreach (var name in new[] { "studentAttempt", "evidence", "referenceAnswer", "knowledgePoints", "evidenceHash", "storedAnalysis", "attempts" })
            Assert.False(detail.TryGetProperty(name, out _), name);
    }
}
