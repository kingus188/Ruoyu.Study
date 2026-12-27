using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Database;
using TeacherWebApi.Services;
using Xunit;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace TeacherWebApi.Tests;

public sealed class VocabularyWordsBoundaryTests
{
    private static readonly Guid Teacher = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Student = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Other = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static string Path => $"/api/admin/vocabulary/students/{Student}/words";
    private static JsonObject Meaning(string stage = "mastered") => JsonNode.Parse($$"""
    {"meaningKey":"lamp","meaning":"n. 灯","snapshotIncomplete":false,"stage":"{{stage}}","dueAt":"2026-11-20T00:00:00Z","reps":6,"lapses":1,
     "firstLearnedAt":"2026-09-01T00:00:00Z","lastReviewedAt":"2026-11-08T00:00:00Z","difficulty":5,"correctOptionId":"secret"}
    """)!.AsObject();
    private static JsonObject Snapshot(string view = "mastered", string? query = null, int page = 1, int size = 20)
    {
        var data = JsonNode.Parse($$"""
        {"studentId":"{{Student}}","requestNow":"2026-11-10T00:00:00Z","view":"{{view}}","query":null,"page":{{page}},"size":{{size}},
         "total":{{(view == "mastered" ? 128 : 37)}},"counts":{"mastered":128,"due":37,"secret":"secret"},"sql":"secret","items":[]}
        """)!.AsObject();
        data["query"] = query;
        var item = new JsonObject { ["wordKey"] = "light", ["word"] = "light", ["snapshotIncomplete"] = false, ["questionId"] = "secret",
            ["meanings"] = view == "mastered" ? new JsonArray(Meaning(), Meaning("learning")) : new JsonArray(Meaning("familiar")) };
        data["items"]!.AsArray().Add(item);
        return data;
    }
    private static HttpResponseMessage Response(int status, JsonNode data, bool success = true) => new((HttpStatusCode)status)
    { Content = new StringContent(new JsonObject { ["success"] = success, ["data"] = data, ["sql"] = "secret-sql" }.ToJsonString()) };
    private static HttpResponseMessage ErrorResponse(int status, string code) => new((HttpStatusCode)status)
    { Content = new StringContent(new JsonObject { ["success"] = false, ["code"] = code, ["message"] = "secret-sql-and-key" }.ToJsonString()) };

