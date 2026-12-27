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

public sealed partial class VocabularyOverviewBoundaryTests
{
    private static readonly Guid Teacher = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Student = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Other = Guid.Parse("33333333-3333-3333-3333-333333333333");
    // The teacher overview route is gone; the shared read gate and statistics proxy are exercised through the
    // current-plan route, and the overview projection through the class roster that still reads it.
    private static string Path => $"/api/admin/vocabulary/students/{Student}/plan";
    private static HttpResponseMessage PlanResponse() => Response(200, new JsonObject { ["active"] = Plan(), ["latestFinished"] = null, ["options"] = "secret" });
    private static JsonObject Plan(string status = "Active") => new()
    {
        ["id"] = Other.ToString(),
        ["studentId"] = Student.ToString(),
        ["bookId"] = "fixture-book",
        ["unitIds"] = new JsonArray("unit-1"),
        ["dailyNewWords"] = 20,
        ["controller"] = "Teacher",
        ["controllerTeacherId"] = Teacher.ToString(),
        ["status"] = status,
        ["startDate"] = "2026-10-01",
        ["totalWords"] = 10,
        ["version"] = 2,
        ["createdAt"] = "2026-10-01T00:00:00Z",
        ["updatedAt"] = "2026-10-01T00:00:00Z",
        ["correctOptionId"] = "secret-answer"
    };
    private static JsonObject Overview() => new()
    {
        ["studentId"] = Student.ToString(),
        ["requestNow"] = "2026-10-11T00:00:00Z",
        ["localDate"] = "2026-10-11",
        ["tzOffsetMinutes"] = 480,
        ["vocabularySize"] = 3,
        ["dueReviews"] = 4,
        ["stages"] = new JsonObject { ["new"] = 7, ["learning"] = 2, ["familiar"] = 1, ["mastered"] = 3, ["options"] = "secret-options" },
        ["plan"] = Plan(),
        ["questionId"] = "secret-question"
    };
    private static HttpResponseMessage Response(int status, JsonNode data, bool success = true) => new((HttpStatusCode)status)
    {
        Content = new StringContent(new JsonObject { ["success"] = success, ["data"] = data, ["sql"] = "secret-sql" }.ToJsonString())
    };
    private static HttpResponseMessage ErrorResponse(int status, string code) => new((HttpStatusCode)status)
    {
        Content = new StringContent(new JsonObject { ["success"] = false, ["code"] = code, ["message"] = "secret-sql-and-key" }.ToJsonString())
    };

