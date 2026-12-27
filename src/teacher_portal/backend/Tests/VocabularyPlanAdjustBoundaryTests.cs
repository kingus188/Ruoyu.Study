using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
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

/// <summary>
/// HTTP-level tests with in-process Student and Homework stubs (IKLY0R): a teacher adjusts a
/// student-controlled plan through PUT plans/{planId} (whitelisted body, version pass-through; the
/// Student service transfers control to that teacher, ADR-0019 continuous plans), the ordered book
/// list is rebuilt from validated values, and assign never adopts or modifies an existing active plan.
/// </summary>
public sealed class VocabularyPlanAdjustBoundaryTests
{
    private static readonly Guid Teacher = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Student = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Plan = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private static JsonObject StudentPlan(int version, string bookId = "book-1", int dailyNewWords = 20) => new()
    {
        ["id"] = Plan.ToString(),
        ["studentId"] = Student.ToString(),
        ["bookId"] = bookId,
        ["unitIds"] = new JsonArray("u1"),
        ["dailyNewWords"] = dailyNewWords,
        ["controller"] = "Student",
        ["controllerTeacherId"] = null,
        ["status"] = "Active",
        ["startDate"] = "2026-10-11",
        ["totalWords"] = 120,
        ["version"] = version,
    };

    private static HttpResponseMessage Envelope(JsonNode? data, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(new JsonObject { ["success"] = true, ["data"] = data }.ToJsonString(), Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Failure(HttpStatusCode status, string code) =>
        new(status) { Content = new StringContent(new JsonObject { ["success"] = false, ["code"] = code, ["message"] = "stub" }.ToJsonString(), Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Http_TeacherAdjustsStudentControlledPlan_ForwardsWhitelistedBodyWithVersionAsync()
    {
        using var factory = new Factory();
        factory.StudentReply = request => request.Method == HttpMethod.Put
            ? Envelope(StudentPlan(5, "book-2", 30))
            : Envelope(new JsonObject { ["plans"] = new JsonArray(StudentPlan(4)) });
        using var client = factory.Client();

        // Client-supplied actor/teacherId/controller/studentId must not reach the Student service.
        var input = new JsonObject
        {
            ["version"] = 4,
            ["bookId"] = " book-2 ",
            ["unitIds"] = new JsonArray("u2", "u1"),
            ["dailyNewWords"] = 30,
            ["actor"] = new JsonObject { ["type"] = "student" },
            ["teacherId"] = "99999999-9999-9999-9999-999999999999",
            ["controller"] = "Teacher",
            ["studentId"] = "99999999-9999-9999-9999-999999999999",
        }.ToJsonString();
        using var response = await client.PutAsync(
            $"/api/admin/vocabulary/plans/{Plan}", new StringContent(input, Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var data = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!;
        data["controller"]!.GetValue<string>().Should().Be("Student");
        data["version"]!.GetValue<int>().Should().Be(5);

        factory.StudentCalls.Select(call => $"{call.Method} {call.Path}").Should().Equal(
            "POST /api/vocabulary/plans/batch-get",
            $"PUT /api/vocabulary/plans/{Plan}");
        var put = JsonNode.Parse(factory.StudentCalls[1].Body!)!.AsObject();
        put.Select(property => property.Key).Should().BeEquivalentTo("actor", "version", "bookId", "unitIds", "dailyNewWords");
        put["actor"]!.AsObject().Select(property => property.Key).Should().BeEquivalentTo("type", "teacherId");
        put["actor"]!["type"]!.GetValue<string>().Should().Be("teacher");
        put["actor"]!["teacherId"]!.GetValue<string>().Should().Be(Teacher.ToString());
        put["version"]!.GetValue<int>().Should().Be(4);
        put["bookId"]!.GetValue<string>().Should().Be("book-2");
        put["unitIds"]!.AsArray().Select(unit => unit!.GetValue<string>()).Should().Equal("u2", "u1");
        put["dailyNewWords"]!.GetValue<int>().Should().Be(30);
        factory.CredentialSeen.Should().BeFalse();
        factory.HomeworkCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task Http_TeacherAdjustsBookList_ForwardsCanonicalSegmentsAsync()
    {
        using var factory = new Factory();
        factory.StudentReply = request => request.Method == HttpMethod.Put
            ? Envelope(StudentPlan(5))
            : Envelope(new JsonObject { ["plans"] = new JsonArray(StudentPlan(4)) });
        using var client = factory.Client();

        var input = """
            {"version":4,"dailyNewWords":25,"segments":[
              {"bookId":" book-1 ","unitIds":["u1","u2"],"secret":"x"},
              {"bookId":"book-2","unitIds":[]},
              {"BookId":"book-3"},
              {"bookId":"book-4","unitIds":null}]}
            """;
        using var response = await client.PutAsync(
            $"/api/admin/vocabulary/plans/{Plan}", new StringContent(input, Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var put = JsonNode.Parse(factory.StudentCalls[1].Body!)!.AsObject();
        put.Select(property => property.Key).Should().BeEquivalentTo("actor", "version", "segments", "dailyNewWords");
        var segments = put["segments"]!.AsArray();
        segments.Select(segment => segment!["bookId"]!.GetValue<string>()).Should().Equal("book-1", "book-2", "book-3", "book-4");
        segments[0]!.AsObject().Select(property => property.Key).Should().BeEquivalentTo("bookId", "unitIds");
        segments[0]!["unitIds"]!.AsArray().Select(unit => unit!.GetValue<string>()).Should().Equal("u1", "u2");
        segments[1]!["unitIds"].Should().BeNull();
        segments[2]!["unitIds"].Should().BeNull();
        segments[3]!["unitIds"].Should().BeNull();
        put["actor"]!["type"]!.GetValue<string>().Should().Be("teacher");
    }

    [Theory]
    [InlineData("""{"version":4,"segments":"book-1"}""", "VOCAB_PLAN_SCOPE_INVALID")]
    [InlineData("""{"version":4,"segments":[{"bookId":""}]}""", "VOCAB_PLAN_SCOPE_INVALID")]
    [InlineData("""{"version":4,"segments":[{"bookId":"b","unitIds":[1]}]}""", "VOCAB_PLAN_SCOPE_INVALID")]
    [InlineData("""{"version":4,"segments":[{"bookId":"b"}],"Segments":[{"bookId":"c"}]}""", "VOCAB_PLAN_SCOPE_INVALID")]
    [InlineData("""{"version":4,"segments":[{"bookId":"b","unitIds":[" "]}]}""", "VOCAB_UNIT_IDS_INVALID")]
    [InlineData("""{"version":4,"bookId":"b","segments":[{"bookId":"b"}]}""", "VOCAB_INVALID_REQUEST")]
    public async Task Http_InvalidBookList_Is400WithoutStudentWriteAsync(string input, string code)
    {
        using var factory = new Factory();
        factory.StudentReply = _ => Envelope(new JsonObject { ["plans"] = new JsonArray(StudentPlan(4)) });
        using var client = factory.Client();

        using var response = await client.PutAsync(
            $"/api/admin/vocabulary/plans/{Plan}", new StringContent(input, Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(code);
        factory.StudentCalls.Should().NotContain(call => call.Method == HttpMethod.Put);
    }

    [Fact]
    public async Task Http_AdjustWithStaleVersion_PassesThrough409Async()
    {
        using var factory = new Factory();
        factory.StudentReply = request => request.Method == HttpMethod.Put
            ? Failure(HttpStatusCode.Conflict, "VOCAB_PLAN_VERSION_CONFLICT")
            : Envelope(new JsonObject { ["plans"] = new JsonArray(StudentPlan(6)) });
        using var client = factory.Client();

        using var response = await client.PutAsync(
            $"/api/admin/vocabulary/plans/{Plan}",
            new StringContent("""{"version":5,"dailyNewWords":30}""", Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_PLAN_VERSION_CONFLICT");
        JsonNode.Parse(factory.StudentCalls[1].Body!)!["version"]!.GetValue<int>().Should().Be(5);
    }

    [Fact]
    public async Task Http_AssignToStudentWithOwnPlan_ReturnsHasActivePlanWithoutAdoptOrWritesAsync()
    {
        using var factory = new Factory();
        factory.StudentReply = _ => Envelope(new JsonObject { ["active"] = StudentPlan(4), ["latestFinished"] = null });
        using var client = factory.Client();

        var input = new JsonObject
        {
            ["studentIds"] = new JsonArray(Student.ToString()),
            ["bookId"] = "book-1",
            ["unitIds"] = new JsonArray("u1"),
            ["dailyNewWords"] = 20,
            ["title"] = "背单词打卡",
        }.ToJsonString();
        using var response = await client.PostAsync(
            "/api/admin/vocabulary/assign", new StringContent(input, Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var entry = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["results"]![0]!;
        entry["status"]!.GetValue<string>().Should().Be("hasActivePlan");
        entry["planId"]!.GetValue<string>().Should().Be(Plan.ToString());

        factory.StudentCalls.Select(call => $"{call.Method} {call.Path}").Should().Equal(
            $"GET /api/vocabulary/students/{Student}/plan");
        factory.StudentCalls.Should().NotContain(call => call.Path.Contains("/adopt"));
        factory.HomeworkCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task Http_AssignOrderedBooks_ForwardsTheCompleteListAsync()
    {
        using var factory = new Factory();
        factory.StudentReply = request => request.Method == HttpMethod.Post
            ? Envelope(StudentPlan(0))
            : Envelope(new JsonObject { ["active"] = null, ["latestFinished"] = null });
        using var client = factory.Client();

        var input = new JsonObject
        {
            ["studentIds"] = new JsonArray(Student.ToString()),
            ["segments"] = new JsonArray(
                new JsonObject { ["bookId"] = " book-1 ", ["unitIds"] = new JsonArray("u2", "u1") },
                new JsonObject { ["bookId"] = "book-2" }),
            ["dailyNewWords"] = 15,
        }.ToJsonString();
        using var response = await client.PostAsync(
            "/api/admin/vocabulary/assign", new StringContent(input, Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["results"]![0]!["status"]!.GetValue<string>().Should().Be("created");
        factory.StudentCalls.Select(call => $"{call.Method} {call.Path}").Should().Equal(
            $"GET /api/vocabulary/students/{Student}/plan",
            $"POST /api/vocabulary/students/{Student}/plans");
        var post = JsonNode.Parse(factory.StudentCalls[1].Body!)!.AsObject();
        post.Select(property => property.Key).Should().BeEquivalentTo("actor", "segments", "dailyNewWords");
        post["segments"]!.ToJsonString().Should().Be("[{\"bookId\":\"book-1\",\"unitIds\":[\"u2\",\"u1\"]},{\"bookId\":\"book-2\",\"unitIds\":null}]");
        post["dailyNewWords"]!.GetValue<int>().Should().Be(15);
        post["actor"]!["type"]!.GetValue<string>().Should().Be("teacher");
        factory.HomeworkCalls.Should().BeEmpty();
    }

    [Theory]
    [InlineData("""{"studentIds":["{student}"],"segments":[],"dailyNewWords":20}""", "VOCAB_PLAN_SCOPE_INVALID")]
    [InlineData("""{"studentIds":["{student}"],"segments":[{"bookId":""}],"dailyNewWords":20}""", "VOCAB_PLAN_SCOPE_INVALID")]
    [InlineData("""{"studentIds":["{student}"],"bookId":"book-1","segments":[{"bookId":"book-1"}],"dailyNewWords":20}""", "VOCAB_INVALID_REQUEST")]
    public async Task Http_AssignInvalidBookList_Is400WithoutStudentCallsAsync(string input, string code)
    {
        using var factory = new Factory();
        factory.StudentReply = _ => Envelope(new JsonObject { ["active"] = null, ["latestFinished"] = null });
        using var client = factory.Client();

        using var response = await client.PostAsync("/api/admin/vocabulary/assign",
            new StringContent(input.Replace("{student}", Student.ToString()), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(code);
        factory.StudentCalls.Should().BeEmpty();
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        public Mock<TeacherDbService> Teachers { get; } = new(Mock.Of<IServiceProvider>(), Mock.Of<ILogger<TeacherDbService>>());

        public Mock<ISubjectResolver> Subjects { get; } = new();

        public Mock<IStudentInfoFetcher> Students { get; } = new();

        public List<(HttpMethod Method, string Path, string? Body)> StudentCalls { get; } = [];

        public List<string> HomeworkCalls { get; } = [];

        public bool CredentialSeen { get; private set; }

        public Func<HttpRequestMessage, HttpResponseMessage> StudentReply { get; set; } = _ => Envelope(null);

        public Factory()
        {
            Teachers.Setup(d => d.IsTeacherByUserIdAsync(Teacher.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
            Subjects.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([3]);
            Students.Setup(s => s.FetchAsync(Teacher.ToString(), It.IsAny<CancellationToken>()))
                .ReturnsAsync([new StudentInfo { Id = Student.ToString(), Name = "Fixture" }]);
        }

        public HttpClient Client()
        {
            var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer", new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", Teacher.ToString())])));
            return client;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            var database = "vocabulary-adjust-" + Guid.NewGuid();
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<TeacherDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TeacherDbContext>>();
                services.AddDbContext<TeacherDbContext>(o => o.UseInMemoryDatabase(database));
                services.RemoveAll<TeacherDbService>();
                services.AddSingleton(Teachers.Object);
                services.RemoveAll<ISubjectResolver>();
                services.AddSingleton(Subjects.Object);
                services.RemoveAll<IStudentInfoFetcher>();
                services.AddSingleton(Students.Object);
                services.AddHttpClient<VocabularyPlanProxyService>().ConfigurePrimaryHttpMessageHandler(() => new StudentHandler(this));
                services.AddHttpClient("HomeworkService").ConfigurePrimaryHttpMessageHandler(() => new HomeworkHandler(this));
                services.AddAuthentication(BoundaryTestAuthHandler.AuthenticationScheme)
                    .AddScheme<AuthenticationSchemeOptions, BoundaryTestAuthHandler>(BoundaryTestAuthHandler.AuthenticationScheme, null);
            });
        }

        private sealed class StudentHandler(Factory factory) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                factory.CredentialSeen |= request.Headers.Any(h => h.Key.Contains("Authorization", StringComparison.OrdinalIgnoreCase));
                var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
                factory.StudentCalls.Add((request.Method, request.RequestUri!.AbsolutePath, body));
                return factory.StudentReply(request);
            }
        }

        private sealed class HomeworkHandler(Factory factory) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                factory.HomeworkCalls.Add($"{request.Method} {request.RequestUri!.AbsolutePath}");
                return Task.FromResult(Envelope(new JsonObject { ["items"] = new JsonArray(), ["totalCount"] = 0 }));
            }
        }
    }
}