    [Theory]
    [InlineData("anonymous", 401)]
    [InlineData("non-teacher", 403)]
    [InlineData("no-english", 403)]
    [InlineData("unmanaged", 403)]
    [InlineData("student-failure", 503)]
    public async Task Http_DeniedOrIdentityFailure_NeverCallsStatisticsAsync(string scenario, int status)
    {
        using var factory = new Factory();
        if (scenario == "non-teacher") factory.Teachers.Setup(d => d.IsTeacherByUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        if (scenario == "no-english") factory.Subjects.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([1]);
        if (scenario == "unmanaged") factory.Students.Setup(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([new StudentInfo { Id = Other.ToString() }]);
        if (scenario == "student-failure") factory.Students.Setup(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("secret"));
        using var client = factory.Client(scenario != "anonymous");
        using var response = await client.GetAsync(Path + "?view=mastered");
        ((int)response.StatusCode).Should().Be(status);
        factory.Calls.Should().BeEmpty();
        (await response.Content.ReadAsStringAsync()).Should().NotContain("secret");
    }

    [Theory]
    [InlineData("garbage", "?view=due")]
    [InlineData("00000000-0000-0000-0000-000000000000", "?view=due")]
    [InlineData(null, "")][InlineData(null, "?view=")][InlineData(null, "?view=Mastered")][InlineData(null, "?view=errorProne")]
    [InlineData(null, "?view=due&VIEW=due")][InlineData(null, "?view=due&q=a&Q=a")]
    [InlineData(null, "?view=due&q=123456789012345678901234567890123456789012345678901")]
    [InlineData(null, "?view=due&page=0")][InlineData(null, "?view=due&size=101")][InlineData(null, "?view=due&page=1&page=1")]
    public async Task Http_InvalidRequest_Is400WithoutStatisticsAsync(string? student, string query)
    {
        using var factory = new Factory(); using var client = factory.Client();
        using var response = await client.GetAsync($"/api/admin/vocabulary/students/{student ?? Student.ToString()}/words{query}");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest); factory.Calls.Should().BeEmpty();
    }

    [Theory]
    [InlineData("?view=mastered", "mastered", null, 1, 20, "")]
    [InlineData("?VIEW=due&page=2&size=5&actor=admin&teacherId=x", "due", null, 2, 5, "")]
    [InlineData("?view=mastered&q=%20look%20a%26b%20", "mastered", "look a&b", 1, 20, "&q=look%20a%26b")]
    [InlineData("?view=due&q=%20%20", "due", null, 1, 20, "")]
    public async Task Http_CanonicalOutboundCredentialIsolationAndWhitelistAsync(string query, string view, string? search, int page, int size, string outboundQuery)
    {
        using var factory = new Factory();
        factory.Reply = (_, _) => Task.FromResult(Response(200, Snapshot(view, search, page, size)));
        using var client = factory.Client(); using var response = await client.GetAsync(Path + query);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Calls.Should().ContainSingle().Which.Should().Be($"/api/vocabulary/students/{Student}/words?view={view}&page={page}&size={size}{outboundQuery}");
        factory.CredentialSeen.Should().BeFalse();
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("secret").And.NotContain("difficulty").And.NotContain("questionId");
        var data = JsonNode.Parse(text)!["data"]!;
        data["counts"]!.AsObject().Count.Should().Be(2);
        var meaning = data["items"]![0]!["meanings"]![0]!.AsObject();
        meaning.Count.Should().Be(9);
        meaning["meaning"]!.GetValue<string>().Should().Be("n. 灯");
    }

    [Theory]
    [InlineData("owner")][InlineData("view")][InlineData("query")][InlineData("page")][InlineData("size")]
    [InlineData("total")][InlineData("counts")][InlineData("too-many")][InlineData("no-meanings")][InlineData("stage")]
    [InlineData("not-mastered")][InlineData("due-two-meanings")][InlineData("negative-reps")][InlineData("invalid-date")]
    [InlineData("false-success")][InlineData("invalid-json")][InlineData("network")]
    public async Task Http_UnsafeShapeOrFailure_Fixed503Async(string scenario)
    {
        using var factory = new Factory();
        var view = scenario == "due-two-meanings" ? "due" : "mastered";
        var data = Snapshot(view); var item = data["items"]![0]!; var meanings = item["meanings"]!.AsArray();
        switch (scenario)
        {
            case "owner": data["studentId"] = Other.ToString(); break;
            case "view": data["view"] = "due"; break;
            case "query": data["query"] = "x"; break;
            case "page": data["page"] = 2; break;
            case "size": data["size"] = 1; break;
            case "total": data["total"] = 5; break;
            case "counts": data.Remove("counts"); break;
            case "too-many": data["size"] = 1; data["items"] = new JsonArray(item.DeepClone(), item.DeepClone()); break;
            case "no-meanings": item["meanings"] = new JsonArray(); break;
            case "stage": meanings[0]!["stage"] = "new"; break;
            case "not-mastered": item["meanings"] = new JsonArray(Meaning("familiar")); break;
            case "due-two-meanings": meanings.Add(Meaning()); break;
            case "negative-reps": meanings[0]!["reps"] = -1; break;
            case "invalid-date": meanings[0]!["dueAt"] = "secret"; break;
        }
        factory.Reply = (_, _) => scenario switch
        {
            "invalid-json" => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("secret") }),
            "network" => Task.FromException<HttpResponseMessage>(new HttpRequestException("secret")),
            _ => Task.FromResult(Response(200, data, scenario != "false-success"))
        };
        using var client = factory.Client();
        using var response = await client.GetAsync(Path + $"?view={view}" + (scenario == "too-many" ? "&size=1" : ""));
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_SERVICE_UNAVAILABLE").And.NotContain("secret");
    }

    [Theory]
    [InlineData(400, "VOCAB_WORD_VIEW_INVALID", 400)][InlineData(400, "VOCAB_WORD_QUERY_INVALID", 400)]
    [InlineData(404, "VOCAB_STUDENT_NOT_FOUND", 404)][InlineData(500, "VOCAB_STATISTICS_UNAVAILABLE", 503)]
    [InlineData(400, "SQL_SECRET", 503)]
    public async Task Http_KnownErrorsAreFixed_UnknownErrorsFailClosedAsync(int status, string code, int expected)
    {
        using var factory = new Factory(); factory.Reply = (_, _) => Task.FromResult(ErrorResponse(status, code));
        using var client = factory.Client(); using var response = await client.GetAsync(Path + "?view=due");
        ((int)response.StatusCode).Should().Be(expected);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("secret").And.NotContain("SQL_SECRET");
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        public Mock<TeacherDbService> Teachers { get; } = new(Mock.Of<IServiceProvider>(), Mock.Of<ILogger<TeacherDbService>>());
        public Mock<ISubjectResolver> Subjects { get; } = new();
        public Mock<IStudentInfoFetcher> Students { get; } = new();
        public List<string> Calls { get; } = [];
        public bool CredentialSeen { get; private set; }
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Reply { get; set; } = (_, _) => Task.FromResult(Response(200, Snapshot()));
        public Factory()
        {
            Teachers.Setup(d => d.IsTeacherByUserIdAsync(Teacher.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
            Subjects.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([3]);
            Students.Setup(s => s.FetchAsync(Teacher.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync([new StudentInfo { Id = Student.ToString(), Name = "Fixture" }]);
        }
        public HttpClient Client(bool loggedIn = true, string? identity = null)
        {
            var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            if (loggedIn) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", identity ?? Teacher.ToString())])));
            return client;
        }
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            var database = "vocabulary-words-" + Guid.NewGuid();
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<TeacherDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TeacherDbContext>>(); services.AddDbContext<TeacherDbContext>(o => o.UseInMemoryDatabase(database));
                services.RemoveAll<TeacherDbService>(); services.AddSingleton(Teachers.Object);
                services.RemoveAll<ISubjectResolver>(); services.AddSingleton(Subjects.Object);
                services.RemoveAll<IStudentInfoFetcher>(); services.AddSingleton(Students.Object);
                services.AddHttpClient<VocabularyStatisticsProxyService>().ConfigurePrimaryHttpMessageHandler(() => new Handler(this));
                services.AddAuthentication(BoundaryTestAuthHandler.AuthenticationScheme).AddScheme<AuthenticationSchemeOptions, BoundaryTestAuthHandler>(BoundaryTestAuthHandler.AuthenticationScheme, null);
            });
        }
        private sealed class Handler(Factory factory) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                factory.Calls.Add(request.RequestUri!.PathAndQuery);
                factory.CredentialSeen |= request.Headers.Any(h => h.Key.Contains("Authorization", StringComparison.OrdinalIgnoreCase) || h.Key.Contains("App", StringComparison.OrdinalIgnoreCase));
                return factory.Reply(request, ct);
            }
        }
    }
}
