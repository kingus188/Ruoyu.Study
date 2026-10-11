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

public sealed class VocabularyStatsBoundaryTests
{
    private const string Student = "11111111-1111-1111-1111-111111111111";
    private const string Other = "22222222-2222-2222-2222-222222222222";
    private const string Plan = "33333333-3333-3333-3333-333333333333";
    private const string Missing = "44444444-4444-4444-4444-444444444444";
    private static HttpClient Client(VocabularyFactory factory, bool login = true)
    {
        factory.AllowedStudents = [new StudentInfo { Id = Student, Name = "Fixture" }];
        var client = factory.CreateClient();
        if (login) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", "fixture-account")])));
        return client;
    }
    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");
    private static JsonNode Parse(string body) => JsonNode.Parse(body)!;
    private static JsonNode Overview() => Parse($$"""
        {"studentId":"{{Student}}","requestNow":"2026-10-11T06:00:00Z","localDate":"2026-10-11","tzOffsetMinutes":0,
        "vocabularySize":3,"stages":{"new":7,"learning":2,"familiar":1,"mastered":3,"correctOptionId":"private"},"dueReviews":8,"plan":null,"secret":"private"}
        """);
    private static JsonNode ErrorProne() => Parse($$"""
        {"studentId":"{{Student}}","requestNow":"2026-10-11T06:00:00Z","windowStart":"2026-09-11T06:00:00Z","windowEnd":"2026-10-11T06:00:00Z",
        "page":1,"size":20,"total":1,"thresholds":{"windowDays":30,"minimumAttempts":3,"errorRateThreshold":0.4,"minimumForgetCount":2},
        "stateCoverageStart":null,"answerCoverageStart":null,"knownStateLogCount":2,"unknownStateLogCount":1,"historyInsufficient":true,
        "items":[{"wordKey":"word","meaningKey":"meaning","word":"word","meaning":"释义","snapshotIncomplete":true,"attemptCount":0,"errorCount":0,"errorRate":null,
        "englishToChinese":{"attempts":0,"errors":0,"correctRate":null,"options":["private"]},"chineseToEnglish":{"attempts":0,"errors":0,"correctRate":null},
        "lastAnsweredAt":null,"recordedForgetCount":2,"forgetCount":null,"stateCoverageStart":null,"answerCoverageStart":null,"knownStateLogCount":2,"unknownStateLogCount":1,
        "historyInsufficient":true,"reasons":["recorded-forgetting"],"correctOptionId":"private","selectedOptionId":"private"}],"secret":"private"}
        """);
    private static JsonNode Stats(string owner = Student) => Parse($$"""
        [{"planId":"{{Plan}}","missing":false,"studentId":"{{owner}}","status":"Ended","totalWords":10,"learnedWords":12,"learningProgress":1.2,
        "previouslyLearnedWords":4,"checkInDays":2,"elapsedDays":3,"checkInRate":0.666666,"secret":"private"},
        {"planId":"{{Missing}}","missing":true,"studentId":"{{Other}}","secret":"private"}]
        """);
    private static void Configure(VocabularyFactory factory)
    {
        factory.Handler.RoutedData["/overview"] = Overview();
        factory.Handler.RoutedData["/error-prone"] = ErrorProne();
        factory.Handler.RoutedData["/batch-get"] = Parse($$"""{"plans":[{"id":"{{Plan}}","studentId":"{{Student}}"}]}""");
        factory.Handler.RoutedData["/stats"] = Stats();
    }
    private static Task<HttpResponseMessage> Post(HttpClient client, string? body = null, string query = "") =>
        client.PostAsync($"/api/vocabulary/plans/stats?studentId={Student}{query}", Json(body ?? $$"""{"planIds":["{{Plan}}","{{Missing}}"]}"""));

