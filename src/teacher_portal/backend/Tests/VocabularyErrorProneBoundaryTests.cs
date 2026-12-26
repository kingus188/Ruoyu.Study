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

public sealed class VocabularyErrorProneBoundaryTests
{
    private static readonly Guid Teacher = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Student = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Other = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static string Path => $"/api/admin/vocabulary/students/{Student}/error-prone";
    private static JsonObject Snapshot(int page = 1, int size = 20) => JsonNode.Parse($$"""
    {"studentId":"{{Student}}","requestNow":"2026-10-11T00:00:00Z","windowStart":"2026-09-11T00:00:00Z","windowEnd":"2026-10-11T00:00:00Z",
     "page":{{page}},"size":{{size}},"total":21,"thresholds":{"windowDays":30,"minimumAttempts":3,"errorRateThreshold":0.4,"minimumForgetCount":2,"secret":"secret"},
     "stateCoverageStart":null,"answerCoverageStart":"2026-09-12T00:00:00Z","knownStateLogCount":2147483648,"unknownStateLogCount":1,"historyInsufficient":true,"correctOptionId":"secret",
     "items":[{"wordKey":"word","meaningKey":"meaning","word":"Word","meaning":"Meaning","snapshotIncomplete":true,"attemptCount":8,"errorCount":4,"errorRate":0.5,
       "englishToChinese":{"attempts":4,"errors":3,"correctRate":0.25,"options":["secret"]},"chineseToEnglish":{"attempts":0,"errors":0,"correctRate":null,"correctOptionId":"secret"},
       "fillLetters":{"attempts":4,"errors":1,"correctRate":0.75,"answerWord":"secret","letterPattern":"secret","filledLetters":["secret"]},
       "lastAnsweredAt":"2026-10-10T00:00:00Z","recordedForgetCount":2,"forgetCount":null,"stateCoverageStart":null,"answerCoverageStart":"2026-09-12T00:00:00Z",
       "knownStateLogCount":2,"unknownStateLogCount":1,"historyInsufficient":true,"reasons":["high-error-rate","recorded-forgetting"],"questionId":"secret"}]}
    """)!.AsObject();
    private static HttpResponseMessage Response(int status, JsonNode data, bool success = true) => new((HttpStatusCode)status)
    { Content = new StringContent(new JsonObject { ["success"] = success, ["data"] = data, ["sql"] = "secret-sql" }.ToJsonString()) };
    private static HttpResponseMessage ErrorResponse(int status, string code) => new((HttpStatusCode)status)
    { Content = new StringContent(new JsonObject { ["success"] = false, ["code"] = code, ["message"] = "secret-sql-and-key" }.ToJsonString()) };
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
    [InlineData("garbage")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Http_InvalidStudent_Is400Async(string student)
    {
        using var factory = new Factory(); using var client = factory.Client();
        using var response = await client.GetAsync($"/api/admin/vocabulary/students/{student}/error-prone");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest); factory.Calls.Should().BeEmpty();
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
    [Fact]
    public async Task Http_Abort_PropagatesToStatisticsWithoutSuccessAsync()
    {
        using var factory = new Factory(); var called = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        factory.Reply = async (_, ct) => { called.SetResult(); try { await Task.Delay(Timeout.Infinite, ct); } catch (OperationCanceledException) { cancelled.SetResult(); throw; } return Response(200, Snapshot()); };
        using var client = factory.Client(); using var token = new CancellationTokenSource();
        var pending = client.GetAsync(Path, token.Token); await called.Task.WaitAsync(TimeSpan.FromSeconds(10)); token.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Theory]
    [InlineData("?page=1&page=1")][InlineData("?page=1&PAGE=1")]
    [InlineData("?size=20&SIZE=20")][InlineData("?size=20&size=20")]
    [InlineData("?page=")][InlineData("?size=")][InlineData("?page=1.5")][InlineData("?size=abc")]
    [InlineData("?page=0")][InlineData("?page=-1")][InlineData("?size=0")][InlineData("?size=101")]
    [InlineData("?page=2147483648")][InlineData("?page=2147483647&size=2")]
    public async Task Http_InvalidPaging_Is400WithoutStatisticsAsync(string query)
    {
        using var factory = new Factory(); using var client = factory.Client();
        using var response = await client.GetAsync(Path + query);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest); factory.Calls.Should().BeEmpty();
    }
    [Theory]
    [InlineData("", 1, 20)]
    [InlineData("?PAGE=%20%2B2%20&size=1&actor=admin&studentId=garbage&teacherId=garbage", 2, 1)]
    [InlineData("?page=2147483647&size=1", 2147483647, 1)]
    [InlineData("?page=2&size=100", 2, 100)]
    public async Task Http_CanonicalPagingCredentialIsolationAndNestedWhitelistAsync(string query, int page, int size)
    {
        using var factory = new Factory(); factory.Reply = (_, _) => Task.FromResult(Response(200, Snapshot(page, size)));
        using var client = factory.Client(); using var response = await client.GetAsync(Path + query);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Calls.Should().ContainSingle().Which.Should().Be($"/api/vocabulary/students/{Student}/error-prone?page={page}&size={size}");
        factory.CredentialSeen.Should().BeFalse();
        var text = await response.Content.ReadAsStringAsync(); text.Should().NotContain("secret").And.NotContain("options").And.NotContain("correctOptionId").And.NotContain("questionId");
        var data = JsonNode.Parse(text)!["data"]!;
        data["knownStateLogCount"]!.GetValue<long>().Should().Be(2147483648L);
        data["items"]![0]!["forgetCount"].Should().BeNull(); data["stateCoverageStart"].Should().BeNull();
        var expected = Snapshot(page, size)["items"]![0]!;
        var item = data["items"]![0]!;
        foreach (var key in new[] { "attemptCount", "errorCount", "errorRate", "englishToChinese", "chineseToEnglish" })
        {
            var value = expected[key]!.DeepClone();
            if (value is JsonObject direction) { direction.Remove("options"); direction.Remove("correctOptionId"); }
            JsonNode.DeepEquals(item[key], value).Should().BeTrue(key);
        }
        item["fillLetters"]!.AsObject().Count.Should().Be(3);
        item["fillLetters"]!["attempts"]!.GetValue<long>().Should().Be(4L);
        item["fillLetters"]!["errors"]!.GetValue<long>().Should().Be(1L);
        item["fillLetters"]!["correctRate"]!.GetValue<double>().Should().Be(0.75);
    }
    [Theory]
    [InlineData("owner")][InlineData("page")][InlineData("size")][InlineData("threshold")]
    [InlineData("items")][InlineData("too-many")][InlineData("missing-coverage")][InlineData("negative-count")]
    [InlineData("rate")][InlineData("reason")][InlineData("direction")][InlineData("forget-null")]
    [InlineData("count-shape")][InlineData("missing-ratio")][InlineData("invalid-date")]
    [InlineData("false-success")][InlineData("wrong-status")][InlineData("invalid-json")][InlineData("network")][InlineData("timeout")]
    public async Task Http_UnsafeShapeOrFailure_Fixed503Async(string scenario)
    {
        using var factory = new Factory(); var data = Snapshot(); var row = data["items"]![0]!;
        switch (scenario)
        {
            case "owner": data["studentId"] = Other.ToString(); break;
            case "page": data["page"] = 2; break;
            case "size": data["size"] = 1; break;
            case "threshold": data["thresholds"]!["errorRateThreshold"] = 2; break;
            case "items": data["items"] = new JsonObject(); break;
            case "too-many": data["items"] = new JsonArray(Enumerable.Range(0,21).Select(_ => row.DeepClone()).ToArray()); break;
            case "missing-coverage": data.Remove("stateCoverageStart"); break;
            case "negative-count": row["recordedForgetCount"] = -1; break;
            case "rate": row["errorRate"] = 1.1; break;
            case "reason": row["reasons"] = new JsonArray("secret"); break;
            case "direction": row["englishToChinese"]!["errors"] = 9; break;
            case "forget-null": row["forgetCount"] = 0; break;
            case "count-shape": data["total"] = (long)int.MaxValue + 1; break;
            case "missing-ratio": row["errorRate"] = null; break;
            case "invalid-date": row["lastAnsweredAt"] = "secret"; break;
        }
        factory.Reply = (_, _) => scenario switch
        {
            "invalid-json" => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("secret") }),
            "network" => Task.FromException<HttpResponseMessage>(new HttpRequestException("secret")),
            "timeout" => Task.FromException<HttpResponseMessage>(new TaskCanceledException("secret")),
            _ => Task.FromResult(Response(scenario == "wrong-status" ? 201 : 200, data, scenario != "false-success"))
        };
        using var client = factory.Client(); using var response = await client.GetAsync(Path);
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_SERVICE_UNAVAILABLE").And.NotContain("secret");
    }
    [Theory]
    [InlineData(400,"VOCAB_PAGING_INVALID",400)][InlineData(400,"VOCAB_STUDENT_ID_INVALID",400)]
    [InlineData(403,"VOCAB_PLAN_FORBIDDEN",403)][InlineData(404,"VOCAB_STUDENT_NOT_FOUND",404)]
    [InlineData(500,"VOCAB_STATISTICS_UNAVAILABLE",503)][InlineData(404,"SQL_SECRET",503)]
    public async Task Http_KnownErrorsAreFixed_UnknownErrorsFailClosedAsync(int status, string code, int expected)
    {
        using var factory = new Factory(); factory.Reply = (_, _) => Task.FromResult(ErrorResponse(status, code));
        using var client = factory.Client(); using var response = await client.GetAsync(Path);
        ((int)response.StatusCode).Should().Be(expected);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("secret").And.NotContain("SQL_SECRET");
    }
    [Theory][InlineData(true)][InlineData(false)]
    public async Task Http_EmptyPageOrForgettingWithoutAnswers_RetainsGlobalCoverageAsync(bool empty)
    {
        using var factory = new Factory(); var data = Snapshot(); var row = data["items"]![0]!;
        row["attemptCount"]=0; row["errorCount"]=0; row["errorRate"]=null; row["lastAnsweredAt"]=null;
        row["englishToChinese"] = new JsonObject { ["attempts"]=0,["errors"]=0,["correctRate"]=null };
        row["fillLetters"] = new JsonObject { ["attempts"]=0,["errors"]=0,["correctRate"]=null };
        row["reasons"] = new JsonArray("recorded-forgetting");
        if(empty) data["items"]=new JsonArray();
        factory.Reply = (_, _) => Task.FromResult(Response(200,data));
        using var client=factory.Client(); using var response=await client.GetAsync(Path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var output=JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!;
        output["historyInsufficient"]!.GetValue<bool>().Should().BeTrue();
        output["items"]!.AsArray().Count.Should().Be(empty?0:1);
    }
    [Fact]
    public async Task Http_OlderResponseWithoutFillLetters_UsesNoAnswersAsync()
    {
        using var factory = new Factory(); var data = Snapshot();
        data["items"]![0]!.AsObject().Remove("fillLetters");
        factory.Reply = (_, _) => Task.FromResult(Response(200, data));
        using var client = factory.Client(); using var response = await client.GetAsync(Path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var direction = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["items"]![0]!["fillLetters"]!;
        direction["attempts"]!.GetValue<long>().Should().Be(0);
        direction["errors"]!.GetValue<long>().Should().Be(0);
        direction["correctRate"].Should().BeNull();
    }
    [Theory]
    [InlineData("null")][InlineData("array")][InlineData("missing-attempts")][InlineData("missing-rate")]
    [InlineData("negative-attempts")][InlineData("negative-errors")][InlineData("fractional-count")][InlineData("overflow-count")]
    [InlineData("errors-exceed-attempts")][InlineData("negative-rate")][InlineData("rate-over-one")][InlineData("string-rate")]
    [InlineData("answered-null-rate")][InlineData("unanswered-with-rate")]
    public async Task Http_InvalidFillLetters_Fixed503Async(string scenario)
    {
        using var factory = new Factory(); var data = Snapshot(); var row = data["items"]![0]!;
        var direction = row["fillLetters"]!.AsObject();
        switch (scenario)
        {
            case "null": row["fillLetters"] = null; break;
            case "array": row["fillLetters"] = new JsonArray(); break;
            case "missing-attempts": direction.Remove("attempts"); break;
            case "missing-rate": direction.Remove("correctRate"); break;
            case "negative-attempts": direction["attempts"] = -1; break;
            case "negative-errors": direction["errors"] = -1; break;
            case "fractional-count": direction["attempts"] = 1.5; break;
            case "overflow-count": direction["attempts"] = 9223372036854775808m; break;
            case "errors-exceed-attempts": direction["errors"] = 5; break;
            case "negative-rate": direction["correctRate"] = -0.1; break;
            case "rate-over-one": direction["correctRate"] = 1.1; break;
            case "string-rate": direction["correctRate"] = "NaN"; break;
            case "answered-null-rate": direction["correctRate"] = null; break;
            case "unanswered-with-rate": direction["attempts"] = 0; direction["errors"] = 0; break;
        }
        factory.Reply = (_, _) => Task.FromResult(Response(200, data));
        using var client = factory.Client(); using var response = await client.GetAsync(Path);
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_SERVICE_UNAVAILABLE").And.NotContain("secret");
    }
    [Fact]
    public async Task Http_FillLettersCountsAcceptNonnegativeInt64Async()
    {
        using var factory = new Factory(); var data = Snapshot();
        data["items"]![0]!["fillLetters"] = new JsonObject { ["attempts"] = long.MaxValue, ["errors"] = 2147483648L, ["correctRate"] = 0.5 };
        factory.Reply = (_, _) => Task.FromResult(Response(200, data));
        using var client = factory.Client(); using var response = await client.GetAsync(Path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var direction = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["items"]![0]!["fillLetters"]!;
        direction["attempts"]!.GetValue<long>().Should().Be(long.MaxValue);
        direction["errors"]!.GetValue<long>().Should().Be(2147483648L);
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
            var database = "vocabulary-error-prone-" + Guid.NewGuid();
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
