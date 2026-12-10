using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class AiTutorLearningTests
{
    private const string Student = "11111111-1111-1111-1111-111111111111";
    private const string Item = "22222222-2222-2222-2222-222222222222";
    private static AiTutorFactory Factory()
    {
        var factory = new AiTutorFactory();
        factory.Students.Add(new StudentInfo { Id = Student, Name = "Synthetic student", Grade = 7 });
        return factory;
    }
    private static MistakeItemDto Mistake(string? student = null) => new()
    {
        Id = Item, StudentId = student ?? Student, Subject = 2, ReviewStatus = MistakeReviewStatus.Confirmed,
        CreatedAt = "2026-11-02T16:01:00Z", RootCause = "Existing analysis",
        ReviewerId = "PRIVATE-REVIEWER", SourceUploadId = "PRIVATE-UPLOAD", SourceKind = MistakeSourceKind.Legacy,
        SourceRegions = [new() { SourceImagePath = "mistakes/private/test.png", BoundingBox = new() { X1 = 0, Y1 = 0, X2 = 1, Y2 = 1 } }],
        Content = new() { Version = 1, Images = [new() { Path = "mistakes/private/test.png", Role = MistakeSourceKind.QuestionRole, Box = [0, 0, 1, 1] }] }
    };
    private static AiTutorLearningLeases.Lease Open(AiTutorFactory factory, CancellationToken ct = default, bool expired = false)
    {
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim("sub", "account-canary"), new Claim("exp", DateTimeOffset.UtcNow.AddMinutes(expired ? -1 : 5).ToUnixTimeSeconds().ToString())], "fixture")) };
        context.Request.Headers.Authorization = "Bearer " + AiTutorFactory.Token();
        return factory.Services.GetRequiredService<AiTutorLearningLeases>().Open(context, Student, ct);
    }
    private static HttpRequestMessage Tool(string path, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/ai-tutor/learning/mistakes" + path);
        request.Headers.Add(AiTutorLearningLeases.Header, token);
        return request;
    }
    private static void List(AiTutorFactory f, MistakeItemPageResult value)
        => f.Mistakes.Setup(m => m.GetMistakeItemListAsync(Student, It.IsAny<int>(), 0, MistakeReviewStatus.LearnerVisible,
            It.IsAny<int>(), 20, It.IsAny<CancellationToken>())).ReturnsAsync(value);

    [Fact]
    public async Task TutorCannotSubmitAMistakeWithAnActiveLearningToken()
    {
        using var f = Factory();
        using var client = f.CreateClient();
        using var lease = Open(f);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AiTutorFactory.Token());
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/ai-tutor/learning/mistakes");
        request.Headers.Add(AiTutorLearningLeases.Header, lease.Token);
        request.Content = System.Net.Http.Json.JsonContent.Create(new
        {
            image = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC"
        });
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Empty(f.Uploads.Invocations);
        Assert.Empty(f.Mistakes.Invocations);
    }

    [Fact]
    public async Task Capabilities_AreRequiredActiveBoundedAndRevocable()
    {
        using var f = Factory(); using var client = f.CreateClient();
        List(f, new MistakeItemPageResult());
        using var lease = Open(f);
        using var cancelled = new CancellationTokenSource(); using var dead = Open(f, cancelled.Token); cancelled.Cancel();
        using var expired = Open(f, expired: true);
        foreach (var token in new[] { new string('f', 64), dead.Token, expired.Token })
        {
            using var response = await client.SendAsync(Tool("", token));
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        Assert.Empty(f.Mistakes.Invocations);
        using (var browser = Tool("", lease.Token))
        {
            browser.Headers.Add("Origin", "https://browser.example");
            using var response = await client.SendAsync(browser); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        for (var i = 0; i < 12; i++)
        {
            using var response = await client.SendAsync(Tool("", lease.Token)); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        using var over = await client.SendAsync(Tool("", lease.Token)); Assert.Equal(HttpStatusCode.Unauthorized, over.StatusCode);
        using var fresh = Open(f); f.Students.Clear();
        using var denied = await client.SendAsync(Tool("", fresh.Token)); Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(12, f.Mistakes.Invocations.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ClosingCapability_CancelsAlreadyAdmittedRead(bool cooperativeReader)
    {
        using var f = Factory(); using var client = f.CreateClient();
        using var operation = new CancellationTokenSource(); using var lease = Open(f, operation.Token);
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>()))
            .Returns(async (string _, CancellationToken ct) =>
            {
                started.TrySetResult(ct);
                if (cooperativeReader) await Task.Delay(Timeout.Infinite, ct);
                else await finish.Task;
                return Mistake();
            });
        var pending = client.SendAsync(Tool("/" + Item, lease.Token));
        try
        {
            var reading = await started.Task.WaitAsync(TimeSpan.FromSeconds(3));
            lease.Dispose();
            Assert.True(reading.IsCancellationRequested, "Closing a capability must cancel reads already admitted with that capability.");
            finish.TrySetResult();
            using var response = await pending.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        }
        finally
        {
            operation.Cancel();
            finish.TrySetResult();
            using var response = await pending.WaitAsync(TimeSpan.FromSeconds(3));
        }
    }

    [Fact]
    public async Task Detail_IsSelectedStudentScopedAndProjectsOnlyLearningData()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ReturnsAsync(Mistake());
        using var response = await client.SendAsync(Tool("/" + Item, lease.Token));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Existing analysis", body); Assert.Contains("mistake:" + Item, body);
        Assert.DoesNotContain("PRIVATE", body); Assert.DoesNotContain("private/test", body); Assert.DoesNotContain("studentId", body);
        using var parsed = JsonDocument.Parse(body); Assert.Equal(JsonValueKind.Null, parsed.RootElement.GetProperty("questionText").ValueKind);
        // The picture role comes from content.images[i].role: a legacy picture is the question itself.
        Assert.Equal("question", parsed.RootElement.GetProperty("images")[0].GetProperty("kind").GetString());
        // Content that does not describe the regions one to one is an upstream defect and is not projected.
        var mismatched = Mistake(); mismatched.Content.Images[0].Path = "mistakes/private/other.png";
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ReturnsAsync(mismatched);
        using var rejected = await client.SendAsync(Tool("/" + Item, lease.Token)); Assert.NotEqual(HttpStatusCode.OK, rejected.StatusCode);
        // Even another student linked to this same account cannot enter the selected student's turn.
        f.Students.Add(new StudentInfo { Id = "other" });
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ReturnsAsync(Mistake("other"));
        using var foreign = await client.SendAsync(Tool("/" + Item, lease.Token)); Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        var pending = Mistake(); pending.ReviewStatus = MistakeReviewStatus.PendingReview;
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ReturnsAsync(pending);
        using var unconfirmed = await client.SendAsync(Tool("/" + Item, lease.Token)); Assert.Equal(HttpStatusCode.NotFound, unconfirmed.StatusCode);
    }

    [Fact]
    public async Task List_FiltersBeijingDatesAndExposesPaginationWithoutInventingEmptyResults()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        var item = Mistake();
        List(f, new MistakeItemPageResult { Items = [item], PageMeta = new() { TotalPages = 3 } });
        using var response = await client.SendAsync(Tool("?subject=2&fromDate=2026-11-03&toDate=2026-11-03", lease.Token));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Single(body.RootElement.GetProperty("items").EnumerateArray()); Assert.Equal(2, body.RootElement.GetProperty("nextPage").GetInt32());
        item.CreatedAt = "2026-11-03T16:01:00Z";
        using var page = await client.SendAsync(Tool("?subject=2&fromDate=2026-11-03&toDate=2026-11-03", lease.Token));
        using var partial = JsonDocument.Parse(await page.Content.ReadAsStringAsync());
        Assert.Empty(partial.RootElement.GetProperty("items").EnumerateArray()); Assert.Equal(2, partial.RootElement.GetProperty("nextPage").GetInt32());
        item.StudentId = "other";
        using var badScope = await client.SendAsync(Tool("?subject=2", lease.Token)); Assert.Equal(HttpStatusCode.BadGateway, badScope.StatusCode);
    }

    [Theory]
    [InlineData("?subject=99")]
    [InlineData("?fromDate=not-a-date")]
    [InlineData("?fromDate=2026-11-04&toDate=2026-11-03")]
    [InlineData("?page=0")]
    public async Task InvalidQueries_DoNotReachMistake(string query)
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        using var response = await client.SendAsync(Tool(query, lease.Token));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Empty(f.Mistakes.Invocations);
    }

    [Fact]
    public async Task Failures_AreSafeAndNotEmptySuccess()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ThrowsAsync(new HttpRequestException("PRIVATE URL credential"));
        using var response = await client.SendAsync(Tool("/" + Item, lease.Token));
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode); Assert.DoesNotContain("PRIVATE", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SourceEntry_RequiresLoginAndSelectedStudentOwnership()
    {
        using var f = Factory(); using var client = f.CreateClient();
        var path = $"/api/ai-tutor/tutoring/mistakes/{Item}?studentId={Student}";
        using var anonymous = await client.GetAsync(path); Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AiTutorFactory.Token());
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ReturnsAsync(Mistake());
        using var own = await client.GetAsync(path); Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Contains("/api/image?path=", await own.Content.ReadAsStringAsync());
        var extraction = Mistake();
        extraction.SourceKind = MistakeSourceKind.Extraction; extraction.Content.Statement = "Retained question";
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ReturnsAsync(extraction);
        using var protectedSource = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, protectedSource.StatusCode);
        var protectedBody = await protectedSource.Content.ReadAsStringAsync();
        Assert.Contains($"/api/mistake/{Item}/images/0?studentId={Student}", protectedBody);
        Assert.DoesNotContain("/api/image?path=", protectedBody);
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ReturnsAsync(Mistake("other"));
        using var foreign = await client.GetAsync(path); Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task Chat_IssuesCapabilityOnlyDuringOperationAndKeepsLoginCredentialsLocal()
    {
        using var f = Factory(); using var client = f.CreateClient(); string? token = null;
        var login = AiTutorFactory.Token();
        List(f, new MistakeItemPageResult());
        f.Mistakes.Setup(m => m.GetMistakeItemListAsync(Student, 0, 0, MistakeReviewStatus.LearnerVisible, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakeItemPageResult());
        f.Handler.Respond = async (request, ct) =>
        {
            token = request.Headers.GetValues(AiTutorLearningLeases.Header).Single();
            Assert.False(request.Headers.Contains("Authorization"));
            using var read = await client.SendAsync(Tool("", token), ct);
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            var response = AiTutorFactory.Response("event: text\ndata: {\"text\":\"answer\"}\n\n", media: "text/event-stream");
            response.Headers.Add("X-Conversation-Id", Item); response.Headers.Add("X-Execution-Id", "33333333-3333-3333-3333-333333333333");
            return response;
        };
        using var chat = new HttpRequestMessage(HttpMethod.Post, "/api/ai-tutor/tutoring/chat?studentId=" + Student);
        chat.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login);
        chat.Content = new StringContent("{\"messages\":[{\"role\":\"user\",\"content\":\"Review mistakes\"}]}", Encoding.UTF8, "application/json");
        using var result = await client.SendAsync(chat); Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.NotNull(token); Assert.DoesNotContain(token, Assert.Single(f.Handler.Calls).Body);
        using var after = await client.SendAsync(Tool("", token)); Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task Image_ReadsOnlyOwnedSourceAndReturnsOriginalBytesWithoutSignedUrl()
    {
        using var f = Factory(); using var client = f.CreateClient(); using var lease = Open(f);
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ReturnsAsync(Mistake());
        f.Mistakes.Setup(m => m.GetPresignedUrlAsync("mistakes/private/test.png", 60, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakePresignedUrlResult { Url = "https://storage.fixture.test/signed?secret=PRIVATE" });
        f.Images.Respond = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(
            Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC")) });
        using var response = await client.SendAsync(Tool($"/{Item}/images/0", lease.Token));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(); Assert.DoesNotContain("PRIVATE", body);
        using var parsed = JsonDocument.Parse(body);
        var bytes = Convert.FromBase64String(parsed.RootElement.GetProperty("data").GetString()!);
        Assert.Equal("image/png", parsed.RootElement.GetProperty("mediaType").GetString());
        Assert.Equal("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC", Convert.ToBase64String(bytes));
        using var invalid = await client.SendAsync(Tool($"/{Item}/images/1", lease.Token)); Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Single(f.Images.Calls);
    }
}
