using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.AdminConsole.Testing;
using Ruoyu.Study.MistakeBff.HttpClients;
using TeacherWebApi.Database;
using TeacherWebApi.Services;
using Xunit;

namespace TeacherWebApi.Tests;

/// <summary>
/// The Teacher Portal administration console (ADR-0030): everything under /teacher/api/console,
/// teacher administration against an in-memory database, and Mistake Item administration
/// against faked Mistake, Student and Identity services.
/// </summary>
public sealed class ConsoleTeacherTests : IDisposable
{
    private const string Account = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    private const string StudentId = "11111111-1111-1111-1111-111111111111";
    private const string ItemId = "22222222-2222-2222-2222-222222222222";

    private readonly ConsoleFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task SignIn_LivesUnderTheTeacherPrefix()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var start = await client.GetAsync("/teacher/api/console/auth/start?returnUrl=%2Fteacher%2Fconsole%2F");
        using var rootStart = await client.GetAsync("/api/console/auth/start?returnUrl=%2Fteacher%2Fconsole%2F");

        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal("/teacher/console/?authError=unavailable", start.Headers.Location!.OriginalString);
        Assert.NotEqual(HttpStatusCode.Redirect, rootStart.StatusCode);
    }

    [Fact]
    public async Task ConsoleRoutes_RejectAnonymousAndEndUserBearer()
    {
        using var anonymous = await _factory.CreateClient().GetAsync("/teacher/api/console/teachers");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/teacher/api/console/teachers");
        request.Headers.Add("Authorization", "Bearer some-teacher-token");
        using var bearer = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("unauthorized", (await Body(anonymous)).GetProperty("errorCode").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, bearer.StatusCode);
    }

    [Fact]
    public async Task Grant_ListSetSubjects_AndRevoke()
    {
        _factory.Identity.Respond = _ => Json(new[] { new { userId = Account, username = "wang.laoshi", displayName = "王老师", phone = "13800000009", isActive = true } });

        using (var grant = await Admin(HttpMethod.Post, "/teacher/api/console/teachers", new { userId = Account.ToUpperInvariant(), subjects = new[] { 2, 2, 4 } }))
        {
            Assert.Equal(HttpStatusCode.OK, grant.StatusCode);
            var teacher = (await Body(grant)).GetProperty("data");
            Assert.Equal(Account, teacher.GetProperty("userId").GetString());
            Assert.Equal("13800000009", teacher.GetProperty("phone").GetString());
            Assert.Equal([2, 4], teacher.GetProperty("subjects").EnumerateArray().Select(s => s.GetInt32()));
        }
        Assert.Equal("test-app-secret", _factory.Identity.Requests.Single().Headers["X-Admin-AppSecret"]);

        var db = _factory.Services.GetRequiredService<TeacherDbService>();
        Assert.False(db.HasStudentPortalAccess(Account));
        foreach (var enabled in new[] { true, false })
        {
            using var changed = await Admin(HttpMethod.Put, $"/teacher/api/console/teachers/{Account}/student-access", new { enabled });
            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
            Assert.Equal(enabled, db.HasStudentPortalAccess(Account));
            using var listing = await Admin(HttpMethod.Get, "/teacher/api/console/teachers");
            var row = (await Body(listing)).GetProperty("data").GetProperty("items")[0];
            Assert.Equal(enabled, row.GetProperty("studentPortalEnabled").GetBoolean());
        }


        using (var again = await Admin(HttpMethod.Post, "/teacher/api/console/teachers", new { userId = Account, subjects = new[] { 1 } }))
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        using (var list = await Admin(HttpMethod.Get, "/teacher/api/console/teachers?keyword=13800000009"))
            Assert.Equal(1, (await Body(list)).GetProperty("data").GetProperty("total").GetInt32());

        using (var distant = await Admin(HttpMethod.Get, "/teacher/api/console/teachers?page=2147483647&pageSize=2"))
        {
            var data = (await Body(distant)).GetProperty("data");
            Assert.Equal(1, data.GetProperty("total").GetInt32());
            Assert.Empty(data.GetProperty("items").EnumerateArray());
        }

        using (var subjects = await Admin(HttpMethod.Put, $"/teacher/api/console/teachers/{Account}/subjects", new { subjects = new[] { 9 } }))
            Assert.Equal([9], (await Body(subjects)).GetProperty("data").GetProperty("subjects").EnumerateArray().Select(s => s.GetInt32()));

        using (var revoke = await Admin(HttpMethod.Delete, $"/teacher/api/console/teachers/{Account}"))
            Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        using (var gone = await Admin(HttpMethod.Delete, $"/teacher/api/console/teachers/{Account}"))
            Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task Grant_LinksALegacyPhoneTeacher_AndRefusesAPhoneTakenByAnother()
    {
        var store = _factory.Services.GetRequiredService<TeacherDbService>();
        store.AddTeacher("13800000009", [1], "老王");
        _factory.Identity.Respond = _ => Json(new[] { new { userId = Account, username = "wang", displayName = "王老师", phone = "13800000009", isActive = true } });

        using (var linked = await Admin(HttpMethod.Post, "/teacher/api/console/teachers", new { userId = Account, subjects = new[] { 2 } }))
        {
            Assert.Equal(HttpStatusCode.OK, linked.StatusCode);
            Assert.Equal([2], (await Body(linked)).GetProperty("data").GetProperty("subjects").EnumerateArray().Select(s => s.GetInt32()));
        }
        Assert.Equal(Account, store.GetByPhone("13800000009")!.UserId);
        Assert.Equal([2], await store.GetSubjectsByUserIdAsync(Account, default));
        using var stopped = new CancellationTokenSource();
        stopped.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            store.SetSubjectsByUserIdAsync(Account, [1, 3], stopped.Token));
        Assert.Equal([2], await store.GetSubjectsByUserIdAsync(Account, default));

        const string other = "cccccccc-cccc-cccc-cccc-cccccccccccc";
        _factory.Identity.Respond = _ => Json(new[] { new { userId = other, username = "x", phone = "13800000009", isActive = true } });
        using var taken = await Admin(HttpMethod.Post, "/teacher/api/console/teachers", new { userId = other, subjects = new[] { 2 } });
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("phone_in_use", (await Body(taken)).GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("inactive")]
    [InlineData("no-phone")]
    [InlineData("identity-down")]
    public async Task Grant_NeedsAnActiveAccountWithAPhone(string case_)
    {
        _factory.Identity.Respond = _ => case_ switch
        {
            "missing" => Json(Array.Empty<object>()),
            "inactive" => Json(new[] { new { userId = Account, phone = "13800000009", isActive = false } }),
            "no-phone" => Json(new[] { new { userId = Account, phone = "", isActive = true } }),
            _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
        };

        using var response = await Admin(HttpMethod.Post, "/teacher/api/console/teachers", new { userId = Account, subjects = new[] { 2 } });

        Assert.Equal(case_ == "identity-down" ? HttpStatusCode.BadGateway : HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(_factory.Services.GetRequiredService<TeacherDbService>().GetByUserId(Account));
    }

    [Fact]
    public async Task RevokeByPhone_OnlyRemovesTeachersWithoutAnAccount()
    {
        var store = _factory.Services.GetRequiredService<TeacherDbService>();
        store.AddTeacher("13800000001", [1]);
        store.AddTeacherByUserId(Account, [2], "13800000002");

        using var linked = await Admin(HttpMethod.Delete, "/teacher/api/console/teachers/by-phone/13800000002");
        using var legacy = await Admin(HttpMethod.Delete, "/teacher/api/console/teachers/by-phone/13800000001");

        Assert.Equal(HttpStatusCode.Conflict, linked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, legacy.StatusCode);
        Assert.Null(store.GetByPhone("13800000001"));
        Assert.NotNull(store.GetByUserId(Account));
    }

    [Fact]
    public async Task SubjectsAndRevoke_UseTheStoredSpellingOfTheAccountId()
    {
        var stored = Account.ToUpperInvariant();
        _factory.Services.GetRequiredService<TeacherDbService>().AddTeacherByUserId(stored, [2], "13800000003");

        using var subjects = await Admin(HttpMethod.Put, $"/teacher/api/console/teachers/{stored}/subjects", new { subjects = new[] { 5 } });
        using var revoke = await Admin(HttpMethod.Delete, $"/teacher/api/console/teachers/{stored}");

        Assert.Equal(HttpStatusCode.OK, subjects.StatusCode);
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
    }

    [Fact]
    public async Task List_FillsMissingNamesFromSignaCore_AndRejectsAnUnknownSubject()
    {
        _factory.Services.GetRequiredService<TeacherDbService>().AddTeacherByUserId(Account, [2], "13800000004");
        _factory.Identity.Respond = _ => Json(new[] { new { userId = Account, username = "wang", displayName = "王老师", phone = "13800000004" } });

        using var list = await Admin(HttpMethod.Get, "/teacher/api/console/teachers");
        using var bad = await Admin(HttpMethod.Get, "/teacher/api/console/teachers?subject=12");

        Assert.Equal("王老师", (await Body(list)).GetProperty("data").GetProperty("items")[0].GetProperty("username").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task AccountSearch_ReportsIdentityOutage()
    {
        _factory.Identity.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        using var response = await Admin(HttpMethod.Get, "/teacher/api/console/identity-accounts?keyword=wang");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("identity_unavailable", (await Body(response)).GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task StudentSearch_RelaysTheName()
    {
        _factory.Student.Respond = _ => Json(new { success = true, data = new { items = new[] { new { id = StudentId, name = "小明", grade = 7 } }, totalCount = 1 } });

        using var response = await Admin(HttpMethod.Get, "/teacher/api/console/students?name=%E5%B0%8F");

        Assert.Equal("小明", (await Body(response)).GetProperty("data").GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal("?name=%E5%B0%8F&page=1&pageSize=20", _factory.Student.Requests.Single().Query);
    }

    [Fact]
    public async Task Mistakes_Detail_UnknownItemIsNotFound_AndBadFiltersAreRejected()
    {
        _factory.Mistake.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("{\"success\":false,\"message\":\"错题条目不存在\"}", Encoding.UTF8, "application/json"),
        };

        using var detail = await SignedIn(HttpMethod.Get, $"/teacher/api/console/mistakes/{ItemId}");
        using var filter = await SignedIn(HttpMethod.Get, "/teacher/api/console/mistakes?reviewStatus=7");

        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, filter.StatusCode);
    }

    [Fact]
    public async Task Mistakes_Update_CanMoveTheItemToAnotherStudent()
    {
        const string other = "44444444-4444-4444-4444-444444444444";
        _factory.Mistake.Respond = _ => Json(new { success = true, data = Item() });
        _factory.Student.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        using var response = await SignedIn(HttpMethod.Put, $"/teacher/api/console/mistakes/{ItemId}", new { subject = 2, grade = 7, studentId = other });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(other, JsonDocument.Parse(_factory.Mistake.Requests.Single().Body!).RootElement.GetProperty("studentId").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Mistakes_ProviderRejectingThePortalCredential_ReportsMistakeNotAuthorized(HttpStatusCode status)
    {
        _factory.Mistake.Respond = _ => new HttpResponseMessage(status);

        using var response = await SignedIn(HttpMethod.Get, "/teacher/api/console/mistakes");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("mistake_not_authorized", (await Body(response)).GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData("not-a-guid", "[2]")]
    [InlineData(Account, "[]")]
    [InlineData(Account, "[10]")]
    public async Task Grant_ChecksInput(string userId, string subjects)
    {
        using var response = await Admin(HttpMethod.Post, "/teacher/api/console/teachers",
            new { userId, subjects = JsonSerializer.Deserialize<int[]>(subjects) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Identity.Requests);
    }

    [Fact]
    public async Task AccountSearch_MarksExistingTeachers()
    {
        _factory.Identity.Respond = r => r.RequestUri!.AbsolutePath.EndsWith("/batch")
            ? Json(new[] { new { userId = Account, username = "wang", phone = "13800000005", isActive = true } })
            : Json(new { items = new[] { new { userId = Account, username = "wang", phone = "138" } }, total = 1 });
        using (await Admin(HttpMethod.Post, "/teacher/api/console/teachers", new { userId = Account, subjects = new[] { 2 } })) { }

        using var response = await Admin(HttpMethod.Get, "/teacher/api/console/identity-accounts?keyword=wang");

        Assert.True((await Body(response)).GetProperty("data").GetProperty("items")[0].GetProperty("isTeacher").GetBoolean());
    }

    [Fact]
    public async Task Mistakes_ListWithTheEmendaApiKey_AndStudentNames()
    {
        _factory.Mistake.Respond = _ => Json(new
        {
            success = true,
            data = new { items = new[] { Item() }, pageMeta = new { page = 1, size = 20, totalCount = 1, totalPages = 1 } },
        });
        _factory.Student.Respond = _ => Json(new { success = true, data = new { id = StudentId, name = "小明", grade = 7 } });

        using var response = await SignedIn(HttpMethod.Get, $"/teacher/api/console/mistakes?studentId={StudentId}&subject=2&reviewStatus=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = (await Body(response)).GetProperty("data").GetProperty("items")[0];
        Assert.Equal("小明", item.GetProperty("studentName").GetString());
        Assert.Equal(1, item.GetProperty("reviewStatus").GetInt32());
        Assert.Equal("mistakes/a.jpg", item.GetProperty("images")[0].GetString());
        var call = _factory.Mistake.Requests.Single();
        Assert.False(call.Headers.ContainsKey("Authorization"));
        Assert.Equal(ConsoleFactory.ApiKey, call.Headers["X-Emenda-Api-Key"]);
        Assert.Equal($"?subject=2&grade=0&reviewStatus=1&page=1&size=20&studentId={StudentId}", call.Query);
    }

    [Fact]
    public async Task Mistakes_Update_ChangesSubjectAndGradeOnly()
    {
        _factory.Mistake.Respond = _ => Json(new { success = true, data = Item(subject: 4, grade: 8) });
        _factory.Student.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        using var response = await SignedIn(HttpMethod.Put, $"/teacher/api/console/mistakes/{ItemId}", new { subject = 4, grade = 8 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(4, (await Body(response)).GetProperty("data").GetProperty("subject").GetInt32());
        var body = JsonDocument.Parse(_factory.Mistake.Requests.Single().Body!).RootElement;
        Assert.Equal(HttpMethod.Put, _factory.Mistake.Requests.Single().Method);
        Assert.Equal(8, body.GetProperty("grade").GetInt32());
        Assert.False(body.TryGetProperty("studentId", out _));
        Assert.False(body.TryGetProperty("sourceRegions", out _));
    }

    [Fact]
    public async Task Mistakes_WithoutAConsoleSession_AreUnauthorized()
    {
        using var response = await _factory.CreateClient().GetAsync("/teacher/api/console/mistakes");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_factory.Mistake.Requests);
    }

    [Fact]
    public async Task Mistakes_Update_ChecksSubjectAndGrade()
    {
        using var response = await SignedIn(HttpMethod.Put, $"/teacher/api/console/mistakes/{ItemId}", new { subject = 0, grade = 8 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Mistake.Requests);
    }

    private static object Item(int subject = 2, int grade = 7) => new
    {
        id = ItemId, studentId = StudentId, subject, grade, sourceUploadId = "33333333-3333-3333-3333-333333333333",
        sourceRegions = new[] { new { sourceImagePath = "mistakes/a.jpg", boundingBox = (object?)null } },
        reviewStatus = 1, reviewerId = "", reviewedAt = "", rootCause = "", questionId = "", createdAt = "2026-11-06T01:00:00Z", updatedAt = "",
    };

    private async Task<HttpResponseMessage> Admin(HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path).AsAdmin();
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _factory.CreateClient().SendAsync(request);
    }

    /// <summary>As the browser sends it: the session cookie (and for writes the antiforgery pair) over HTTPS behind nginx.</summary>
    private async Task<HttpResponseMessage> SignedIn(HttpMethod method, string path, object? body = null)
    {
        var client = _factory.CreateClient();
        var request = new HttpRequestMessage(method, path).AsAdmin();
        request.Headers.Add("X-Forwarded-Proto", "https");
        var cookie = $"TeacherPortal.ConsoleSession=test-session";
        if (method != HttpMethod.Get)
        {
            using var csrf = new HttpRequestMessage(HttpMethod.Get, "/teacher/api/console/auth/csrf");
            csrf.Headers.Add("X-Forwarded-Proto", "https");
            using var csrfResponse = await client.SendAsync(csrf);
            request.Headers.Add("X-SignaCore-CSRF", (await Body(csrfResponse)).GetProperty("token").GetString());
            cookie += "; " + csrfResponse.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]).Single(c => c.StartsWith("TeacherPortal.ConsoleCsrf="));
        }
        request.Headers.Add("Cookie", cookie);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    private static async Task<JsonElement> Body(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static HttpResponseMessage Json(object body)
        => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    private sealed class ConsoleFactory : WebApplicationFactory<Program>
    {
        public const string ApiKey = "test-emenda-teacher-key";
        public RecordingHandler Identity { get; } = new();
        public RecordingHandler Mistake { get; } = new();
        public RecordingHandler Student { get; } = new();

        public ConsoleFactory()
        {
            Environment.SetEnvironmentVariable("IdentityService__AppId", "test-app-id");
            Environment.SetEnvironmentVariable("IdentityService__AppSecret", "test-app-secret");
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("MistakeService:ApiKey", ApiKey);
            var databaseName = $"teacher_console_{Guid.NewGuid():N}";
            builder.ConfigureTestServices(services =>
            {
                services.AddHttpClient("IdentityService").ConfigurePrimaryHttpMessageHandler(() => Identity);
                services.AddHttpClient<ConsoleMistakeAdminClient>().ConfigurePrimaryHttpMessageHandler(() => Mistake);
                services.AddHttpClient<ConsoleStudentDirectory>().ConfigurePrimaryHttpMessageHandler(() => Student);
                services.RemoveAll(typeof(IStudentHttpClient));
                services.AddSingleton(new Mock<IStudentHttpClient>().Object);
                services.RemoveAll(typeof(IMistakeHttpClient));
                services.AddSingleton(new Mock<IMistakeHttpClient>().Object);
                services.RemoveAll<DbContextOptions<TeacherDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TeacherDbContext>>();
                services.AddDbContext<TeacherDbContext>(options => options.UseInMemoryDatabase(databaseName));
                services.AddConsoleTestSession();
            });
        }
    }
}
