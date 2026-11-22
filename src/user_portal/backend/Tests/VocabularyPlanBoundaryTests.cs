using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Nodes;
using FluentAssertions;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

public sealed class VocabularyPlanBoundaryTests
{
    private const string StudentId = "11111111-1111-1111-1111-111111111111";
    private const string OtherId = "22222222-2222-2222-2222-222222222222";
    private const string PlanId = "33333333-3333-3333-3333-333333333333";

    private static HttpClient Client(VocabularyFactory factory, bool authenticated = true)
    {
        factory.AllowedStudents = new() { new StudentInfo { Id = StudentId, Name = "Fixture student" } };
        var client = factory.CreateClient();
        if (authenticated)
        {
            var token = new JwtSecurityToken(claims: new[] { new Claim("sub", "fixture-account") });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                new JwtSecurityTokenHandler().WriteToken(token));
        }
        return client;
    }
    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");
    private static JsonObject Plan(string owner = StudentId, string controller = "Student") => new()
    {
        ["id"] = PlanId, ["studentId"] = owner, ["controller"] = controller, ["dailyNewWords"] = 20,
        ["bookId"] = "book", ["version"] = 1, ["status"] = "Active"
    };

    [Fact]
    public async Task AuthenticationAndMappingFailuresNeverCallVocabularyAsync()
    {
        using var factory = new VocabularyFactory();
        using var anonymous = Client(factory, false);
        (await anonymous.GetAsync($"/api/vocabulary/catalog/books?studentId={StudentId}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var client = Client(factory);
        foreach (var path in new[] { "/api/vocabulary/catalog/books", $"/api/vocabulary/catalog/books?studentId={OtherId}", $"/api/vocabulary/catalog/books/unit-practice?studentId={OtherId}", $"/api/vocabulary/students/{OtherId}/plan" })
            (await client.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        factory.StudentFetcherException = new HttpRequestException("private error");
        (await client.GetAsync($"/api/vocabulary/catalog/books?studentId={StudentId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        factory.Handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("POST")]
    public async Task ForeignPlanAndMissingPlanNeverReachWritesAsync(string method)
    {
        using var factory = new VocabularyFactory();
        using var client = Client(factory);
        factory.Handler.Plan = Plan(OtherId);
        var path = $"/api/vocabulary/plans/{PlanId}" + (method == "POST" ? "/end" : "") + $"?studentId={StudentId}";
        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path) { Content = Json("{\"version\":1,\"dailyNewWords\":30}") });
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().NotContain(OtherId);
        factory.Handler.Requests.Should().ContainSingle().Which.Path.Should().EndWith("plans/batch-get");
        factory.Handler.Plan = null;
        response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path) { Content = Json("{\"version\":1}") });
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        factory.Handler.Requests.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("{\"bookId\":\"book\",\"dailyNewWords\":0}")]
    [InlineData("{\"bookId\":\"book\",\"dailyNewWords\":201}")]
    [InlineData("{\"bookId\":\" \" ,\"dailyNewWords\":20}")]
    [InlineData("{\"bookId\":\"book\",\"dailyNewWords\":20,\"DailyNewWords\":30}")]
    [InlineData("{\"bookId\":\"book\",\"bookId\":\"other\",\"dailyNewWords\":20}")]
    [InlineData("{\"bookId\":\"book\",\"dailyNewWords\":20,\"unitIds\":[null]}")]
    [InlineData("{\"bookId\":\"book\",\"dailyNewWords\":20,\"unitIds\":[\" \" ]}")]
    [InlineData("[]")]
    public async Task InvalidCreateNeverCallsStudentAsync(string body)
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        (await client.PostAsync($"/api/vocabulary/students/{StudentId}/plans", Json(body))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task InvalidIdsQueriesAndMissingVersionReturn400Async()
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        foreach (var path in new[] { $"catalog/books?studentId={StudentId}&StudentId={StudentId}", "students/not-guid/plan", "students/00000000-0000-0000-0000-000000000000/plan" })
            (await client.GetAsync("/api/vocabulary/" + path)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PutAsync($"/api/vocabulary/plans/{PlanId}?studentId={StudentId}", Json("{\"dailyNewWords\":30}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/vocabulary/plans/not-guid/end?studentId={StudentId}", Json("{}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateReadUpdateEndUseCanonicalContractWithoutCredentialsAsync()
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        (await client.PostAsync($"/api/vocabulary/students/{StudentId}/plans?secret=ignored", Json("{\"BookId\":\" book \",\"bookId\":\" book \",\"dailyNewWords\":30,\"unitIds\":[\"second\",\"first\"],\"actor\":{\"type\":\"teacher\"},\"teacherId\":\"fake\"}"))).StatusCode.Should().Be(HttpStatusCode.OK);
        var create = factory.Handler.Requests.Single();
        create.Body!["actor"]!["type"]!.GetValue<string>().Should().Be("student");
        create.Body.Count.Should().Be(4); create.Body["bookId"]!.GetValue<string>().Should().Be("book");
        create.Body["unitIds"]!.ToJsonString().Should().Be("[\"second\",\"first\"]");
        create.Path.Should().Be($"/api/vocabulary/students/{StudentId}/plans");
        factory.Handler.Plan = Plan();
        var response = await client.GetAsync($"/api/vocabulary/students/{StudentId}/plan");
        var state = JsonNode.Parse(await response.Content.ReadAsStringAsync());
        state!["data"]!["active"]!["id"]!.GetValue<string>().Should().Be(PlanId);
        state["data"]!["latestFinished"].Should().BeNull();
        (await client.PutAsync($"/api/vocabulary/plans/{PlanId}?studentId={StudentId}", Json("{\"version\":1,\"bookId\":\"new-book\",\"unitIds\":[],\"dailyNewWords\":40}"))).StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Handler.Requests.Last().Body!["unitIds"]!.ToJsonString().Should().Be("[]");
        (await client.PostAsync($"/api/vocabulary/plans/{PlanId}/end?studentId={StudentId}", Json("{\"actor\":{\"type\":\"teacher\"},\"teacherId\":\"fake\"}"))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        factory.Handler.Requests.Should().NotContain(request => request.Path.EndsWith("/end"));
        factory.Handler.Requests.Should().OnlyContain(request => !request.HasCredentials);
    }

    [Theory]
    [InlineData("2026-10-15T06:00:00.1234567+00:00")]
    [InlineData(null)]
    public async Task GetPlanPassesActiveTeacherAdjustedAtThroughUnchangedAsync(string? adjustedAt)
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        var active = Plan(); active["teacherAdjustedAt"] = adjustedAt;
        factory.Handler.Plan = active;
        var response = await client.GetAsync($"/api/vocabulary/students/{StudentId}/plan");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var data = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!.AsObject();
        data["active"]!.AsObject().ContainsKey("teacherAdjustedAt").Should().BeTrue();
        var passed = data["active"]!["teacherAdjustedAt"]?.GetValue<string>();
        passed.Should().Be(adjustedAt);
        data["latestFinished"].Should().BeNull();
        factory.Handler.Requests.Should().ContainSingle().Which.Path.Should().Be($"/api/vocabulary/students/{StudentId}/plan");
    }

    [Theory]
    [InlineData("{\"version\":1,\"dailyNewWords\":10}")]
    [InlineData("{\"version\":1,\"dailyNewWords\":20}")]
    [InlineData("{\"version\":1,\"dailyNewWords\":30,\"bookId\":\"book\"}")]
    [InlineData("{\"version\":1,\"dailyNewWords\":30,\"unitIds\":[]}")]
    public async Task TeacherControlledRestrictionIsEnforcedBeforeWritesAsync(string body)
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        factory.Handler.Plan = Plan(controller: "Teacher");
        (await client.PutAsync($"/api/vocabulary/plans/{PlanId}?studentId={StudentId}", Json(body))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PostAsync($"/api/vocabulary/plans/{PlanId}/end?studentId={StudentId}", Json("{\"actor\":{\"type\":\"teacher\"}}"))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        factory.Handler.Requests.Should().OnlyContain(r => r.Path.EndsWith("batch-get"));
        (await client.PutAsync($"/api/vocabulary/plans/{PlanId}?studentId={StudentId}", Json("{\"version\":1,\"dailyNewWords\":30}"))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static JsonObject TwoUnitTeacherPlan()
    {
        var plan = Plan(controller: "Teacher");
        plan["unitIds"] = new JsonArray("u1", "u2");
        plan["segments"] = new JsonArray(new JsonObject { ["bookId"] = "book", ["unitIds"] = new JsonArray("u1", "u2") });
        return plan;
    }

    [Theory]
    // Append units and a book (scenario 22), or turn partial units into the whole book; daily may stay equal.
    [InlineData("{\"version\":1,\"dailyNewWords\":20,\"segments\":[{\"bookId\":\"book\",\"unitIds\":[\"u1\",\"u2\",\"u3\"]},{\"bookId\":\"book-b\",\"unitIds\":null}]}")]
    [InlineData("{\"version\":1,\"segments\":[{\"bookId\":\"book\",\"unitIds\":[]}]}")]
    [InlineData("{\"version\":1,\"dailyNewWords\":25,\"segments\":[{\"bookId\":\"book\",\"unitIds\":[\"u1\",\"u2\"]}]}")]
    public async Task StudentMayExpandTeacherControlledBookListAsync(string body)
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        factory.Handler.Plan = TwoUnitTeacherPlan();
        (await client.PutAsync($"/api/vocabulary/plans/{PlanId}?studentId={StudentId}", Json(body))).StatusCode.Should().Be(HttpStatusCode.OK);
        var put = factory.Handler.Requests.Last();
        put.Path.Should().Be($"/api/vocabulary/plans/{PlanId}");
        put.Body!["actor"]!["type"]!.GetValue<string>().Should().Be("student");
        put.Body["segments"]!.AsArray()[0]!.AsObject().Select(pair => pair.Key).Should().BeEquivalentTo("bookId", "unitIds");
    }

    [Theory]
    // Remove a unit, remove while appending (scenario 23), reorder units, swap the book, reorder books,
    // lower the daily count, or mix legacy fields with segments.
    [InlineData("{\"version\":1,\"segments\":[{\"bookId\":\"book\",\"unitIds\":[\"u1\"]}]}", HttpStatusCode.Forbidden)]
    [InlineData("{\"version\":1,\"segments\":[{\"bookId\":\"book\",\"unitIds\":[\"u1\"]},{\"bookId\":\"book-b\",\"unitIds\":null}]}", HttpStatusCode.Forbidden)]
    [InlineData("{\"version\":1,\"segments\":[{\"bookId\":\"book\",\"unitIds\":[\"u2\",\"u1\"]}]}", HttpStatusCode.Forbidden)]
    [InlineData("{\"version\":1,\"segments\":[{\"bookId\":\"book-b\",\"unitIds\":null}]}", HttpStatusCode.Forbidden)]
    [InlineData("{\"version\":1,\"segments\":[{\"bookId\":\"book-b\",\"unitIds\":null},{\"bookId\":\"book\",\"unitIds\":[\"u1\",\"u2\"]}]}", HttpStatusCode.Forbidden)]
    [InlineData("{\"version\":1,\"dailyNewWords\":19,\"segments\":[{\"bookId\":\"book\",\"unitIds\":[\"u1\",\"u2\",\"u3\"]}]}", HttpStatusCode.Forbidden)]
    [InlineData("{\"version\":1,\"bookId\":\"book\",\"segments\":[{\"bookId\":\"book\",\"unitIds\":null}]}", HttpStatusCode.BadRequest)]
    [InlineData("{\"version\":1,\"segments\":[{\"bookId\":\"book\"},{\"bookId\":\"book\"}]}", HttpStatusCode.BadRequest)]
    [InlineData("{\"version\":1,\"segments\":[]}", HttpStatusCode.BadRequest)]
    [InlineData("{\"version\":1,\"segments\":[{\"bookId\":\"book\",\"unitIds\":\"u1\"}]}", HttpStatusCode.BadRequest)]
    public async Task StudentShrinkingTeacherControlledBookListNeverWritesAsync(string body, HttpStatusCode expected)
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        factory.Handler.Plan = TwoUnitTeacherPlan();
        (await client.PutAsync($"/api/vocabulary/plans/{PlanId}?studentId={StudentId}", Json(body))).StatusCode.Should().Be(expected);
        factory.Handler.Requests.Should().NotContain(r => !r.Path.EndsWith("batch-get"));
    }

    [Fact]
    public async Task CreateAndOwnPlanUpdateForwardTheCanonicalBookListAsync()
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        (await client.PostAsync($"/api/vocabulary/students/{StudentId}/plans", Json("{\"dailyNewWords\":20,\"segments\":[{\"bookId\":\" a \",\"unitIds\":[\" u1 \"],\"extra\":1},{\"BookId\":\"b\",\"unitIds\":[]}]}"))).StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Handler.Requests.Single().Body!["segments"]!.ToJsonString().Should().Be("[{\"bookId\":\"a\",\"unitIds\":[\"u1\"]},{\"bookId\":\"b\",\"unitIds\":null}]");
        factory.Handler.Plan = Plan();
        // A student-controlled plan may drop or reorder books; the domain service decides the rest.
        (await client.PutAsync($"/api/vocabulary/plans/{PlanId}?studentId={StudentId}", Json("{\"version\":1,\"segments\":[{\"bookId\":\"b\"}]}"))).StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Handler.Requests.Last().Body!["segments"]!.ToJsonString().Should().Be("[{\"bookId\":\"b\",\"unitIds\":null}]");
    }

    [Theory]
    [InlineData(404, "VOCAB_BOOK_NOT_FOUND")]
    [InlineData(422, "VOCAB_BOOK_DISABLED")]
    [InlineData(409, "VOCAB_PLAN_VERSION_CONFLICT")]
    [InlineData(500, "VOCAB_PLAN_INTERNAL")]
    public async Task UpstreamErrorsHaveFixedMessagesAsync(int status, string code)
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        factory.Handler.Status = status; factory.Handler.Code = code;
        var response = await client.GetAsync($"/api/vocabulary/catalog/books?studentId={StudentId}");
        ((int)response.StatusCode).Should().Be(status == 500 ? 503 : status);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("errorCode").And.NotContain("private upstream body");
    }

    [Theory]
    [InlineData("network")]
    [InlineData("timeout")]
    [InlineData("malformed")]
    [InlineData("bad-owner")]
    public async Task UnavailableResponsesFailClosedAsync(string failure)
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        factory.Handler.Failure = failure;
        if (failure == "bad-owner") factory.Handler.Plan = new JsonObject { ["id"] = PlanId, ["studentId"] = "invalid" };
        var response = failure == "bad-owner" ? await client.PutAsync($"/api/vocabulary/plans/{PlanId}?studentId={StudentId}", Json("{\"version\":1,\"dailyNewWords\":30}")) : await client.GetAsync($"/api/vocabulary/catalog/books?studentId={StudentId}");
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("private");
        factory.Handler.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task CatalogPathsAreEncodedAndQueriesNotForwardedAsync()
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        (await client.GetAsync($"/api/vocabulary/catalog/books/book%3Fprivate%3Dvalue/units?studentId={StudentId}&extra=secret")).StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Handler.Requests.Single().Path.Should().Be("/api/vocabulary/catalog/books/book%3Fprivate%3Dvalue/units");
    }
}
