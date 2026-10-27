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
    public async Task OverviewPlanProjectsOrderedBooksAndRejectsDuplicateBooksAsync()
    {
        using var factory = new VocabularyFactory(); Configure(factory);
        var overview = Overview();
        overview["plan"] = Parse($$"""
            {"id":"{{Plan}}","studentId":"{{Student}}","bookId":"book-a","unitIds":["u1"],"dailyNewWords":20,"controller":"Student",
            "controllerTeacherId":null,"status":"Active","startDate":"2026-10-01","totalWords":30,"version":2,
            "createdAt":"2026-10-01T00:00:00Z","updatedAt":"2026-10-02T00:00:00Z",
            "segments":[{"bookId":"book-a","unitIds":["u1"],"secret":"private"},{"bookId":"book-b","unitIds":null}]}
            """);
        factory.Handler.RoutedData["/overview"] = overview;
        using var client = Client(factory);
        var response = await client.GetAsync($"/api/vocabulary/students/{Student}/overview");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("private");
        Parse(text)["data"]!["plan"]!["segments"]!.ToJsonString().Should().Be("""[{"bookId":"book-a","unitIds":["u1"]},{"bookId":"book-b","unitIds":null}]""");

        overview["plan"]!["bookId"] = "";
        overview["plan"]!["unitIds"] = null;
        overview["plan"]!["segments"] = new JsonArray();
        overview["plan"]!["totalWords"] = 0;
        factory.Handler.RoutedData["/overview"] = overview;
        using var reviewOnly = await client.GetAsync($"/api/vocabulary/students/{Student}/overview");
        reviewOnly.StatusCode.Should().Be(HttpStatusCode.OK);
        Parse(await reviewOnly.Content.ReadAsStringAsync())["data"]!["plan"]!["segments"]!.ToJsonString().Should().Be("[]");
        overview["plan"]!["bookId"] = "book-a";

        overview["plan"]!["segments"] = Parse("""[{"bookId":"book-a","unitIds":null},{"bookId":"book-a","unitIds":null}]""");
        factory.Handler.RoutedData["/overview"] = overview;
        (await client.GetAsync($"/api/vocabulary/students/{Student}/overview")).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    private static JsonNode CheckIns() => Parse($$"""
        {"studentId":"{{Student}}","today":"2026-10-20","firstPlanDate":"2026-10-18","totalCheckInDays":1,"currentStreak":1,"secret":"private",
        "days":[{"date":"2026-10-19","state":"checkedIn","planId":"private"},{"date":"2026-10-20","state":"pending"}]}
        """);

    [Fact]
    public async Task CheckInsForwardCanonicalQueryAndWhitelistTheCalendarAsync()
    {
        using var factory = new VocabularyFactory(); factory.Handler.RoutedData["/check-ins"] = CheckIns();
        using var client = Client(factory);
        var response = await client.GetAsync($"/api/vocabulary/students/{Student}/check-ins?TO=2026-10-20&from=2026-10-19&tzOffsetMinutes=%2B480&actor=x");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("private");
        var data = Parse(text)["data"]!;
        data["currentStreak"]!.GetValue<int>().Should().Be(1);
        data["days"]!.AsArray().Select(day => day!["state"]!.GetValue<string>()).Should().Equal("checkedIn", "pending");
        var request = factory.Handler.Requests.Should().ContainSingle().Subject;
        request.Path.Should().Be($"/api/vocabulary/students/{Student}/check-ins?from=2026-10-19&to=2026-10-20&tzOffsetMinutes=480");
        request.HasCredentials.Should().BeFalse();
    }

    [Theory]
    [InlineData("from=2026-10-19")]
    [InlineData("from=2026-10-20&to=2026-10-19")]
    [InlineData("from=2026-10-01&to=2026-12-02")]
    [InlineData("from=2026-10-19&to=2026-10-20&to=2026-10-21")]
    [InlineData("from=2026-10-19&to=2026-10-20&tzOffsetMinutes=900")]
    [InlineData("from=19-10-2026&to=2026-10-20")]
    public async Task InvalidCheckInQueriesNeverCallUpstreamAsync(string query)
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        (await client.GetAsync($"/api/vocabulary/students/{Student}/check-ins?{query}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetAsync($"/api/vocabulary/students/{Other}/check-ins?from=2026-10-19&to=2026-10-20")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        factory.Handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("state")]
    [InlineData("missing-day")]
    [InlineData("wrong-date")]
    [InlineData("streak")]
    public async Task UnsafeCheckInCalendarFailsClosedAsync(string mutation)
    {
        using var factory = new VocabularyFactory(); var value = CheckIns();
        switch (mutation)
        {
            case "owner": value["studentId"] = Other; break;
            case "state": value["days"]![0]!["state"] = "skipped"; break;
            case "missing-day": value["days"]!.AsArray().RemoveAt(1); break;
            case "wrong-date": value["days"]![1]!["date"] = "2026-10-21"; break;
            case "streak": value["currentStreak"] = 2; break;
        }
        factory.Handler.RoutedData["/check-ins"] = value;
        using var client = Client(factory);
        var response = await client.GetAsync($"/api/vocabulary/students/{Student}/check-ins?from=2026-10-19&to=2026-10-20");
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("private");
    }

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
    [InlineData("{\"attempts\":0,\"errors\":0,\"correctRate\":null}")]
    [InlineData("{\"attempts\":1,\"errors\":0,\"correctRate\":1}")]
    [InlineData("{\"attempts\":4,\"errors\":1,\"correctRate\":0.75}")]
    [InlineData("{\"attempts\":2,\"errors\":2,\"correctRate\":0}")]
    [InlineData("{\"attempts\":9007199254740993,\"errors\":4294967296,\"correctRate\":0.1234567890123456}")]
    [InlineData("{\"attempts\":9223372036854775807,\"errors\":9223372036854775807,\"correctRate\":0}")]
    public async Task FillLettersCountsAndRatesArePreservedWithOnlyWhitelistedFieldsAsync(string direction)
    {
        using var factory = new VocabularyFactory(); Configure(factory); using var client = Client(factory);
        var data = factory.Handler.RoutedData["/error-prone"]!;
        var row = data["items"]![0]!;
        var expected = Parse(direction);
        row["fillLetters"] = expected.DeepClone();
        foreach (var field in new[] { "answerWord", "correctWord", "letters", "pattern", "options", "questionId", "wordId", "meaningId", "correctOptionId", "selectedOptionId" })
        {
            row[field] = "private-answer-canary";
            row["fillLetters"]![field] = "private-answer-canary";
        }
        var response = await client.GetAsync($"/api/vocabulary/students/{Student}/error-prone?secret=private-answer-canary");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        var projected = Parse(text)["data"]!["items"]![0]!["fillLetters"]!;
        JsonNode.DeepEquals(projected, expected).Should().BeTrue();
        projected.AsObject().Select(pair => pair.Key).Should().BeEquivalentTo("attempts", "errors", "correctRate");
        foreach (var field in new[] { "answerWord", "correctWord", "letters", "pattern", "options", "questionId", "wordId", "meaningId", "correctOptionId", "selectedOptionId" })
            text.Should().NotContain('"' + field + '"');
        text.Should().NotContain("private");
        factory.Handler.Requests.Should().ContainSingle().Which.Should().Match<VocabularyHandler.Captured>(request =>
            !request.HasCredentials && request.Body == null
            && request.Path == $"/api/vocabulary/students/{Student}/error-prone?page=1&size=20");
    }
    [Fact]
    public async Task MissingFillLettersDefaultsOnEveryItemAndPreservesExistingFieldsAsync()
    {
        using var factory = new VocabularyFactory(); Configure(factory); using var client = Client(factory);
        var data = factory.Handler.RoutedData["/error-prone"]!;
        var items = data["items"]!.AsArray();
        items.Add(items[0]!.DeepClone());
        items[1]!["wordKey"] = "second-word";
        data["total"] = 2;
        var legacyResponse = await client.GetAsync($"/api/vocabulary/students/{Student}/error-prone");
        legacyResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var legacy = Parse(await legacyResponse.Content.ReadAsStringAsync())["data"]!;
        foreach (var item in legacy["items"]!.AsArray())
        {
            JsonNode.DeepEquals(item!["fillLetters"], Parse("{\"attempts\":0,\"errors\":0,\"correctRate\":null}")).Should().BeTrue();
            JsonNode.DeepEquals(item["englishToChinese"], Parse("{\"attempts\":0,\"errors\":0,\"correctRate\":null}")).Should().BeTrue();
            JsonNode.DeepEquals(item["chineseToEnglish"], Parse("{\"attempts\":0,\"errors\":0,\"correctRate\":null}")).Should().BeTrue();
        }
        foreach (var item in items) item!["fillLetters"] = Parse("{\"attempts\":3,\"errors\":1,\"correctRate\":0.6666666666666666}");
        var currentResponse = await client.GetAsync($"/api/vocabulary/students/{Student}/error-prone");
        currentResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var current = Parse(await currentResponse.Content.ReadAsStringAsync())["data"]!;
        foreach (var document in new[] { legacy, current })
            foreach (var item in document["items"]!.AsArray()) item!.AsObject().Remove("fillLetters");
        JsonNode.DeepEquals(current, legacy).Should().BeTrue();
    }
    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("true")]
    [InlineData("\"private\"")]
    [InlineData("{}")]
    [InlineData("{\"attempts\":1,\"errors\":0}")]
    [InlineData("{\"attempts\":1,\"correctRate\":1}")]
    [InlineData("{\"errors\":0,\"correctRate\":1}")]
    [InlineData("{\"attempts\":null,\"errors\":0,\"correctRate\":null}")]
    [InlineData("{\"attempts\":1,\"errors\":null,\"correctRate\":1}")]
    [InlineData("{\"attempts\":\"1\",\"errors\":0,\"correctRate\":1}")]
    [InlineData("{\"attempts\":1,\"errors\":\"0\",\"correctRate\":1}")]
    [InlineData("{\"attempts\":1,\"errors\":0,\"correctRate\":\"1\"}")]
    [InlineData("{\"attempts\":true,\"errors\":0,\"correctRate\":1}")]
    [InlineData("{\"attempts\":1,\"errors\":[],\"correctRate\":1}")]
    [InlineData("{\"attempts\":1,\"errors\":0,\"correctRate\":{}}")]
    [InlineData("{\"attempts\":1.5,\"errors\":0,\"correctRate\":1}")]
    [InlineData("{\"attempts\":1,\"errors\":0.5,\"correctRate\":1}")]
    [InlineData("{\"attempts\":9223372036854775808,\"errors\":0,\"correctRate\":1}")]
    [InlineData("{\"attempts\":9223372036854775807,\"errors\":9223372036854775808,\"correctRate\":1}")]
    [InlineData("{\"attempts\":-1,\"errors\":0,\"correctRate\":1}")]
    [InlineData("{\"attempts\":1,\"errors\":-1,\"correctRate\":1}")]
    [InlineData("{\"attempts\":1,\"errors\":2,\"correctRate\":0}")]
    [InlineData("{\"attempts\":1,\"errors\":0,\"correctRate\":-0.01}")]
    [InlineData("{\"attempts\":1,\"errors\":0,\"correctRate\":1.01}")]
    [InlineData("{\"attempts\":1,\"errors\":0,\"correctRate\":1e999}")]
    [InlineData("{\"attempts\":1,\"errors\":0,\"correctRate\":-1e999}")]
    [InlineData("{\"attempts\":1,\"errors\":0,\"correctRate\":\"NaN\"}")]
    [InlineData("{\"attempts\":0,\"errors\":0,\"correctRate\":0}")]
    [InlineData("{\"attempts\":0,\"errors\":0,\"correctRate\":1}")]
    [InlineData("{\"attempts\":1,\"errors\":0,\"correctRate\":null}")]
    public async Task InvalidFillLettersRejectsTheWholePageWithoutPartialOutputAsync(string direction)
    {
        using var factory = new VocabularyFactory(); Configure(factory); using var client = Client(factory);
        var data = factory.Handler.RoutedData["/error-prone"]!;
        var items = data["items"]!.AsArray();
        items[0]!["fillLetters"] = Parse("{\"attempts\":1,\"errors\":0,\"correctRate\":1}");
        items[0]!["word"] = "first-valid-private-canary";
        items.Add(items[0]!.DeepClone());
        items[1]!["fillLetters"] = JsonNode.Parse(direction);
        data["total"] = 2;
        var response = await client.GetAsync($"/api/vocabulary/students/{Student}/error-prone");
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var text = await response.Content.ReadAsStringAsync();
        var error = Parse(text).AsObject();
        error["success"]!.GetValue<bool>().Should().BeFalse();
        error["errorCode"]!.GetValue<string>().Should().Be("VOCAB_UNAVAILABLE");
        error.ContainsKey("data").Should().BeFalse();
        text.Should().NotContain("private").And.NotContain("fillLetters").And.NotContain("items");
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
    [Fact]
    public async Task ErrorProneCancellationReachesOutboundRequestAsync()
    {
        using var factory = new VocabularyFactory(); using var client = Client(factory);
        factory.Handler.Failure = "cancel";
        using var cancellation = new CancellationTokenSource();
        var request = client.GetAsync($"/api/vocabulary/students/{Student}/error-prone", cancellation.Token);
        await factory.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await factory.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