    [Theory]
    [InlineData("anonymous", 401)]
    [InlineData("non-teacher", 403)]
    [InlineData("no-english", 403)]
    [InlineData("unmanaged", 403)]
    [InlineData("invalid-identity", 403)]
    [InlineData("teacher-failure", 503)]
    [InlineData("subject-failure", 503)]
    [InlineData("student-failure", 503)]
    public async Task Http_DeniedOrIdentityFailure_NeverCallsStatisticsAsync(string scenario, int status)
    {
        using var factory = new Factory();
        if (scenario == "non-teacher") factory.Teachers.Setup(d => d.IsTeacherByUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        if (scenario == "no-english") factory.Subjects.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([1]);
        if (scenario == "unmanaged") factory.Students.Setup(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([new StudentInfo { Id = Other.ToString() }]);
        if (scenario == "teacher-failure") factory.Teachers.Setup(d => d.IsTeacherByUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("secret"));
        if (scenario == "subject-failure") factory.Subjects.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("secret"));
        if (scenario == "student-failure") factory.Students.Setup(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("secret"));
        using var client = factory.Client(scenario != "anonymous", scenario == "invalid-identity" ? "invalid" : null);
        using var response = await client.GetAsync(Path);
        ((int)response.StatusCode).Should().Be(status);
        factory.Calls.Should().BeEmpty();
        (await response.Content.ReadAsStringAsync()).Should().NotContain("secret");
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", HttpStatusCode.BadRequest)]
    [InlineData("garbage", HttpStatusCode.NotFound)]
    public async Task Http_InvalidStudent_NeverCallsStatisticsAsync(string student, HttpStatusCode status)
    {
        using var factory = new Factory(); using var client = factory.Client();
        using var response = await client.GetAsync($"/api/admin/vocabulary/students/{student}/plan");
        response.StatusCode.Should().Be(status); factory.Calls.Should().BeEmpty();
    }
    [Fact]
    public async Task Http_CanonicalCredentialFreeOutbound_WhitelistSuccessAsync()
    {
        using var factory = new Factory(); factory.Reply = (_, _) => Task.FromResult(PlanResponse());
        using var client = factory.Client(); using var response = await client.GetAsync(Path + "?actor=admin&studentId=garbage&teacherId=garbage");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Calls.Should().ContainSingle().Which.Should().Be($"/api/vocabulary/students/{Student}/plan");
        factory.CredentialSeen.Should().BeFalse();
        var text = await response.Content.ReadAsStringAsync(); text.Should().NotContain("secret");
        JsonNode.Parse(text)!["data"]!["active"]!["id"]!.GetValue<string>().Should().Be(Other.ToString());
    }
    [Theory]
    [InlineData("false-success")]
    [InlineData("wrong-status")]
    [InlineData("invalid-json")]
    [InlineData("network")]
    [InlineData("timeout")]
    public async Task Http_FailedUpstream_IsFixed503Async(string scenario)
    {
        using var factory = new Factory();
        var value = new JsonObject { ["active"] = Plan(), ["latestFinished"] = null };
        factory.Reply = (_, _) => scenario switch
        {
            "invalid-json" => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("not-json-secret") }),
            "network" => Task.FromException<HttpResponseMessage>(new HttpRequestException("secret")),
            "timeout" => Task.FromException<HttpResponseMessage>(new TaskCanceledException("secret")),
            _ => Task.FromResult(Response(scenario == "wrong-status" ? 201 : 200, value, scenario != "false-success"))
        };
        using var client = factory.Client(); using var response = await client.GetAsync(Path);
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var text = await response.Content.ReadAsStringAsync(); text.Should().Contain("VOCAB_SERVICE_UNAVAILABLE").And.NotContain("secret");
    }
    [Theory]
    [InlineData(400, "VOCAB_TIMEZONE_INVALID", 400)]
    [InlineData(403, "VOCAB_PLAN_FORBIDDEN", 403)]
    [InlineData(404, "VOCAB_STUDENT_NOT_FOUND", 404)]
    [InlineData(503, "VOCAB_CATALOG_UNAVAILABLE", 503)]
    [InlineData(500, "VOCAB_STATISTICS_UNAVAILABLE", 503)]
    [InlineData(404, "SQL_SECRET", 503)]
    public async Task Http_KnownErrorsHaveFixedMessages_UnknownErrorsAreUnavailableAsync(int status, string code, int expected)
    {
        using var factory = new Factory(); factory.Reply = (_, _) => Task.FromResult(ErrorResponse(status, code));
        using var client = factory.Client(); using var response = await client.GetAsync(Path);
        ((int)response.StatusCode).Should().Be(expected);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("secret").And.NotContain("SQL_SECRET");
    }
    private static JsonObject Segment(string book, params string[] units) => new()
    {
        ["bookId"] = book,
        ["unitIds"] = units.Length == 0 ? null : new JsonArray(units.Select(unit => JsonValue.Create(unit)!).ToArray()),
        ["secret"] = "secret-segment",
    };
    [Fact]
    public async Task Http_AbortDuringIdentityFetch_NeverCallsStatisticsAsync()
    {
        using var factory = new Factory(); var called = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        factory.Students.Setup(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (string _, CancellationToken ct) =>
            {
                called.SetResult();
                try { await Task.Delay(Timeout.Infinite, ct); }
                catch (OperationCanceledException) { cancelled.SetResult(); throw; }
                return new List<StudentInfo>();
            });
        using var client = factory.Client(); using var token = new CancellationTokenSource();
        var pending = client.GetAsync(Path, token.Token); await called.Task.WaitAsync(TimeSpan.FromSeconds(10)); token.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10)); factory.Calls.Should().BeEmpty();
    }
    [Theory]
    [InlineData("Completed")]
    [InlineData("Ended")]
    [InlineData("None")]
    public async Task Http_CurrentPlanRoute_DiscardsRetiredPayloadAndKeepsNullPlaceholderAsync(string status)
    {
        using var factory = new Factory();
        factory.Reply = (_, _) => Task.FromResult(Response(200, new JsonObject { ["active"] = null, ["latestFinished"] = status == "None" ? null : Plan(status), ["options"] = "secret" }));
        using var client = factory.Client(); using var response = await client.GetAsync($"/api/admin/vocabulary/students/{Student}/plan");
        response.StatusCode.Should().Be(HttpStatusCode.OK); (await response.Content.ReadAsStringAsync()).Should().NotContain("secret");
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        body["data"]!.AsObject().ContainsKey("latestFinished").Should().BeTrue();
        body["data"]!["latestFinished"].Should().BeNull();
        factory.Calls.Should().ContainSingle().Which.Should().EndWith("/plan");
    }
    [Fact]
    public async Task Http_CurrentPlanWrongOwner_IsUnavailableAsync()
    {
        using var factory = new Factory(); var value = Plan("Active"); value["studentId"] = Other.ToString();
        factory.Reply = (_, _) => Task.FromResult(Response(200, new JsonObject { ["active"] = value, ["latestFinished"] = null }));
        using var client = factory.Client(); using var response = await client.GetAsync($"/api/admin/vocabulary/students/{Student}/plan");
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }
    [Fact]
    public async Task Http_Abort_PropagatesToStatisticsWithoutSuccessAsync()
    {
        using var factory = new Factory(); var called = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        factory.Reply = async (_, ct) => { called.SetResult(); try { await Task.Delay(Timeout.Infinite, ct); } catch (OperationCanceledException) { cancelled.SetResult(); throw; } return Response(200, Overview()); };
        using var client = factory.Client(); using var token = new CancellationTokenSource();
        var pending = client.GetAsync(Path, token.Token); await called.Task.WaitAsync(TimeSpan.FromSeconds(10)); token.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        public Mock<TeacherDbService> Teachers { get; } = new(Mock.Of<IServiceProvider>(), Mock.Of<ILogger<TeacherDbService>>());
        public Mock<ISubjectResolver> Subjects { get; } = new();
        public Mock<IStudentInfoFetcher> Students { get; } = new();
        public List<string> Calls { get; } = [];
        public bool BatchRoster { get; set; }
        public bool CredentialSeen { get; private set; }
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Reply { get; set; } = (_, _) => Task.FromResult(Response(200, Overview()));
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
            builder.UseSetting("Teacher:Statistics:BatchVocabularyRoster", BatchRoster.ToString());
            var database = "vocabulary-overview-" + Guid.NewGuid();
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                var clock = new Mock<TimeProvider>();
                clock.Setup(c => c.GetUtcNow()).Returns(DateTimeOffset.Parse("2026-10-11T00:00:00Z"));
                services.AddSingleton(clock.Object);
                services.RemoveAll<DbContextOptions<TeacherDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TeacherDbContext>>(); services.AddDbContext<TeacherDbContext>(o => o.UseInMemoryDatabase(database));
                services.RemoveAll<TeacherDbService>(); services.AddSingleton(Teachers.Object);
                services.RemoveAll<ISubjectResolver>(); services.AddSingleton(Subjects.Object);
                services.RemoveAll<IStudentInfoFetcher>(); services.AddSingleton(Students.Object);
                services.AddHttpClient(Ruoyu.Study.PortalAuthBff.Shared.Services.ListeningCalendarProxy.ClientName).ConfigurePrimaryHttpMessageHandler(() => new Handler(this));
                services.AddHttpClient<VocabularyStatisticsProxyService>().ConfigurePrimaryHttpMessageHandler(() => new Handler(this));
                services.AddAuthentication(BoundaryTestAuthHandler.AuthenticationScheme).AddScheme<AuthenticationSchemeOptions, BoundaryTestAuthHandler>(BoundaryTestAuthHandler.AuthenticationScheme, null);
            });
        }
        private sealed class Handler(Factory factory) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                lock (factory.Calls)
                {
                    factory.Calls.Add(request.RequestUri!.PathAndQuery);
                    factory.CredentialSeen |= request.Headers.Any(h => h.Key.Contains("Authorization", StringComparison.OrdinalIgnoreCase) || h.Key.Contains("App", StringComparison.OrdinalIgnoreCase));
                }
                return factory.Reply(request, ct);
            }
        }
    }
}
