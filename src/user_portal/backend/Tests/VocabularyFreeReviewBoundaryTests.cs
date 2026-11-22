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

public sealed class VocabularyFreeReviewBoundaryTests
{
    private const string Student = "11111111-1111-1111-1111-111111111111";
    private const string Other = "22222222-2222-2222-2222-222222222222";
    private const string Query = "localDate=2026-10-11&tzOffsetMinutes=480";
    private static HttpClient Client(VocabularyFactory factory, bool authenticated = true)
    {
        factory.AllowedStudents = new() { new StudentInfo { Id = Student, Name = "Fixture student" } };
        var client = factory.CreateClient();
        if (authenticated) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: new[] { new Claim("sub", "fixture-account") })));
        return client;
    }
    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");
    private static JsonObject Snapshot() => new() { ["studentId"] = Student, ["localDate"] = "2026-10-11", ["allDue"] = 3, ["secret"] = "private" };
    private static JsonObject Next() => new() { ["status"] = "question", ["correctOptionId"] = Other, ["question"] = new JsonObject
    {
        ["id"] = Other, ["kind"] = "Review", ["direction"] = "EnglishToChinese", ["prompt"] = "hello", ["expiresAt"] = "2030-01-01T12:00:00Z",
        ["correctOptionId"] = Other, ["bookId"] = "private", ["options"] = new JsonArray(Enumerable.Range(1,4).Select(i => (JsonNode)new JsonObject
        { ["optionId"] = $"00000000-0000-0000-0000-{i:000000000000}", ["text"] = $"Option {i}", ["isCorrect"] = true }).ToArray())
    } };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothRoutesRequireAuthenticationAndMappingAsync(bool authenticated)
    {
        using var f = new VocabularyFactory(); using var c = Client(f, authenticated);
        var student = authenticated ? Other : Student;
        var expected = authenticated ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
        (await c.GetAsync($"/api/vocabulary/students/{student}/reviews?{Query}")).StatusCode.Should().Be(expected);
        (await c.PostAsync($"/api/vocabulary/students/{student}/reviews/next?{Query}", Json("{}"))).StatusCode.Should().Be(expected);
        f.Handler.Requests.Should().BeEmpty();
    }
    [Theory]
    [InlineData("localDate=2026-02-30&tzOffsetMinutes=480")]
    [InlineData("localDate=2026-1-1&tzOffsetMinutes=480")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=841")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=-721")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=0&tzOffsetMinutes=0")]
    [InlineData("localDate=2026-10-11&LocalDate=2026-10-12&tzOffsetMinutes=0")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=0&studentId=x&StudentId=y")]
    [InlineData("localDate=2026-10-11")]
    public async Task InvalidQueryNeverCallsDownstreamAsync(string query)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        (await c.GetAsync($"/api/vocabulary/students/{Student}/reviews?{query}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.PostAsync($"/api/vocabulary/students/{Student}/reviews/next?{query}", Json("{}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        f.Handler.Requests.Should().BeEmpty();
    }
    [Theory]
    [InlineData("invalid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task InvalidStudentNeverCallsDownstreamAsync(string student)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        (await c.GetAsync($"/api/vocabulary/students/{student}/reviews?{Query}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.PostAsync($"/api/vocabulary/students/{student}/reviews/next?{Query}", Json("{}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        f.Handler.Requests.Should().BeEmpty();
    }
    [Fact]
    public async Task OnlyCanonicalEmptyBodyAndPublicFieldsCrossBoundaryAsync()
    {
        using var f = new VocabularyFactory(); using var c = Client(f); f.Handler.Data = Snapshot();
        var get = await c.GetAsync($"/api/vocabulary/students/{Student}/reviews?{Query}&secret=private");
        get.StatusCode.Should().Be(HttpStatusCode.OK);
        var data = JsonNode.Parse(await get.Content.ReadAsStringAsync())!["data"]!.AsObject();
        data.Count.Should().Be(3); data["allDue"]!.GetValue<int>().Should().Be(3);
        f.Handler.Data = Next();
        var next = await c.PostAsync($"/api/vocabulary/students/{Student}/reviews/next?{Query}&unknown=x", Json("{\"actor\":{\"type\":\"teacher\"},\"studentId\":\"fake\",\"teacherId\":\"private\",\"mode\":\"extra\"}"));
        next.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await next.Content.ReadAsStringAsync(); text.Should().NotContain("correctOptionId").And.NotContain("isCorrect").And.NotContain("bookId").And.NotContain("private");
        f.Handler.Requests.Last().Body!.ToJsonString().Should().Be("{}");
        f.Handler.Requests.Last().Path.Should().Be($"/api/vocabulary/students/{Student}/reviews/next?{Query}");
        f.Handler.Requests.Should().OnlyContain(request => !request.HasCredentials);
    }
    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("not json")]
    public async Task NonObjectBodyIsRejectedAsync(string body)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        (await c.PostAsync($"/api/vocabulary/students/{Student}/reviews/next?{Query}", Json(body))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        f.Handler.Requests.Should().BeEmpty();
    }
    [Theory]
    [InlineData("2000-01-01", "2026-11-22")]
    [InlineData("2026-11-21", "2026-11-22")]
    [InlineData("2026-11-23", "2026-11-22")]
    public async Task ReviewSnapshotUsesProviderDayInsteadOfCompatibilityHintAsync(string hint, string providerDay)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var snapshot = Snapshot(); snapshot["localDate"] = providerDay; f.Handler.Data = snapshot;
        var response = await c.GetAsync($"/api/vocabulary/students/{Student}/reviews?localDate={hint}&tzOffsetMinutes=480");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var data = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!;
        data["localDate"]!.GetValue<string>().Should().Be(providerDay);
        data["studentId"]!.GetValue<string>().Should().Be(Student);
        data["allDue"]!.GetValue<int>().Should().Be(3);
    }
    [Theory]
    [InlineData("owner")]
    [InlineData("date")]
    [InlineData("count")]
    [InlineData("shape")]
    public async Task InvalidSnapshotFailsClosedAsync(string mutation)
    {
        using var f = new VocabularyFactory(); using var c = Client(f); var data = Snapshot();
        if (mutation == "owner") data["studentId"] = Other;
        if (mutation == "date") data["localDate"] = "2026-02-30";
        if (mutation == "count") data["allDue"] = -1;
        f.Handler.Data = mutation == "shape" ? new JsonArray() : data;
        (await c.GetAsync($"/api/vocabulary/students/{Student}/reviews?{Query}")).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }
    [Theory]
    [InlineData("options")]
    [InlineData("duplicates")]
    [InlineData("kind")]
    [InlineData("reason")]
    public async Task InvalidQuestionFailsClosedAsync(string mutation)
    {
        using var f = new VocabularyFactory(); using var c = Client(f); var data = Next(); var question = data["question"]!;
        if (mutation == "options") question["options"]!.AsArray().RemoveAt(0);
        if (mutation == "duplicates") question["options"]![1]!["optionId"] = question["options"]![0]!["optionId"]!.DeepClone();
        if (mutation == "kind") question["kind"] = "New";
        f.Handler.Data = mutation == "reason" ? new JsonObject { ["status"] = "done", ["reason"] = new JsonObject { ["secret"] = "private" } } : data;
        (await c.PostAsync($"/api/vocabulary/students/{Student}/reviews/next?{Query}", Json("{}"))).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }
    [Theory]
    [InlineData("no-due-reviews")]
    [InlineData("no-reviewable-due-cards")]
    public async Task DoneReasonsAreProjectedAsync(string reason)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        f.Handler.Data = new JsonObject { ["status"] = "done", ["reason"] = reason, ["secret"] = "private" };
        var r = await c.PostAsync($"/api/vocabulary/students/{Student}/reviews/next?{Query}", Json("{}"));
        r.StatusCode.Should().Be(HttpStatusCode.OK); (await r.Content.ReadAsStringAsync()).Should().Contain(reason).And.NotContain("private");
    }
    [Theory]
    [InlineData(400,"VOCAB_REVIEW_QUERY_INVALID")]
    [InlineData(403,"VOCAB_PLAN_FORBIDDEN")]
    [InlineData(404,"VOCAB_STUDENT_NOT_FOUND")]
    [InlineData(409,"VOCAB_PLAN_ACTIVE_EXISTS")]
    [InlineData(410,"VOCAB_QUESTION_EXPIRED")]
    [InlineData(503,"VOCAB_CATALOG_UNAVAILABLE")]
    public async Task ErrorsRetainCodeAndStatusWithoutDetailsAsync(int status, string code)
    {
        using var f = new VocabularyFactory(); using var c = Client(f); f.Handler.Status = status; f.Handler.Code = code;
        var r = await c.PostAsync($"/api/vocabulary/students/{Student}/reviews/next?{Query}", Json("{}"));
        ((int)r.StatusCode).Should().Be(status); (await r.Content.ReadAsStringAsync()).Should().Contain(code).And.NotContain("private");
    }
    [Theory]
    [InlineData("network")]
    [InlineData("timeout")]
    [InlineData("malformed")]
    public async Task UpstreamFailuresAreFixed503Async(string failure)
    {
        using var f = new VocabularyFactory(); using var c = Client(f); f.Handler.Failure = failure;
        (await c.GetAsync($"/api/vocabulary/students/{Student}/reviews?{Query}")).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }
    [Fact]
    public async Task CancellationReachesDownstreamAsync()
    {
        using var f = new VocabularyFactory(); using var c = Client(f); f.Handler.Failure = "cancel";
        using var cancellation = new CancellationTokenSource();
        var request = c.GetAsync($"/api/vocabulary/students/{Student}/reviews?{Query}", cancellation.Token);
        await f.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
