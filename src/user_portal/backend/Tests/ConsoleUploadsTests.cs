using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ruoyu.Study.AdminConsole.Testing;
using SignaCore.Client.AspNetCore;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

/// <summary>
/// Upload Record handling in the User Portal console (ADR-0030), against faked Student and
/// Mistake services. Assignment forwards the administrator's own session access token.
/// </summary>
public sealed class ConsoleUploadsTests : IDisposable
{
    private const string StudentId = "11111111-1111-1111-1111-111111111111";
    private const string RecordId = "22222222-2222-2222-2222-222222222222";
    private const string Revision = "33333333-3333-3333-3333-333333333333";
    private const string SessionKey = "test-session";
    private const string AdminAccessToken = "admin-access-token-canary";

    private readonly UploadsFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task List_AddsStudentNames_AndKeepsIdsWhenANameCannotBeRead()
    {
        const string unknown = "44444444-4444-4444-4444-444444444444";
        _factory.Student.Respond = r => r.RequestUri!.AbsolutePath switch
        {
            "/api/uploads" => Ok(new
            {
                items = new[] { Record(StudentId), Record(unknown), Record(StudentId) },
                totalCount = 3, page = 1, pageSize = 20,
            }),
            $"/api/students/{StudentId}" => Ok(new { id = StudentId, name = "小明", grade = 7, identityAccountIds = Array.Empty<string>(), createdAt = 1, updatedAt = 1 }),
            _ => Status(HttpStatusCode.NotFound),
        };

        using var response = await Admin(HttpMethod.Get, $"/api/console/uploads?status=1&studentId={StudentId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = (await Body(response)).GetProperty("data").GetProperty("items");
        Assert.Equal("小明", items[0].GetProperty("studentName").GetString());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("studentName").ValueKind);
        Assert.Equal(2, items[0].GetProperty("imageCount").GetInt32());
        Assert.Equal($"?page=1&pageSize=20&studentId={StudentId}&status=1", _factory.Student.Requests.First(r => r.Path == "/api/uploads").Query);
        Assert.Single(_factory.Student.Requests, r => r.Path == $"/api/students/{StudentId}");
    }