    [Fact]
    public async Task AuthenticationMappingAndForeignPlanDenyBeforeStatisticsAsync()
    {
        using var factory = new VocabularyFactory(); Configure(factory);
        using var anonymous = Client(factory, false);
        foreach (var path in new[] { $"students/{Student}/overview", $"students/{Student}/error-prone" })
            (await anonymous.GetAsync("/api/vocabulary/" + path)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Post(anonymous)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var client = Client(factory);
        foreach (var path in new[] { $"students/{Other}/overview", $"students/{Other}/error-prone" })
            (await client.GetAsync("/api/vocabulary/" + path)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        factory.StudentFetcherException = new HttpRequestException("private");
        (await Post(client)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        factory.Handler.Requests.Should().BeEmpty();
        factory.StudentFetcherException = null;
        factory.AllowedStudents = [new StudentInfo { Id = Student, Name = "Fixture" }];
        factory.Handler.RoutedData["/batch-get"] = Parse($$"""{"plans":[{"id":"{{Plan}}","studentId":"{{Other}}"}]}""");
        var response = await Post(client);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().NotContain(Other);
        factory.Handler.Requests.Should().ContainSingle().Which.Path.Should().EndWith("/batch-get");
    }
    [Theory]
    [InlineData("overview?tzOffsetMinutes=841")]
    [InlineData("overview?tzOffsetMinutes=-721")]
    [InlineData("overview?tzOffsetMinutes=")]
    [InlineData("overview?tzOffsetMinutes=0&TimezoneIgnored=1&TzOffsetMinutes=0")]
    [InlineData("error-prone?page=0")]
    [InlineData("error-prone?size=101")]
    [InlineData("error-prone?page=2147483647&size=100")]
    [InlineData("error-prone?page=1&Page=1")]
    [InlineData("error-prone?size=abc")]
    public async Task InvalidQueryNeverCallsUpstreamAsync(string suffix)
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        (await client.GetAsync($"/api/vocabulary/students/{Student}/{suffix}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().BeEmpty();
    }
    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{\"planIds\":[]}")]
    [InlineData("{\"planIds\":[null]}")]
    [InlineData("{\"planIds\":[\"not-guid\"]}")]
    [InlineData("{\"planIds\":[\"00000000-0000-0000-0000-000000000000\"]}")]
    [InlineData("{\"planIds\":[\"33333333-3333-3333-3333-333333333333\"],\"PlanIds\":[]}")]
    [InlineData("{\"planIds\":[\"33333333-3333-3333-3333-333333333333\"],\"planIds\":[]}")]
    [InlineData("{\"planIds\":[\"33333333-3333-3333-3333-333333333333\"],\"tzOffsetMinutes\":841}")]
    [InlineData("{\"planIds\":[\"33333333-3333-3333-3333-333333333333\"],\"tzOffsetMinutes\":null}")]
    public async Task InvalidBodyNeverCallsUpstreamAsync(string body)
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        (await Post(client, body)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().BeEmpty();
    }
    [Fact]
    public async Task LimitsCanonicalQueriesIdsAndWhiteListsAreAppliedAsync()
    {
        using var factory = new VocabularyFactory(); Configure(factory); using var client = Client(factory);
        (await Post(client, new JsonObject { ["planIds"] = new JsonArray(Enumerable.Repeat(Plan, 101).Select(id => JsonValue.Create(id)).ToArray()) }.ToJsonString())).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Post(client, query: $"&StudentId={Student}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().BeEmpty();
        var ids = new JsonArray(Enumerable.Repeat(Plan, 100).Select(id => JsonValue.Create(id)).ToArray());
        factory.Handler.RoutedData["/stats"] = new JsonArray(Stats()[0]!.DeepClone());
        var response = await Post(client, new JsonObject { ["PlanIds"] = ids, ["tzOffsetMinutes"] = -720, ["TzOffsetMinutes"] = -720, ["actor"] = "teacher", ["secret"] = "private" }.ToJsonString(), "&secret=private");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Handler.Requests.Should().HaveCount(2).And.OnlyContain(r => !r.HasCredentials && !r.Path.Contains("private"));
        factory.Handler.Requests[1].Body!.Count.Should().Be(2);
        factory.Handler.Requests[1].Body!["planIds"]!.AsArray().Count.Should().Be(1);
        var text = await response.Content.ReadAsStringAsync(); text.Should().NotContain("private").And.Contain("1.2");
        factory.Handler.RoutedData["/stats"] = Stats();
        response = await Post(client); response.StatusCode.Should().Be(HttpStatusCode.OK);
        var missing = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]![1]!.AsObject();
        missing.Count.Should().Be(2); missing["missing"]!.GetValue<bool>().Should().BeTrue();
        foreach (var suffix in new[] { "overview", "error-prone" })
        {
            response = await client.GetAsync($"/api/vocabulary/students/{Student}/{suffix}?secret=private");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            text = await response.Content.ReadAsStringAsync();
            text.Should().NotContain("private").And.NotContain("correctOptionId").And.NotContain("options").And.NotContain("selectedOptionId");
            if (suffix == "error-prone") text.Should().Contain("\"forgetCount\":null").And.Contain("\"historyInsufficient\":true");
        }
    }
    [Theory]
    [InlineData("foreign")]
    [InlineData("unknown")]
    [InlineData("duplicate")]
    [InlineData("bad-owner")]
    [InlineData("shape")]
    [InlineData("newly-existing")]
    public async Task UntrustedLookupAndStatsOwnershipFailClosedAsync(string failure)
    {
        using var factory = new VocabularyFactory(); Configure(factory); using var client = Client(factory);
        var lookup = factory.Handler.RoutedData["/batch-get"]!["plans"]!.AsArray();
        if (failure == "unknown") lookup[0]!["id"] = Missing;
        if (failure == "duplicate") lookup.Add(lookup[0]!.DeepClone());
        if (failure == "bad-owner") lookup[0]!["studentId"] = "invalid";
        if (failure == "foreign") factory.Handler.RoutedData["/stats"] = Stats(Other);
        if (failure == "shape") factory.Handler.RoutedData["/stats"] = new JsonObject();
        if (failure == "newly-existing") lookup.Clear();
        var response = failure is "foreign" or "shape" or "newly-existing" ? await Post(client) : await Post(client, $$"""{"planIds":["{{Plan}}"]}""");
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().NotContain(Other).And.NotContain("private");
    }
    [Fact]
    public async Task DeletionRaceMissingIsAllowedAsync()
    {
        using var factory = new VocabularyFactory(); Configure(factory); using var client = Client(factory);
        factory.Handler.RoutedData["/stats"] = Parse($$"""[{"planId":"{{Plan}}","missing":true}]""");
        (await Post(client, $$"""{"planIds":["{{Plan}}"]}""")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
    [Theory]
    [InlineData("network", 200)] [InlineData("timeout", 200)] [InlineData("malformed", 200)]
    [InlineData("", 500)] [InlineData("", 404)]
    public async Task ErrorsAreFixedAndStatistics500IsRetryableAsync(string failure, int status)
    {
        using var factory = new VocabularyFactory(); Configure(factory); using var client = Client(factory);
        factory.Handler.Failure = failure; factory.Handler.Status = status; factory.Handler.Code = "VOCAB_STATISTICS_UNAVAILABLE";
        var response = await client.GetAsync($"/api/vocabulary/students/{Student}/error-prone");
        ((int)response.StatusCode).Should().Be(status == 404 ? 404 : 503);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("private");
    }
    [Theory]
    [InlineData("/overview", "studentId")]
    [InlineData("/overview", "stages")]
    [InlineData("/overview", "plan")]
    [InlineData("/error-prone", "items")]
    [InlineData("/error-prone", "thresholds")]
    public async Task InvalidSuccessfulDtoNeverLeaksAsync(string suffix, string field)
    {
        using var factory = new VocabularyFactory(); Configure(factory); using var client = Client(factory);
        var data = factory.Handler.RoutedData[suffix]!.AsObject();
        data[field] = field == "studentId" ? JsonValue.Create(Other) : new JsonObject { ["secret"] = "private" };
        var response = await client.GetAsync($"/api/vocabulary/students/{Student}{suffix}");
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().NotContain(Other).And.NotContain("private");
    }
    [Fact]
    public async Task CancellationReachesOutboundRequestAsync()
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        factory.Handler.Failure = "cancel";
        using var cancellation = new CancellationTokenSource();
        var request = client.GetAsync($"/api/vocabulary/students/{Student}/overview", cancellation.Token);
        await factory.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await factory.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
