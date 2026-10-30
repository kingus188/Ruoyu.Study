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
    private static string Path => $"/api/admin/vocabulary/students/{Student}/overview";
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
        if (scenario == "non-teacher") factory.Teachers.Setup(d => d.IsTeacherByUserId(It.IsAny<string>())).Returns(false);
        if (scenario == "no-english") factory.Subjects.Setup(s => s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns([1]);
        if (scenario == "unmanaged") factory.Students.Setup(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([new StudentInfo { Id = Other.ToString() }]);
        if (scenario == "teacher-failure") factory.Teachers.Setup(d => d.IsTeacherByUserId(It.IsAny<string>())).Throws(new InvalidOperationException("secret"));
        if (scenario == "subject-failure") factory.Subjects.Setup(s => s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Throws(new InvalidOperationException("secret"));
        if (scenario == "student-failure") factory.Students.Setup(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("secret"));
        using var client = factory.Client(scenario != "anonymous", scenario == "invalid-identity" ? "invalid" : null);
        using var response = await client.GetAsync(Path);
        ((int)response.StatusCode).Should().Be(status);
        factory.Calls.Should().BeEmpty();
        (await response.Content.ReadAsStringAsync()).Should().NotContain("secret");
    }

    [Theory]
    [InlineData("?tzOffsetMinutes=1&tzOffsetMinutes=1")]
    [InlineData("?tzOffsetMinutes=1&TZOFFSETMINUTES=1")]
    [InlineData("?tzOffsetMinutes=")]
    [InlineData("?tzOffsetMinutes=abc")]
    [InlineData("?tzOffsetMinutes=1.5")]
    [InlineData("?tzOffsetMinutes=-721")]
    [InlineData("?tzOffsetMinutes=841")]
    public async Task Http_InvalidQuery_Is400WithZeroDownstreamCallsAsync(string query)
    {
        using var factory = new Factory(); using var client = factory.Client();
        using var response = await client.GetAsync(Path + query);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest); factory.Calls.Should().BeEmpty();
    }
    [Theory]
    [InlineData("garbage")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Http_InvalidStudent_Is400Async(string student)
    {
        using var factory = new Factory(); using var client = factory.Client();
        using var response = await client.GetAsync($"/api/admin/vocabulary/students/{student}/overview");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest); factory.Calls.Should().BeEmpty();
    }
    [Theory]
    [InlineData("", "480")]
    [InlineData("?TZOFFSETMINUTES=%20%2B480%20&actor=admin&studentId=garbage&teacherId=garbage", "480")]
    [InlineData("?tzOffsetMinutes=-720", "480")]
    [InlineData("?tzOffsetMinutes=840", "480")]
    public async Task Http_CanonicalCredentialFreeOutbound_WhitelistSuccessAsync(string query, string offset)
    {
        using var factory = new Factory();
        factory.Reply = (_, _) => { var value = Overview(); value["tzOffsetMinutes"] = int.Parse(offset); return Task.FromResult(Response(200, value)); };
        using var client = factory.Client(); using var response = await client.GetAsync(Path + query);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Calls.Should().ContainSingle().Which.Should().Be($"/api/vocabulary/students/{Student}/overview?tzOffsetMinutes={offset}");
        factory.CredentialSeen.Should().BeFalse();
        var text = await response.Content.ReadAsStringAsync(); text.Should().NotContain("secret");
        var data = JsonNode.Parse(text)!["data"]!;
        data["vocabularySize"]!.GetValue<int>().Should().Be(3); data["stages"]!["new"]!.GetValue<int>().Should().Be(7);
    }
    [Theory]
    [InlineData("owner")]
    [InlineData("plan-owner")]
    [InlineData("negative-count")]
    [InlineData("missing-stage")]
    [InlineData("invalid-date")]
    [InlineData("invalid-enum")]
    [InlineData("finished-active")]
    [InlineData("controller-owner")]
    [InlineData("missing-plan")]
    [InlineData("wrong-offset")]
    [InlineData("wrong-type")]
    [InlineData("overflow-count")]
    [InlineData("invalid-unit")]
    [InlineData("duplicate-segment-book")]
    [InlineData("segment-first-book-mismatch")]
    [InlineData("empty-segments")]
    [InlineData("false-success")]
    [InlineData("wrong-status")]
    [InlineData("invalid-json")]
    [InlineData("network")]
    [InlineData("timeout")]
    public async Task Http_UnsafeOrFailedUpstream_IsFixed503Async(string scenario)
    {
        using var factory = new Factory(); var value = Overview();
        switch (scenario)
        {
            case "owner": value["studentId"] = Other.ToString(); break;
            case "plan-owner": value["plan"]!["studentId"] = Other.ToString(); break;
            case "negative-count": value["vocabularySize"] = -1; break;
            case "missing-stage": value["stages"]!.AsObject().Remove("mastered"); break;
            case "invalid-date": value["localDate"] = "invalid"; break;
            case "invalid-enum": value["plan"]!["controller"] = "admin"; break;
            case "finished-active": value["plan"]!["status"] = "Ended"; break;
            case "controller-owner": value["plan"]!["controllerTeacherId"] = null; break;
            case "missing-plan": value.Remove("plan"); break;
            case "wrong-offset": value["tzOffsetMinutes"] = 0; break;
            case "wrong-type": value["stages"]!["mastered"] = "3"; break;
            case "overflow-count": value["vocabularySize"] = (long)int.MaxValue + 1; break;
            case "invalid-unit": value["plan"]!["unitIds"] = new JsonArray(123); break;
            case "duplicate-segment-book": value["plan"]!["segments"] = new JsonArray(Segment("fixture-book"), Segment("fixture-book")); break;
            case "segment-first-book-mismatch": value["plan"]!["segments"] = new JsonArray(Segment("other-book"), Segment("fixture-book")); break;
            case "empty-segments": value["plan"]!["segments"] = new JsonArray(); break;
        }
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
    public async Task OverviewAcceptsReviewOnlyScopeWithoutLosingHistoricalStatistics()
    {
        using var factory = new Factory();
        var overview = Overview();
        overview["plan"]!["bookId"] = "";
        overview["plan"]!["unitIds"] = null;
        overview["plan"]!["segments"] = new JsonArray();
        overview["plan"]!["totalWords"] = 0;
        factory.Reply = (_, _) => Task.FromResult(Response(200, overview));
        using var client = factory.Client();
        using var response = await client.GetAsync(Path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var data = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!;
        data["plan"]!["segments"]!.ToJsonString().Should().Be("[]");
        data["vocabularySize"]!.GetValue<int>().Should().Be(3);
    }

    [Fact]
    public async Task Http_PlanSegmentsAreProjectedInOrderAndLegacyPlansGetOneSegmentAsync()
    {
        using var factory = new Factory();
        var value = Overview();
        value["plan"]!["segments"] = new JsonArray(Segment("fixture-book", "unit-1"), Segment("second-book"));
        factory.Reply = (_, _) => Task.FromResult(Response(200, value));
        using var client = factory.Client();
        using var response = await client.GetAsync(Path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync(); text.Should().NotContain("secret");
        var segments = JsonNode.Parse(text)!["data"]!["plan"]!["segments"]!.AsArray();
        segments.Select(segment => segment!["bookId"]!.GetValue<string>()).Should().Equal("fixture-book", "second-book");
        segments[1]!["unitIds"].Should().BeNull();

        factory.Reply = (_, _) => Task.FromResult(Response(200, Overview()));
        using var legacy = await client.GetAsync(Path);
        var single = JsonNode.Parse(await legacy.Content.ReadAsStringAsync())!["data"]!["plan"]!["segments"]!.AsArray();
        single.Should().ContainSingle();
        single[0]!["bookId"]!.GetValue<string>().Should().Be("fixture-book");
        single[0]!["unitIds"]!.AsArray().Select(unit => unit!.GetValue<string>()).Should().Equal("unit-1");
    }
    [Fact]
    public async Task Http_NoActiveAndNoCards_IsRealZeroSnapshotAsync()
    {
        using var factory = new Factory(); var value = Overview(); value["plan"] = null;
        value["vocabularySize"] = 0; value["dueReviews"] = 0;
        foreach (var stage in new[] { "new", "learning", "familiar", "mastered" }) value["stages"]![stage] = 0;
        factory.Reply = (_, _) => Task.FromResult(Response(200, value));
        using var client = factory.Client(); using var response = await client.GetAsync(Path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var data = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!;
        data["plan"].Should().BeNull(); data["vocabularySize"]!.GetValue<int>().Should().Be(0);
    }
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
        public bool CredentialSeen { get; private set; }
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Reply { get; set; } = (_, _) => Task.FromResult(Response(200, Overview()));
        public Factory()
        {
            Teachers.Setup(d => d.IsTeacherByUserId(Teacher.ToString())).Returns(true);
            Subjects.Setup(s => s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns([3]);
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
                factory.Calls.Add(request.RequestUri!.PathAndQuery);
                factory.CredentialSeen |= request.Headers.Any(h => h.Key.Contains("Authorization", StringComparison.OrdinalIgnoreCase) || h.Key.Contains("App", StringComparison.OrdinalIgnoreCase));
                return factory.Reply(request, ct);
            }
        }
    }
}