    [Fact]
    public async Task Detail_ListsImagesWithRotation()
    {
        _factory.Student.Respond = r => r.RequestUri!.AbsolutePath.Contains("/uploads/")
            ? Ok(Record(StudentId))
            : Ok(new { id = StudentId, name = "小明", grade = 7, identityAccountIds = Array.Empty<string>(), createdAt = 1, updatedAt = 1 });

        using var response = await Admin(HttpMethod.Get, $"/api/console/uploads/{StudentId}/{RecordId}");

        var data = (await Body(response)).GetProperty("data");
        Assert.Equal(Revision, data.GetProperty("contentRevision").GetString());
        Assert.Equal("uploads/a.jpg", data.GetProperty("images")[0].GetProperty("path").GetString());
        Assert.Equal("mistake", data.GetProperty("images")[1].GetProperty("type").GetString());
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public async Task ResetStatus_OnlyToStudentsStatuses(int target)
    {
        using var response = await Admin(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/reset-status", new { targetStatus = target });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task ResetStatus_RelaysToStudent()
    {
        _factory.Student.Respond = _ => Ok(null);

        using var response = await Admin(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/reset-status", new { targetStatus = 1 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var call = _factory.Student.Requests.Single();
        Assert.Equal($"/api/students/{StudentId}/uploads/{RecordId}/reset-status", call.Path);
        Assert.Equal(1, JsonDocument.Parse(call.Body!).RootElement.GetProperty("targetStatus").GetInt32());
    }

    [Fact]
    public async Task Rotate_AcceptsOnlyQuarterTurns_AndExplainsAFrozenRecord()
    {
        using (var bad = await Admin(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/rotate", new { imageIndex = 0, rotation = 45, expectedPath = "uploads/a.jpg" }))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Empty(_factory.Student.Requests);

        _factory.Student.Respond = r => r.Method == HttpMethod.Get ? Ok(Record(StudentId)) : Status(HttpStatusCode.Conflict);
        using var frozen = await Admin(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/rotate", new { imageIndex = 0, rotation = 270, expectedPath = "uploads/a.jpg" });

        Assert.Equal(HttpStatusCode.Conflict, frozen.StatusCode);
        Assert.Equal("source_frozen", (await Body(frozen)).GetProperty("errorCode").GetString());
        Assert.Equal(270, JsonDocument.Parse(_factory.Student.Requests.Single(r => r.Method == HttpMethod.Post).Body!).RootElement.GetProperty("rotation").GetInt32());
    }

    [Fact]
    public async Task RotateAndRemove_RefuseAnImageThatIsNoLongerThere()
    {
        _factory.Student.Respond = _ => Ok(Record(StudentId));

        using var rotate = await Admin(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/rotate", new { imageIndex = 0, rotation = 90, expectedPath = "uploads/b.jpg" });
        using var remove = await Admin(HttpMethod.Delete, $"/api/console/uploads/{StudentId}/{RecordId}/images/5?path=uploads%2Fa.jpg");

        Assert.Equal(HttpStatusCode.Conflict, rotate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, remove.StatusCode);
        Assert.Equal("record_changed", (await Body(remove)).GetProperty("errorCode").GetString());
        Assert.All(_factory.Student.Requests, r => Assert.Equal(HttpMethod.Get, r.Method));
    }

    [Fact]
    public async Task RemoveImage_ReportsWhetherTheRecordIsGone()
    {
        _factory.Student.Respond = r => r.Method == HttpMethod.Get
            ? Ok(Record(StudentId))
            : Ok(new { success = true, message = "", recordDeleted = true, remainingImageCount = 0 });

        using var response = await Admin(HttpMethod.Delete, $"/api/console/uploads/{StudentId}/{RecordId}/images/1?path=uploads%2Fb.jpg");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await Body(response)).GetProperty("data").GetProperty("recordDeleted").GetBoolean());
        Assert.Equal($"/api/students/{StudentId}/uploads/{RecordId}/images/1", _factory.Student.Requests.Single(r => r.Method == HttpMethod.Delete).Path);
    }

    [Fact]
    public async Task Assign_SendsManagedRequestsWithTheAdministratorsToken()
    {
        _factory.Student.Respond = _ => Ok(Record(StudentId));
        _factory.Mistake.Respond = _ => Json(new { success = true, data = new { success = true, createdItemIds = new[] { "item-1" } } });
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        using var response = await SignedInWrite(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/assign", new
        {
            contentRevision = Revision,
            groups = new object[]
            {
                new { requestKey = first, subject = 2, grade = 7, imageIndices = new[] { 1, 0, 1 }, comments = "  " },
                new { requestKey = second, subject = 4, grade = 8, imageIndices = new[] { 1 }, comments = "第二题" },
            },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await Body(response)).GetProperty("data");
        Assert.True(data.GetProperty("completed").GetBoolean());
        Assert.Equal("created", data.GetProperty("groups")[1].GetProperty("state").GetString());

        var calls = _factory.Mistake.Requests;
        Assert.Equal(2, calls.Count);
        Assert.All(calls, c => Assert.Equal("Bearer " + AdminAccessToken, c.Headers["Authorization"]));
        var body = JsonDocument.Parse(calls[0].Body!).RootElement;
        Assert.Equal("/api/mistakes/upload", calls[0].Path);
        Assert.Equal(Revision, body.GetProperty("expectedContentRevision").GetString());
        Assert.Equal(first, body.GetProperty("requestKey").GetGuid());
        Assert.Equal(RecordId, body.GetProperty("sourceUploadId").GetString());
        Assert.Equal(["uploads/b.jpg", "uploads/a.jpg"], body.GetProperty("imagePaths").EnumerateArray().Select(p => p.GetString()));
        Assert.Equal(JsonValueKind.Null, body.GetProperty("rootCause").ValueKind);
    }

    [Fact]
    public async Task Assign_FallsBackToTheLegacyForm_WhileMistakeIntakeIsOff()
    {
        _factory.Student.Respond = _ => Ok(Record(StudentId));
        _factory.Mistake.Respond = r => r.Content!.ReadAsStringAsync().Result.Contains("requestKey")
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("{\"success\":false,\"errorKind\":\"intake_disabled\"}", Encoding.UTF8, "application/json") }
            : Json(new { success = true, data = new { success = true, createdItemIds = new[] { "legacy-item" } } });

        using var response = await SignedInWrite(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/assign", new
        {
            contentRevision = Revision,
            groups = new object[]
            {
                new { requestKey = Guid.NewGuid(), subject = 2, grade = 7, imageIndices = new[] { 0 } },
                new { requestKey = Guid.NewGuid(), subject = 2, grade = 7, imageIndices = new[] { 1 } },
            },
        });

        var data = (await Body(response)).GetProperty("data");
        Assert.True(data.GetProperty("completed").GetBoolean());
        Assert.Equal("legacy", data.GetProperty("mode").GetString());
        // One managed attempt, then the legacy form for that group and the next.
        var bodies = _factory.Mistake.Requests.Select(r => JsonDocument.Parse(r.Body!).RootElement).ToList();
        Assert.Equal(3, bodies.Count);
        Assert.True(bodies[0].TryGetProperty("requestKey", out _));
        Assert.False(bodies[1].TryGetProperty("requestKey", out _));
        Assert.False(bodies[2].TryGetProperty("expectedContentRevision", out _));
        Assert.Equal("uploads/b.jpg", bodies[2].GetProperty("imagePaths")[0].GetString());
    }

    [Fact]
    public async Task Assign_ReportsAStudentConflictAsARejection()
    {
        _factory.Student.Respond = _ => Ok(Record(StudentId));
        _factory.Mistake.Respond = _ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("{\"success\":false,\"errorKind\":\"student_conflict\"}", Encoding.UTF8, "application/json"),
        };

        using var response = await SignedInWrite(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/assign", new
        {
            contentRevision = Revision,
            groups = new object[] { new { requestKey = Guid.NewGuid(), subject = 2, grade = 7, imageIndices = new[] { 0 } } },
        });

        var group = (await Body(response)).GetProperty("data").GetProperty("groups")[0];
        Assert.Equal("rejected", group.GetProperty("state").GetString());
        Assert.Equal("student_conflict", group.GetProperty("errorKind").GetString());
    }

    [Fact]
    public async Task Assign_ChecksEveryGroupBeforeSendingAny()
    {
        _factory.Student.Respond = _ => Ok(Record(StudentId, answerImage: true));

        using var outOfRange = await SignedInWrite(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/assign", new
        {
            contentRevision = Revision,
            groups = new object[]
            {
                new { requestKey = Guid.NewGuid(), subject = 2, grade = 7, imageIndices = new[] { 0 } },
                new { requestKey = Guid.NewGuid(), subject = 2, grade = 7, imageIndices = new[] { 9 } },
            },
        });
        using var notMistake = await SignedInWrite(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/assign", new
        {
            contentRevision = Revision,
            groups = new object[] { new { requestKey = Guid.NewGuid(), subject = 2, grade = 7, imageIndices = new[] { 1 } } },
        });

        Assert.Equal(HttpStatusCode.Conflict, outOfRange.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, notMistake.StatusCode);
        Assert.Empty(_factory.Mistake.Requests);
    }

    [Fact]
    public async Task Assign_StopsAfterAFailedGroup_AndNamesMissingAdminAudience()
    {
        _factory.Student.Respond = _ => Ok(Record(StudentId));
        _factory.Mistake.Respond = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        using var response = await SignedInWrite(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/assign", new
        {
            contentRevision = Revision,
            groups = new object[]
            {
                new { requestKey = Guid.NewGuid(), subject = 2, grade = 7, imageIndices = new[] { 0 } },
                new { requestKey = Guid.NewGuid(), subject = 2, grade = 7, imageIndices = new[] { 1 } },
            },
        });

        var data = (await Body(response)).GetProperty("data");
        Assert.False(data.GetProperty("completed").GetBoolean());
        Assert.Equal("not_authorized", data.GetProperty("groups")[0].GetProperty("state").GetString());
        Assert.Equal("not_attempted", data.GetProperty("groups")[1].GetProperty("state").GetString());
        Assert.Single(_factory.Mistake.Requests);
    }

    [Fact]
    public async Task Assign_RefusesAChangedRecord_BeforeMistake()
    {
        _factory.Student.Respond = _ => Ok(Record(StudentId, revision: Guid.NewGuid().ToString()));

        using var response = await SignedInWrite(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/assign", new
        {
            contentRevision = Revision,
            groups = new object[] { new { requestKey = Guid.NewGuid(), subject = 2, grade = 7, imageIndices = new[] { 0 } } },
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("record_changed", (await Body(response)).GetProperty("errorCode").GetString());
        Assert.Empty(_factory.Mistake.Requests);
    }

    [Fact]
    public async Task Assign_WithoutASessionToken_IsUnauthorized()
    {
        using var response = await Admin(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/assign", new
        {
            contentRevision = Revision,
            groups = new object[] { new { requestKey = Guid.NewGuid(), subject = 2, grade = 7, imageIndices = new[] { 0 } } },
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_factory.Mistake.Requests);
    }

    [Theory]
    [InlineData(0, 7, "0")]
    [InlineData(2, 13, "0")]
    [InlineData(2, 7, "")]
    public async Task Assign_ChecksEachGroup(int subject, int grade, string indices)
    {
        using var response = await Admin(HttpMethod.Post, $"/api/console/uploads/{StudentId}/{RecordId}/assign", new
        {
            contentRevision = Revision,
            groups = new object[]
            {
                new { requestKey = Guid.NewGuid(), subject, grade, imageIndices = indices.Length == 0 ? Array.Empty<int>() : [int.Parse(indices)] },
            },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task Anonymous_IsRejected()
    {
        using var response = await _factory.CreateClient().GetAsync("/api/console/uploads");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<HttpResponseMessage> Admin(HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path).AsAdmin();
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _factory.CreateClient().SendAsync(request);
    }

    /// <summary>A write as the browser sends it: the session cookie plus the antiforgery pair, over HTTPS behind nginx.</summary>
    private async Task<HttpResponseMessage> SignedInWrite(HttpMethod method, string path, object body)
    {
        var client = _factory.CreateClient();
        using var csrf = new HttpRequestMessage(HttpMethod.Get, "/api/console/auth/csrf");
        csrf.Headers.Add("X-Forwarded-Proto", "https");
        using var csrfResponse = await client.SendAsync(csrf);
        var token = (await Body(csrfResponse)).GetProperty("token").GetString()!;
        var antiforgeryCookie = csrfResponse.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Single(c => c.StartsWith("UserPortal.ConsoleCsrf="));

        var request = new HttpRequestMessage(method, path).AsAdmin();
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("Cookie", $"UserPortal.ConsoleSession={SessionKey}; {antiforgeryCookie}");
        request.Headers.Add("X-SignaCore-CSRF", token);
        request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    private static async Task<JsonElement> Body(HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static object Record(string studentId, string revision = Revision, bool answerImage = false) => new
    {
        id = RecordId, studentId, status = 1, contentRevision = revision,
        imageEntries = new[] { new { path = "uploads/a.jpg", type = "mistake" }, new { path = "uploads/b.jpg", type = answerImage ? "answer" : "mistake" } },
        imageRotations = new[] { 0, 90 }, comments = "第 3 题", returnReason = "", createdAt = "2026-11-06T01:02:03Z", updatedAt = "",
    };

    private static HttpResponseMessage Ok(object? data) => Json(new { success = true, data });

    private static HttpResponseMessage Status(HttpStatusCode status)
        => new(status) { Content = new StringContent("{\"success\":false,\"message\":\"x\"}", Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Json(object body)
        => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    private sealed class UploadsFactory : CustomWebApplicationFactory
    {
        public RecordingHandler Student { get; } = new();
        public RecordingHandler Mistake { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.AddConsoleTestSession();
                services.AddHttpClient<ConsoleStudentClient>().ConfigurePrimaryHttpMessageHandler(() => Student);
                services.AddHttpClient<ConsoleMistakeClient>().ConfigurePrimaryHttpMessageHandler(() => Mistake);
                services.RemoveAll<ITicketStore>();
                services.AddSingleton<ITicketStore>(new OneSession());
            });
        }
    }

    /// <summary>A ticket store holding one live administrator session.</summary>
    private sealed class OneSession : ITicketStore
    {
        public Task<string?> StoreAsync(SignaCoreSessionTicket ticket, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

        public Task<SignaCoreSessionTicket?> RetrieveAsync(string key, CancellationToken cancellationToken)
            => Task.FromResult(key == SessionKey
                ? new SignaCoreSessionTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "admin-1")], "test")),
                    DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(10), AdminAccessToken, "id-token")
                : null);

        public Task RemoveAsync(string key, CancellationToken cancellationToken) => Task.CompletedTask;

        public int RemoveExpired(CancellationToken cancellationToken) => 0;
    }
}
