using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.AdminConsole.Testing;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

/// <summary>
/// Student administration in the User Portal console (ADR-0030). The Student service and the
/// Identity gateway are faked at the HTTP boundary, so these tests pin what the console sends
/// and how it presents each answer.
/// </summary>
public sealed class ConsoleStudentsTests : IDisposable
{
    private const string StudentId = "11111111-1111-1111-1111-111111111111";
    private const string AccountA = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    private const string AccountB = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";

    private readonly ConsoleFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Anonymous_IsRejected_WithConsoleEnvelope()
    {
        using var response = await _factory.CreateClient().GetAsync("/api/console/students");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("unauthorized", (await Body(response)).GetProperty("errorCode").GetString());
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task EndUserBearer_IsNotAnAdministrator()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/console/students");
        request.Headers.Add("Authorization", "Bearer " + TestAuthHandler.AuthenticationScheme);

        using var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task List_RelaysFilters_AndShowsUnreadableSubjectsAsUnknown()
    {
        const string other = "22222222-2222-2222-2222-222222222222";
        _factory.Student.Respond = r => r.RequestUri!.AbsolutePath switch
        {
            "/api/students" => Ok(new
            {
                items = new[] { Student(StudentId, "小明"), Student(other, "小红") },
                totalCount = 2, page = 2, pageSize = 10,
            }),
            $"/api/students/{StudentId}/subjects" => Ok(new { subjects = new[] { new { subject = 2, openStartDate = "2026-09-01", openEndDate = "", isActive = true } } }),
            _ => Status(HttpStatusCode.InternalServerError),
        };

        using var response = await Admin(HttpMethod.Get, "/api/console/students?name=%E5%B0%8F&grade=7&page=2&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        var data = (await Body(response)).GetProperty("data");
        Assert.Equal(2, data.GetProperty("total").GetInt32());
        var items = data.GetProperty("items");
        Assert.Equal(2, items[0].GetProperty("openSubjects")[0].GetInt32());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("openSubjects").ValueKind);
        var list = _factory.Student.Requests.Single(r => r.Path == "/api/students");
        Assert.Equal("?page=2&pageSize=10&name=%E5%B0%8F&grade=7", list.Query);
        Assert.Contains(_factory.Student.Requests, r => r.Query == "?activeOnly=true");
    }

    [Fact]
    public async Task Create_WithoutAccount_IsRejectedBeforeStudent()
    {
        using var response = await Admin(HttpMethod.Post, "/api/console/students",
            new { name = "小明", grade = 7, identityAccountIds = Array.Empty<string>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await Body(response);
        Assert.Equal("invalid_request", body.GetProperty("errorCode").GetString());
        Assert.Equal("请至少关联一个登录账户", body.GetProperty("message").GetString());
        Assert.Empty(_factory.Student.Requests);
    }

    [Theory]
    [InlineData("", 7)]
    [InlineData("小明", 0)]
    [InlineData("小明", 13)]
    public async Task Create_WithBadProfile_IsRejectedBeforeStudent(string name, int grade)
    {
        using var response = await Admin(HttpMethod.Post, "/api/console/students",
            new { name, grade, identityAccountIds = new[] { AccountA } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task Create_OpensSubjectsFromStudentsUtcToday()
    {
        _factory.Student.Respond = r => r.Method == HttpMethod.Post
            ? Ok(Student(StudentId, "小明"))
            : Ok(null);

        using var response = await Admin(HttpMethod.Post, "/api/console/students",
            new { name = "  小明 ", grade = 7, identityAccountIds = new[] { AccountA.ToUpperInvariant(), "{" + AccountA + "}", null, " " }, openSubjects = new[] { 2, 3 } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await Body(response)).GetProperty("data").GetProperty("subjectsSaved").GetBoolean());
        var create = JsonDocument.Parse(_factory.Student.Requests[0].Body!).RootElement;
        Assert.Equal("小明", create.GetProperty("name").GetString());
        Assert.Equal(AccountA, Assert.Single(create.GetProperty("identityAccountIds").EnumerateArray()).GetString());
        var subjects = _factory.Student.Requests[1];
        Assert.Equal($"/api/students/{StudentId}/subjects", subjects.Path);
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var sent = JsonDocument.Parse(subjects.Body!).RootElement.GetProperty("subjects");
        Assert.Equal(2, sent.GetArrayLength());
        Assert.All(sent.EnumerateArray(), s => Assert.Equal(today, s.GetProperty("openStartDate").GetString()));
    }

    [Fact]
    public async Task Create_ReportsSubjectsNotSaved_WhenOnlyTheSecondCallFails()
    {
        _factory.Student.Respond = r => r.Method == HttpMethod.Post
            ? Ok(Student(StudentId, "小明"))
            : Status(HttpStatusCode.InternalServerError);

        using var response = await Admin(HttpMethod.Post, "/api/console/students",
            new { name = "小明", grade = 7, identityAccountIds = new[] { AccountA }, openSubjects = new[] { 2 } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await Body(response)).GetProperty("data").GetProperty("subjectsSaved").GetBoolean());
    }

    [Fact]
    public async Task SetSubjects_KeepsDatesOfSubjectsThatStayOpen()
    {
        _factory.Student.Respond = r => r.Method == HttpMethod.Get
            ? Ok(new { subjects = new[] { new { subject = 2, openStartDate = "2026-09-01", openEndDate = "2027-01-31", isActive = true } } })
            : Ok(null);

        using var response = await Admin(HttpMethod.Put, $"/api/console/students/{StudentId}/subjects", new { subjects = new[] { 2, 4 } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var sent = JsonDocument.Parse(_factory.Student.Requests.Last().Body!).RootElement.GetProperty("subjects");
        var kept = sent.EnumerateArray().Single(s => s.GetProperty("subject").GetInt32() == 2);
        Assert.Equal("2026-09-01", kept.GetProperty("openStartDate").GetString());
        Assert.Equal("2027-01-31", kept.GetProperty("openEndDate").GetString());
        var added = sent.EnumerateArray().Single(s => s.GetProperty("subject").GetInt32() == 4);
        Assert.False(added.TryGetProperty("openEndDate", out _));
    }

    [Fact]
    public async Task SetSubjects_RejectsUnknownSubject()
    {
        using var response = await Admin(HttpMethod.Put, $"/api/console/students/{StudentId}/subjects", new { subjects = new[] { 10 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task SetSubjects_WithoutList_ClearsNothing()
    {
        using var response = await Admin(HttpMethod.Put, $"/api/console/students/{StudentId}/subjects", new { subject = new[] { 2 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task MalformedBody_AnswersInConsoleEnvelope()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/console/students").AsAdmin();
        request.Content = new StringContent("{\"name\": [", Encoding.UTF8, "application/json");

        using var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", (await Body(response)).GetProperty("errorCode").GetString());
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task Write_WithSessionCookieButNoCsrfToken_IsRejectedBeforeStudent()
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/console/students/{StudentId}").AsAdmin();
        request.Headers.Add("Cookie", "UserPortal.ConsoleSession=stolen");
        // As User Web's nginx sends it: the console is served over HTTPS behind the proxy.
        request.Headers.Add("X-Forwarded-Proto", "https");

        using var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("csrf_invalid", (await Body(response)).GetProperty("errorCode").GetString());
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task Unlink_PassesTheStoredIdUnchanged()
    {
        _factory.Student.Respond = _ => Ok(null);
        var stored = AccountA.ToUpperInvariant();

        using var response = await Admin(HttpMethod.Delete, $"/api/console/students/{StudentId}/accounts/{stored}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"/api/students/{StudentId}/accounts/{stored}", _factory.Student.Requests.Single().Path);
    }

    [Fact]
    public async Task Unlink_LastAccount_ExplainsTheRule()
    {
        _factory.Student.Respond = _ => Status(HttpStatusCode.BadRequest, "student must have at least one linked account");

        using var response = await Admin(HttpMethod.Delete, $"/api/console/students/{StudentId}/accounts/{AccountA}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("无法解除：这个账户可能已经解除，或学生至少要保留一个关联账户", (await Body(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Link_RelaysTheAccount()
    {
        _factory.Student.Respond = _ => Ok(null);

        using var response = await Admin(HttpMethod.Post, $"/api/console/students/{StudentId}/accounts", new { identityAccountId = AccountB });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"/api/students/{StudentId}/accounts/{AccountB}", _factory.Student.Requests.Single().Path);
    }

    [Fact]
    public async Task Update_UnknownStudent_IsNotFound()
    {
        _factory.Student.Respond = _ => Status(HttpStatusCode.NotFound, "Student not found");

        using var response = await Admin(HttpMethod.Put, $"/api/console/students/{StudentId}", new { name = "小明", grade = 8 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", (await Body(response)).GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task StudentUnreachable_IsUpstreamUnavailable()
    {
        _factory.Student.Respond = _ => throw new HttpRequestException("connection refused");

        using var response = await Admin(HttpMethod.Delete, $"/api/console/students/{StudentId}");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var body = await Body(response);
        Assert.Equal("upstream_unavailable", body.GetProperty("errorCode").GetString());
        Assert.DoesNotContain("connection refused", body.ToString());
    }

    [Fact]
    public async Task Accounts_AddIdentityDetails_AndKeepUnknownIds()
    {
        _factory.Student.Respond = _ => Ok(new { accountIds = new[] { AccountA, AccountB } });
        _factory.Identity.Respond = _ => Json(new[] { new { userId = AccountA.ToUpperInvariant(), username = "xiaoming", displayName = "小明家长", phone = "13800000000" } });

        using var response = await Admin(HttpMethod.Get, $"/api/console/students/{StudentId}/accounts");

        var data = (await Body(response)).GetProperty("data");
        Assert.False(data.GetProperty("identityUnavailable").GetBoolean());
        var accounts = data.GetProperty("accounts");
        Assert.Equal(AccountA, accounts[0].GetProperty("userId").GetString());
        Assert.Equal("xiaoming", accounts[0].GetProperty("username").GetString());
        Assert.Equal(AccountB, accounts[1].GetProperty("userId").GetString());
        Assert.Equal(JsonValueKind.Null, accounts[1].GetProperty("username").ValueKind);
        var batch = _factory.Identity.Requests.Single();
        Assert.Equal("/api/gateway/users/batch", batch.Path);
        Assert.Equal("test-app-id", batch.Headers["X-Admin-AppId"]);
    }

    [Fact]
    public async Task Accounts_StillListIds_WhenIdentityIsDown()
    {
        _factory.Student.Respond = _ => Ok(new { accountIds = new[] { AccountA } });
        _factory.Identity.Respond = _ => Status(HttpStatusCode.ServiceUnavailable);

        using var response = await Admin(HttpMethod.Get, $"/api/console/students/{StudentId}/accounts");

        var data = (await Body(response)).GetProperty("data");
        Assert.True(data.GetProperty("identityUnavailable").GetBoolean());
        Assert.Equal(AccountA, data.GetProperty("accounts")[0].GetProperty("userId").GetString());
    }

    [Theory]
    [InlineData("1380000", "?phone=1380000&page=1&pageSize=20")]
    [InlineData("xiao ming", "?username=xiao%20ming&page=1&pageSize=20")]
    public async Task SearchAccounts_UsesPhoneForDigits(string keyword, string query)
    {
        _factory.Identity.Respond = _ => Json(new { items = new[] { new { userId = AccountA, username = "xiaoming", phone = "13800000000", displayName = "" } }, total = 1 });

        using var response = await Admin(HttpMethod.Get, "/api/console/identity-accounts?keyword=" + Uri.EscapeDataString(keyword));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(AccountA, (await Body(response)).GetProperty("data").GetProperty("items")[0].GetProperty("userId").GetString());
        var search = _factory.Identity.Requests.Single();
        Assert.Equal("/api/gateway/users/search", search.Path);
        Assert.Equal(query, search.Query);
        Assert.Equal("test-app-secret", search.Headers["X-Admin-AppSecret"]);
    }

    [Fact]
    public async Task SearchAccounts_NeedsTwoCharacters()
    {
        using var response = await Admin(HttpMethod.Get, "/api/console/identity-accounts?keyword=x");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Identity.Requests);
    }

    [Fact]
    public async Task Options_ListGradesAndStudentSubjects()
    {
        _factory.Student.Respond = _ => Ok(new { subjects = new[] { new { value = 2, name = "MATHEMATICS", displayName = "数学" } } });

        using var response = await Admin(HttpMethod.Get, "/api/console/students/options");

        var data = (await Body(response)).GetProperty("data");
        Assert.Equal(12, data.GetProperty("grades").GetArrayLength());
        Assert.Equal("数学", data.GetProperty("subjects")[0].GetProperty("label").GetString());
    }

    private async Task<HttpResponseMessage> Admin(HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path).AsAdmin();
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _factory.CreateClient().SendAsync(request);
    }

    private static async Task<JsonElement> Body(HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static object Student(string id, string name) => new
    {
        id, name, grade = 7, identityAccountIds = new[] { AccountA }, createdAt = 1_700_000_000, updatedAt = 1_700_000_000,
    };

    private static HttpResponseMessage Ok(object? data) => Json(new { success = true, data });

    private static HttpResponseMessage Status(HttpStatusCode status, string? message = null)
        => new(status) { Content = new StringContent(JsonSerializer.Serialize(new { success = false, message }), Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Json(object body)
        => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    private sealed class ConsoleFactory : CustomWebApplicationFactory
    {
        public RecordingHandler Student { get; } = new();
        public RecordingHandler Identity { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.AddConsoleTestSession();
                services.AddHttpClient<ConsoleStudentClient>().ConfigurePrimaryHttpMessageHandler(() => Student);
                services.AddHttpClient("IdentityService").ConfigurePrimaryHttpMessageHandler(() => Identity);
            });
        }
    }
}

internal sealed record RecordedRequest(HttpMethod Method, string Path, string Query, string? Body, IReadOnlyDictionary<string, string> Headers);

internal sealed class RecordingHandler : HttpMessageHandler
{
    private readonly List<RecordedRequest> _requests = [];

    public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

    public IReadOnlyList<RecordedRequest> Requests { get { lock (_requests) return _requests.ToList(); } }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        lock (_requests) _requests.Add(new RecordedRequest(request.Method, request.RequestUri!.AbsolutePath, request.RequestUri.Query, body, headers));
        return Respond(request);
    }
}
