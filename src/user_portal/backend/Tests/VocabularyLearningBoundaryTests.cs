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

public sealed class VocabularyLearningBoundaryTests
{
    private const string Student = "11111111-1111-1111-1111-111111111111";
    private const string Other = "22222222-2222-2222-2222-222222222222";
    private const string Question = "33333333-3333-3333-3333-333333333333";
    private const string Option = "44444444-4444-4444-4444-444444444444";
    private const string DateQuery = "localDate=2026-10-11&tzOffsetMinutes=480";
    private static HttpClient Client(VocabularyFactory factory, bool authenticated = true)
    {
        factory.AllowedStudents = new() { new StudentInfo { Id = Student, Name = "Fixture student" } };
        var client = factory.CreateClient();
        if (authenticated) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: new[] { new Claim("sub", "fixture-account") })));
        return client;
    }
    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");
    private static string Answer => $"{{\"optionId\":\"{Option}\",\"elapsedMs\":50,\"localDate\":\"2026-10-11\",\"tzOffsetMinutes\":480}}";

    [Fact]
    public async Task AuthenticationAndMappingApplyToAllThreeRoutesAsync()
    {
        using var f = new VocabularyFactory(); using var anonymous = Client(f, false); using var client = Client(f);
        foreach (var authenticated in new[] { false, true })
        {
            var c = authenticated ? client : anonymous; var student = authenticated ? Other : Student;
            var expected = authenticated ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
            (await c.GetAsync($"/api/vocabulary/students/{student}/today?{DateQuery}")).StatusCode.Should().Be(expected);
            (await c.PostAsync($"/api/vocabulary/students/{student}/questions/next?{DateQuery}", Json("{\"mode\":\"new\"}"))).StatusCode.Should().Be(expected);
            (await c.PostAsync($"/api/vocabulary/questions/{Question}/answer?studentId={student}", Json(Answer))).StatusCode.Should().Be(expected);
        }
        f.Handler.Requests.Should().BeEmpty();
    }
    [Theory]
    [InlineData("localDate=2026-02-30&tzOffsetMinutes=480")]
    [InlineData("localDate=2026-1-1&tzOffsetMinutes=480")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=841")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=-721")]
    [InlineData("localDate=2026-10-11&tzOffsetMinutes=0&tzOffsetMinutes=1")]
    [InlineData("localDate=2026-10-11&LocalDate=2026-10-12&tzOffsetMinutes=0")]
    [InlineData("localDate=2026-10-11")]
    public async Task InvalidDateAndRepeatedQueryNeverCallDownstreamAsync(string query)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        (await c.GetAsync($"/api/vocabulary/students/{Student}/today?{query}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.PostAsync($"/api/vocabulary/students/{Student}/questions/next?{query}", Json("{\"mode\":\"new\"}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        f.Handler.Requests.Should().BeEmpty();
    }
    [Theory]
    [InlineData("{\"mode\":\"new\",\"Mode\":\"review\"}")]
    [InlineData("{\"mode\":\"new\",\"mode\":\"extra\"}")]
    [InlineData("{\"mode\":12}")]
    [InlineData("{\"mode\":\"invalid\"}")]
    public async Task NextRejectsConflictingOrInvalidFieldsAsync(string body)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        (await c.PostAsync($"/api/vocabulary/students/{Student}/questions/next?{DateQuery}", Json(body))).StatusCode.Should().Be(HttpStatusCode.BadRequest); f.Handler.Requests.Should().BeEmpty();
    }
    [Fact]
    public async Task NextCanonicalizesAndProjectsOnlyAnswerFreeQuestionAsync()
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        f.Handler.Data = new JsonObject { ["status"] = "question", ["correctOptionId"] = Option, ["question"] = new JsonObject
        { ["id"] = Question, ["kind"] = "New", ["direction"] = "EnglishToChinese", ["prompt"] = "hello", ["expiresAt"] = "2026-10-11T12:00:00Z", ["correctOptionId"] = Option,
          ["options"] = new JsonArray(Enumerable.Range(0,4).Select(i => (JsonNode)new JsonObject { ["optionId"] = Option, ["text"] = $"Option {i}", ["isCorrect"] = true }).ToArray()) } };
        var response = await c.PostAsync($"/api/vocabulary/students/{Student}/questions/next?{DateQuery}&secret=ignored", Json("{\"Mode\":\" NEW \",\"mode\":\" NEW \",\"actor\":{\"type\":\"teacher\"},\"studentId\":\"fake\"}"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync(); text.Should().NotContain("correctOptionId").And.NotContain("isCorrect").And.Contain("hello");
        f.Handler.Requests.Single().Body!.ToJsonString().Should().Be("{\"mode\":\"new\"}");
        f.Handler.Requests.Single().Path.Should().Be($"/api/vocabulary/students/{Student}/questions/next?{DateQuery}");
        f.Handler.Requests.Single().HasCredentials.Should().BeFalse();
    }
    [Theory]
    [InlineData("{\"unknown\":true,\"Unknown\":false,\"elapsedMs\":0,\"localDate\":\"2026-10-11\",\"tzOffsetMinutes\":0}")]
    [InlineData("{\"unknown\":\"true\",\"elapsedMs\":0,\"localDate\":\"2026-10-11\",\"tzOffsetMinutes\":0}")]
    [InlineData("{\"unknown\":false,\"elapsedMs\":0,\"localDate\":\"2026-10-11\",\"tzOffsetMinutes\":0}")]
    [InlineData("{\"unknown\":true,\"elapsedMs\":-1,\"localDate\":\"2026-10-11\",\"tzOffsetMinutes\":0}")]
    [InlineData("{\"unknown\":true,\"elapsedMs\":86400001,\"localDate\":\"2026-10-11\",\"tzOffsetMinutes\":0}")]
    [InlineData("{\"unknown\":true,\"elapsedMs\":0,\"localDate\":\"2026-02-30\",\"tzOffsetMinutes\":0}")]
    public async Task InvalidAnswerDoesNotReachScoringAsync(string body)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        (await c.PostAsync($"/api/vocabulary/questions/{Question}/answer?studentId={Student}", Json(body))).StatusCode.Should().Be(HttpStatusCode.BadRequest); f.Handler.Requests.Should().BeEmpty();
    }
    [Fact]
    public async Task AnswerInjectsOnlyAuthorizedOwnerAndPreservesIdempotentResultAsync()
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        f.Handler.Data = new JsonObject { ["questionId"] = Question, ["result"] = "Correct", ["correctOptionId"] = Option, ["rating"] = "Good", ["dueAt"] = "2026-10-12T12:00:00Z" };
        var body = Answer.TrimEnd('}') + $",\"studentId\":\"{Other}\",\"actor\":{{\"type\":\"teacher\"}}}}";
        var first = await c.PostAsync($"/api/vocabulary/questions/{Question}/answer?studentId={Student}", Json(body));
        var second = await c.PostAsync($"/api/vocabulary/questions/{Question}/answer?studentId={Student}", Json(body));
        first.StatusCode.Should().Be(HttpStatusCode.OK); (await first.Content.ReadAsStringAsync()).Should().Be(await second.Content.ReadAsStringAsync());
        foreach (var request in f.Handler.Requests) { request.Body!.Count.Should().Be(5); request.Body["studentId"]!.GetValue<string>().Should().Be(Student); request.HasCredentials.Should().BeFalse(); }
        var unknownBody = "{\"unknown\":true,\"elapsedMs\":0,\"localDate\":\"2026-10-11\",\"tzOffsetMinutes\":0}";
        f.Handler.Data!["result"] = "Unknown";
        var unknown = await c.PostAsync($"/api/vocabulary/questions/{Question}/answer?studentId={Student}", Json(unknownBody));
        unknown.StatusCode.Should().Be(HttpStatusCode.OK); (await unknown.Content.ReadAsStringAsync()).Should().Contain("Unknown").And.Contain("correctOptionId");
        f.Handler.Requests.Last().Body!["unknown"]!.GetValue<bool>().Should().BeTrue();
        f.Handler.Requests.Last().Body!["studentId"]!.GetValue<string>().Should().Be(Student);
        f.Handler.Requests.Last().Body!.ContainsKey("optionId").Should().BeFalse();
        var beforeInvalid = f.Handler.Requests.Count;
        (await c.PostAsync($"/api/vocabulary/questions/{Question}/answer?studentId={Student}", Json(unknownBody.TrimEnd('}') + $",\"optionId\":\"{Option}\"}}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        f.Handler.Requests.Count.Should().Be(beforeInvalid);
        // Student owns question lookup: a forged question still carries the authorized student, never a client-supplied owner.
        f.Handler.Status = 404; f.Handler.Code = "VOCAB_QUESTION_NOT_FOUND";
        (await c.PostAsync($"/api/vocabulary/questions/{Other}/answer?studentId={Student}", Json(Answer))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        f.Handler.Requests.Last().Body!["studentId"]!.GetValue<string>().Should().Be(Student);
    }
    [Theory]
    [InlineData("2026-10-15T06:00:00.1234567+00:00")]
    [InlineData(null)]
    public async Task TodayPassesTeacherAdjustedAtThroughUnchangedAsync(string? adjustedAt)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        f.Handler.Data = new JsonObject { ["planId"] = Question, ["localDate"] = "2026-10-11", ["newWords"] = new JsonObject { ["target"] = 1, ["learned"] = 0 },
            ["review"] = new JsonObject { ["inScopeRequired"] = 1, ["inScopeCompleted"] = 0, ["allDue"] = 5 }, ["dayCompleted"] = false, ["completedAt"] = null,
            ["canLearnExtra"] = false, ["teacherAdjustedAt"] = adjustedAt };
        var response = await c.GetAsync($"/api/vocabulary/students/{Student}/today?{DateQuery}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var data = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!.AsObject();
        data.ContainsKey("teacherAdjustedAt").Should().BeTrue();
        var passed = data["teacherAdjustedAt"]?.GetValue<string>();
        passed.Should().Be(adjustedAt);
        data["newWords"]!["target"]!.GetValue<int>().Should().Be(1);
        f.Handler.Requests.Single().Path.Should().Be($"/api/vocabulary/students/{Student}/today?{DateQuery}");
        f.Handler.Requests.Single().HasCredentials.Should().BeFalse();
    }
    [Theory]
    [InlineData(404,"VOCAB_PLAN_NOT_FOUND")]
    [InlineData(410,"VOCAB_QUESTION_EXPIRED")]
    [InlineData(409,"VOCAB_DAY_NOT_COMPLETED")]
    [InlineData(503,"VOCAB_CATALOG_UNAVAILABLE")]
    public async Task DailyErrorsAreSafeAndRetainStatusAsync(int status,string code)
    {
        using var f = new VocabularyFactory(); using var c = Client(f); f.Handler.Status = status; f.Handler.Code = code;
        var response = await c.PostAsync($"/api/vocabulary/questions/{Question}/answer?studentId={Student}",Json(Answer));
        ((int)response.StatusCode).Should().Be(status); var text=await response.Content.ReadAsStringAsync(); text.Should().Contain("errorCode").And.NotContain("private upstream");
    }
    private static string AudioPath(string question = Question, string query = "locale=en-GB")
        => $"/api/vocabulary/questions/{question}/audio?studentId={Student}&{query}";
    private static void NoStore(HttpResponseMessage response) => response.Headers.CacheControl!.NoStore.Should().BeTrue();
    private static JsonObject AudioData(string status = "ready") => new()
    {
        ["locale"] = "en-GB", ["status"] = status,
        ["url"] = status == "missing" ? null : "https://audio.invalid/test.mp3?signature=private",
        ["expiresAt"] = status == "missing" ? null : "2030-01-01T12:00:00Z"
    };

    [Fact]
    public async Task AudioAuthenticationAndMappingAreUncacheableAsync()
    {
        using var f = new VocabularyFactory(); using var anonymous = Client(f, false); using var client = Client(f);
        using var denied = await anonymous.GetAsync(AudioPath());
        denied.StatusCode.Should().Be(HttpStatusCode.Unauthorized); NoStore(denied);
        using var unrelated = await client.GetAsync(AudioPath().Replace(Student, Other));
        unrelated.StatusCode.Should().Be(HttpStatusCode.Forbidden); NoStore(unrelated);
        f.Handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("invalid", "locale=en-GB")]
    [InlineData("00000000-0000-0000-0000-000000000000", "locale=en-GB")]
    [InlineData(Question, "")]
    [InlineData(Question, "locale=en-gb")]
    [InlineData(Question, "locale=en-GB&locale=en-US")]
    [InlineData(Question, "locale=en-GB&Locale=en-GB")]
    [InlineData(Question, "locale=en-GB&studentId=" + Other)]
    public async Task AudioInvalidInputNeverCallsStudentAsync(string question, string query)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        using var response = await c.GetAsync(AudioPath(question, query));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest); NoStore(response);
        f.Handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("ready", "en-GB")]
    [InlineData("stale", "en-US")]
    [InlineData("missing", "en-GB")]
    public async Task AudioProjectsOnlyFourFieldsAndCanonicalOwnerAsync(string status, string locale)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var data = AudioData(status); data["locale"] = locale;
        data["wordId"] = "private-word"; data["assetId"] = "private-asset"; data["source"] = "private-source";
        f.Handler.Data = data;
        using var response = await c.GetAsync(AudioPath(query: $"locale={locale}&actor=ignored"));
        response.StatusCode.Should().Be(HttpStatusCode.OK); NoStore(response);
        var result = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!.AsObject();
        result.Select(pair => pair.Key).Should().BeEquivalentTo("locale", "status", "url", "expiresAt");
        result["status"]!.GetValue<string>().Should().Be(status);
        result["locale"]!.GetValue<string>().Should().Be(locale);
        result["url"]?.GetValue<string>().Should().Be(status == "missing" ? null : data["url"]!.GetValue<string>());
        var request = f.Handler.Requests.Single();
        request.Path.Should().Be($"/api/vocabulary/questions/{Question}/audio?studentId={Student}&locale={locale}");
        request.Body.Should().BeNull(); request.HasCredentials.Should().BeFalse();
    }

    [Theory]
    [InlineData("locale", "\"en-US\"")]
    [InlineData("locale", "42")]
    [InlineData("status", "\"unknown\"")]
    [InlineData("status", "42")]
    [InlineData("url", "null")]
    [InlineData("url", "42")]
    [InlineData("url", "\"/relative.mp3\"")]
    [InlineData("url", "\"file:///private.mp3\"")]
    [InlineData("expiresAt", "null")]
    [InlineData("expiresAt", "42")]
    [InlineData("expiresAt", "\"invalid\"")]
    [InlineData("expiresAt", "remove")]
    [InlineData("url", "remove")]
    public async Task AudioRejectsMalformedFieldsAsync(string key, string raw)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var data = AudioData(); if (raw == "remove") data.Remove(key); else data[key] = JsonNode.Parse(raw);
        f.Handler.Data = data;
        using var response = await c.GetAsync(AudioPath());
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable); NoStore(response);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_UNAVAILABLE").And.NotContain("signature");
    }

    [Theory]
    [InlineData("url")]
    [InlineData("expiresAt")]
    public async Task MissingAudioRejectsNonNullFieldsAsync(string field)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var data = AudioData("missing"); data[field] = "private"; f.Handler.Data = data;
        using var response = await c.GetAsync(AudioPath());
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable); NoStore(response);
    }

    [Theory]
    [InlineData("malformed")]
    [InlineData("timeout")]
    [InlineData("network")]
    public async Task AudioTransportFailuresAreSafeAsync(string failure)
    {
        using var f = new VocabularyFactory(); using var c = Client(f); f.Handler.Failure = failure;
        using var response = await c.GetAsync(AudioPath());
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable); NoStore(response);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_UNAVAILABLE").And.NotContain("private");
    }

    [Theory]
    [InlineData(404, "VOCAB_QUESTION_NOT_FOUND", "词书、单元或计划不存在")]
    [InlineData(409, "VOCAB_AUDIO_LOCKED", "作答后才能听这道题的发音")]
    [InlineData(503, "VOCAB_AUDIO_UNAVAILABLE", "发音暂不可用，请稍后再试")]
    [InlineData(400, "VOCAB_AUDIO_LOCALE_INVALID", "发音口音无效")]
    [InlineData(409, "VOCAB_DAY_NOT_COMPLETED", "计划或当日要求已变化，请刷新后重试")]
    public async Task AudioErrorsUseFixedCodeMessagesAsync(int status, string code, string message)
    {
        using var f = new VocabularyFactory(); using var c = Client(f); f.Handler.Status = status; f.Handler.Code = code;
        using var response = await c.GetAsync(AudioPath());
        ((int)response.StatusCode).Should().Be(status); NoStore(response);
        var data = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        data["errorCode"]!.GetValue<string>().Should().Be(code); data["message"]!.GetValue<string>().Should().Be(message);
    }

    [Fact]
    public async Task AudioCancellationReachesStudentAsync()
    {
        using var f = new VocabularyFactory(); using var c = Client(f); f.Handler.Failure = "cancel";
        using var cancellation = new CancellationTokenSource();
        var pending = c.GetAsync(AudioPath(), cancellation.Token);
        await f.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);
        await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

}
