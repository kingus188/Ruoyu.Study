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
    [InlineData(false)]
    [InlineData(true)]
    public async Task PartOfSpeechChoiceProjectsClueWithoutAnswerFieldsAsync(bool freeReview)
    {
        using var factory = new VocabularyFactory();
        using var client = Client(factory);
        factory.Handler.Data = new JsonObject
        {
            ["status"] = "question",
            ["question"] = new JsonObject
            {
                ["id"] = Question, ["kind"] = "Review", ["direction"] = "PartOfSpeechChoice",
                ["prompt"] = "快乐地", ["anchorWord"] = "happiness", ["partOfSpeech"] = "adverb",
                ["expiresAt"] = "2026-10-11T12:00:00Z", ["correctOptionId"] = Option, ["wordId"] = "private-id",
                ["options"] = new JsonArray(Enumerable.Range(0, 4).Select(i => (JsonNode)new JsonObject
                {
                    ["optionId"] = Guid.NewGuid(), ["text"] = $"Option {i}", ["isCorrect"] = i == 1,
                }).ToArray()),
            },
        };
        var route = freeReview ? "reviews/next" : "questions/next";
        var body = freeReview ? "{}" : """{"mode":"review"}""";
        using var response = await client.PostAsync($"/api/vocabulary/students/{Student}/{route}?{DateQuery}", Json(body));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        var question = JsonNode.Parse(text)!["data"]!["question"]!;
        question["anchorWord"]!.GetValue<string>().Should().Be("happiness");
        question["partOfSpeech"]!.GetValue<string>().Should().Be("adverb");
        text.Should().NotContain("correctOptionId").And.NotContain("isCorrect").And.NotContain("private-id");
    }

    [Theory]
    [InlineData("FormChoice")]
    [InlineData("RelationChoice")]
    [InlineData("FormFill")]
    public async Task LinkedQuestionProjectsOnlyFieldsForItsTypeAsync(string direction)
    {
        using var factory = new VocabularyFactory();
        using var client = Client(factory);
        var question = new JsonObject
        {
            ["id"] = Question, ["kind"] = "Review", ["direction"] = direction, ["prompt"] = "target",
            ["expiresAt"] = "2026-10-11T12:00:00Z", ["correctOptionId"] = Option, ["answerWord"] = "private-answer",
        };
        if (direction != "FormChoice") question["anchorWord"] = "go";
        if (direction != "RelationChoice") question["relationType"] = "past_tense";
        var words = direction == "RelationChoice" ? new[] { "past_tense", "past_participle", "ing_form", "third_person_singular" }
            : new[] { "went", "gone", "going", "goes" };
        if (direction == "FormFill") question["pattern"] = new JsonArray(JsonValue.Create("w"), null, null, null);
        else question["options"] = new JsonArray(words.Select(word => (JsonNode)new JsonObject
        { ["optionId"] = Guid.NewGuid(), ["text"] = word, ["isCorrect"] = false }).ToArray());
        factory.Handler.Data = new JsonObject { ["status"] = "question", ["question"] = question };
        var route = $"/api/vocabulary/students/{Student}/reviews/next?{DateQuery}";
        using var response = await client.PostAsync(route, Json("{}"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("correctOptionId").And.NotContain("isCorrect").And.NotContain("private-answer");
        var projected = JsonNode.Parse(text)!["data"]!["question"]!.AsObject();
        projected.ContainsKey("anchorWord").Should().Be(direction != "FormChoice");
        projected.ContainsKey("relationType").Should().Be(direction != "RelationChoice");
        projected.ContainsKey("pattern").Should().Be(direction == "FormFill");
        projected.ContainsKey("options").Should().Be(direction != "FormFill");

        if (direction == "RelationChoice") question["options"]![0]!["text"] = "invented";
        else question["relationType"] = "invented";
        (await client.PostAsync(route, Json("{}"))).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task NewQuestionProjectsFamilyHintWithoutItsSourceIdsAsync()
    {
        using var factory = new VocabularyFactory();
        using var client = Client(factory);
        factory.Handler.Data = new JsonObject
        {
            ["status"] = "question", ["question"] = new JsonObject
            {
                ["id"] = Question, ["kind"] = "New", ["direction"] = "EnglishToChinese", ["prompt"] = "went",
                ["expiresAt"] = "2026-10-11T12:00:00Z",
                ["familySource"] = new JsonObject { ["word"] = "go", ["relationType"] = "past_tense", ["direction"] = "outgoing", ["wordId"] = "private-id" },
                ["options"] = new JsonArray(Enumerable.Range(0, 4).Select(i => (JsonNode)new JsonObject
                { ["optionId"] = Guid.NewGuid(), ["text"] = $"Option {i}" }).ToArray()),
            },
        };
        using var response = await client.PostAsync($"/api/vocabulary/students/{Student}/questions/next?{DateQuery}", Json("""{"mode":"new"}"""));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        JsonNode.Parse(text)!["data"]!["question"]!["familySource"]!["word"]!.GetValue<string>().Should().Be("go");
        text.Should().NotContain("private-id");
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
        f.Handler.Data = new JsonObject { ["questionId"] = Question, ["result"] = "Correct", ["correctOptionId"] = Option, ["rating"] = "Good", ["dueAt"] = "2026-10-12T12:00:00Z", ["answer_word"] = "private" };
        var body = Answer.TrimEnd('}') + $",\"studentId\":\"{Other}\",\"actor\":{{\"type\":\"teacher\"}}}}";
        var first = await c.PostAsync($"/api/vocabulary/questions/{Question}/answer?studentId={Student}", Json(body));
        var second = await c.PostAsync($"/api/vocabulary/questions/{Question}/answer?studentId={Student}", Json(body));
        first.StatusCode.Should().Be(HttpStatusCode.OK); (await first.Content.ReadAsStringAsync()).Should().Be(await second.Content.ReadAsStringAsync()).And.NotContain("private");
        JsonNode.Parse(await first.Content.ReadAsStringAsync())!["data"]!.AsObject().Select(x => x.Key)
            .Should().BeEquivalentTo("questionId", "result", "correctOptionId", "rating", "dueAt");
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
    [InlineData(1, true)]
    [InlineData(3, false)]
    public async Task AnswerProjectsUsableBatchProgressWithoutDiscardingTheGradeAsync(int completed, bool usable)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        f.Handler.Data = new JsonObject {
            ["questionId"] = Question, ["result"] = "Correct", ["correctOptionId"] = Option,
            ["rating"] = "Good", ["dueAt"] = "2026-10-12T12:00:00Z",
            ["extraBatch"] = new JsonObject { ["id"] = Other, ["target"] = 2, ["required"] = 2,
                ["completed"] = completed, ["completedAt"] = null, ["internal"] = "private" }
        };
        using var response = await c.PostAsync($"/api/vocabulary/questions/{Question}/answer?studentId={Student}", Json(Answer));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("private");
        var data = JsonNode.Parse(text)!["data"]!.AsObject();
        data["result"]!.GetValue<string>().Should().Be("Correct");
        data.ContainsKey("extraBatch").Should().Be(usable);
        if (usable) data["extraBatch"]!["completed"]!.GetValue<int>().Should().Be(completed);
    }

    [Theory]
    [InlineData("2026-10-15T06:00:00.1234567+00:00")]
    [InlineData(null)]
    public async Task TodayPassesLearningGroupsDailyWordsAndTeacherAdjustedAtThroughUnchangedAsync(string? adjustedAt)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        f.Handler.Data = new JsonObject { ["planId"] = Question, ["localDate"] = "2026-10-11", ["newWords"] = new JsonObject { ["target"] = 20, ["learned"] = 3 },
            ["learning"] = new JsonObject { ["required"] = 20, ["completed"] = 3, ["fillReviewRequired"] = 17, ["fillReviewCompleted"] = 0 },
            ["review"] = new JsonObject { ["inScopeRequired"] = 1, ["inScopeCompleted"] = 0, ["allDue"] = 5 }, ["dayCompleted"] = false, ["completedAt"] = null,
            ["dailyWords"] = new JsonObject { ["counted"] = 23, ["target"] = 21 },
            ["canLearnExtra"] = false, ["teacherAdjustedAt"] = adjustedAt };
        var response = await c.GetAsync($"/api/vocabulary/students/{Student}/today?{DateQuery}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var data = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!.AsObject();
        data.ContainsKey("teacherAdjustedAt").Should().BeTrue();
        var passed = data["teacherAdjustedAt"]?.GetValue<string>();
        passed.Should().Be(adjustedAt);
        data["newWords"]!["target"]!.GetValue<int>().Should().Be(20);
        data["newWords"]!["learned"]!.GetValue<int>().Should().Be(3);
        data["learning"]!["required"]!.GetValue<int>().Should().Be(20);
        data["learning"]!["fillReviewRequired"]!.GetValue<int>().Should().Be(17);
        data["dailyWords"]!["counted"]!.GetValue<int>().Should().Be(23);
        data["dailyWords"]!["target"]!.GetValue<int>().Should().Be(21);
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

    private static string NextPath(bool free) => $"/api/vocabulary/students/{Student}/{(free ? "reviews/next" : "questions/next")}?{DateQuery}";
    private static string NextBody(bool free) => free ? "{}" : "{\"mode\":\"review\"}";
    private static string AnswerPath => $"/api/vocabulary/questions/{Question}/answer?studentId={Student}";
    private static JsonObject FillQuestion() => new()
    {
        ["id"] = Question, ["kind"] = "Review", ["direction"] = "FillLetters", ["prompt"] = "a meaning",
        ["expiresAt"] = "2030-01-01T12:00:00Z", ["pattern"] = new JsonArray("𐐀", null, "-", " ", "'", null),
        ["answer_word"] = "private", ["hiddenLetters"] = new JsonArray("private"), ["wordId"] = "private"
    };
    private static JsonObject AnswerData(bool fill = true) => new()
    {
        ["questionId"] = Question, ["result"] = "Correct", ["rating"] = "Good", ["dueAt"] = "2030-01-01T12:00:00Z",
        ["correctOptionId"] = fill ? null : Option
    };
    private static string LettersBody(string letters) => "{\"letters\":" + letters + ",\"elapsedMs\":50,\"localDate\":\"2026-10-11\",\"tzOffsetMinutes\":480}";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FillQuestionProjectsExactlyTheSavedPublicPatternAsync(bool free)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var question = FillQuestion();
        f.Handler.Data = new JsonObject { ["status"] = "question", ["question"] = question, ["private"] = "secret" };
        using var response = await c.PostAsync(NextPath(free), Json(NextBody(free)));
        response.StatusCode.Should().Be(HttpStatusCode.OK); NoStore(response);
        var data = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!.AsObject();
        data.Select(x => x.Key).Should().BeEquivalentTo("status", "question");
        var projected = data["question"]!.AsObject();
        projected.Select(x => x.Key).Should().BeEquivalentTo("id", "kind", "direction", "prompt", "pattern", "expiresAt");
        JsonNode.DeepEquals(projected["pattern"], question["pattern"]).Should().BeTrue();
        (await response.Content.ReadAsStringAsync()).Should().NotContain("private").And.NotContain("secret");
        f.Handler.Requests.Single().HasCredentials.Should().BeFalse();
    }

    [Theory]
    [InlineData("no-blank")]
    [InlineData("multiple")]
    [InlineData("number")]
    [InlineData("object")]
    [InlineData("missing")]
    [InlineData("null")]
    [InlineData("empty")]
    [InlineData("surrogate")]
    [InlineData("options")]
    [InlineData("null-options")]
    [InlineData("direction")]
    public async Task InvalidFillQuestionFailsClosedOnBothPathsAsync(string mutation)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var question = FillQuestion();
        if (mutation == "no-blank") question["pattern"] = new JsonArray("a");
        if (mutation == "multiple") question["pattern"] = new JsonArray("ab", null);
        if (mutation == "number") question["pattern"] = new JsonArray(42, null);
        if (mutation == "object") question["pattern"] = new JsonArray(new JsonObject(), null);
        if (mutation == "missing") question.Remove("pattern");
        if (mutation == "null") question["pattern"] = null;
        if (mutation == "empty") question["pattern"] = new JsonArray();
        if (mutation == "surrogate") question["pattern"] = JsonNode.Parse("[\"\\uD800\",null]");
        if (mutation == "options") question["options"] = new JsonArray();
        if (mutation == "null-options") question["options"] = null;
        if (mutation == "direction") question["direction"] = "Unknown";
        f.Handler.Data = new JsonObject { ["status"] = "question", ["question"] = question };
        foreach (var free in new[] { false, true })
        {
            using var response = await c.PostAsync(NextPath(free), Json(NextBody(free)));
            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable); NoStore(response);
            (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_UNAVAILABLE").And.NotContain("private");
        }
    }

    [Theory]
    [InlineData("EnglishToChinese")]
    [InlineData("ChineseToEnglish")]
    public async Task BothChoiceDirectionsKeepTheirPublicShapeAsync(string direction)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var question = FillQuestion(); question.Remove("pattern"); question["direction"] = direction;
        question["options"] = new JsonArray(Enumerable.Range(1, 4).Select(i => (JsonNode)new JsonObject
        { ["optionId"] = $"00000000-0000-0000-0000-{i:000000000000}", ["text"] = $"Option {i}", ["isCorrect"] = true }).ToArray());
        f.Handler.Data = new JsonObject { ["status"] = "question", ["question"] = question };
        foreach (var free in new[] { false, true })
        {
            using var response = await c.PostAsync(NextPath(free), Json(NextBody(free)));
            response.StatusCode.Should().Be(HttpStatusCode.OK); NoStore(response);
            var projected = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["question"]!.AsObject();
            projected.Select(x => x.Key).Should().BeEquivalentTo("id", "kind", "direction", "prompt", "options", "expiresAt");
            projected["options"]!.AsArray().Should().HaveCount(4);
            foreach (var option in projected["options"]!.AsArray()) option!.AsObject().Select(x => x.Key).Should().BeEquivalentTo("optionId", "text");
        }
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("[null]")]
    [InlineData("[42]")]
    [InlineData("[\"ab\"]")]
    [InlineData("[\"\"]")]
    [InlineData("[\"!\"]")]
    [InlineData("[\"é\"]")]
    [InlineData("[\"\\uD800\"]")]
    [InlineData("[\"\\uDC00\"]")]
    [InlineData("[\"𐐨\"],\"optionId\":\"" + Option + "\"")]
    [InlineData("[\"a\"],\"unknown\":true")]
    [InlineData("[\"a\"],\"Letters\":[\"b\"]")]
    [InlineData("[\"a\"],\"letters\":[\"b\"]")]
    [InlineData("[\"a\"],\"Letters\":42")]
    public async Task InvalidLettersNeverCallStudentAsync(string letters)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        using var response = await c.PostAsync(AnswerPath, Json(LettersBody(letters)));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest); NoStore(response);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_INVALID_REQUEST");
        f.Handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(2)]
    [InlineData(65)]
    public async Task LettersForwardUnchangedAndFirstResultCanBeReplayedAsync(int count)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var letters = new JsonArray(Enumerable.Range(0, count).Select(i => (JsonNode)JsonValue.Create(i % 2 == 0 ? "𐐨" : "é")!).ToArray());
        var data = AnswerData(); data["correctWord"] = "𐐀-é"; data["answer_word"] = "private"; data["wordId"] = "private";
        f.Handler.Data = data;
        var body = LettersBody(letters.ToJsonString() + ",\"Letters\":" + letters.ToJsonString() + ",\"unknown\":false,\"studentId\":\"" + Other + "\",\"actor\":\"teacher\"");
        string? first = null;
        var attempts = count > 64 ? 1 : 2;
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            using var response = await c.PostAsync(AnswerPath, Json(body));
            response.StatusCode.Should().Be(HttpStatusCode.OK); NoStore(response);
            var text = await response.Content.ReadAsStringAsync();
            if (first != null) text.Should().Be(first); first = text;
            var projected = JsonNode.Parse(text)!["data"]!.AsObject();
            projected.Select(x => x.Key).Should().BeEquivalentTo("questionId", "result", "correctOptionId", "correctWord", "rating", "dueAt");
            projected["correctWord"]!.GetValue<string>().Should().Be("𐐀-é"); projected["correctOptionId"].Should().BeNull();
            var request = f.Handler.Requests.Last();
            JsonNode.DeepEquals(request.Body!["letters"], letters).Should().BeTrue();
            request.Body["studentId"]!.GetValue<string>().Should().Be(Student); request.HasCredentials.Should().BeFalse();
            request.Body.ContainsKey("actor").Should().BeFalse(); request.Body.ContainsKey("Letters").Should().BeFalse();
        }
        f.Handler.Requests.Should().HaveCount(attempts);
    }

    [Theory]
    [InlineData("Correct", "Good")]
    [InlineData("Wrong", "Again")]
    [InlineData("Unknown", "Again")]
    public async Task FillAnswerExposesOnlyJudgedWordForEachResultAsync(string result, string rating)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var data = AnswerData(); data["correctWord"] = "word"; data["result"] = result; data["rating"] = rating; data["private"] = "secret";
        f.Handler.Data = data;
        var body = result == "Unknown" ? LettersBody("[\"a\"]").Replace("\"letters\":[\"a\"]", "\"unknown\":true") : LettersBody("[\"a\"]");
        using var response = await c.PostAsync(AnswerPath, Json(body));
        response.StatusCode.Should().Be(HttpStatusCode.OK); NoStore(response);
        var projected = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!.AsObject();
        projected.Should().HaveCount(6); projected["result"]!.GetValue<string>().Should().Be(result);
        projected["correctWord"]!.GetValue<string>().Should().Be("word"); projected.ContainsKey("private").Should().BeFalse();
    }

    [Theory]
    [InlineData("questionId", "remove")]
    [InlineData("questionId", "null")]
    [InlineData("questionId", "42")]
    [InlineData("questionId", "\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("result", "remove")]
    [InlineData("result", "42")]
    [InlineData("result", "\"UnknownValue\"")]
    [InlineData("rating", "remove")]
    [InlineData("rating", "1")]
    [InlineData("rating", "\"UnknownValue\"")]
    [InlineData("dueAt", "remove")]
    [InlineData("dueAt", "42")]
    [InlineData("dueAt", "\"invalid\"")]
    [InlineData("correctOptionId", "remove")]
    [InlineData("correctOptionId", "42")]
    [InlineData("correctOptionId", "\"44444444-4444-4444-4444-444444444444\"")]
    [InlineData("correctWord", "null")]
    [InlineData("correctWord", "\"\"")]
    [InlineData("correctWord", "42")]
    [InlineData("correctWord", "remove")]
    public async Task InvalidFillAnswerFailsClosedAsync(string key, string raw)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var data = AnswerData(); data["correctWord"] = "private";
        if (raw == "remove") data.Remove(key); else data[key] = JsonNode.Parse(raw);
        f.Handler.Data = data;
        using var response = await c.PostAsync(AnswerPath, Json(LettersBody("[\"a\"]")));
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable); NoStore(response);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_UNAVAILABLE").And.NotContain("private");
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"\"")]
    [InlineData("\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("42")]
    [InlineData("remove")]
    public async Task InvalidChoiceAnswerFailsClosedAsync(string raw)
    {
        using var f = new VocabularyFactory(); using var c = Client(f); var data = AnswerData(false);
        if (raw == "remove") data.Remove("correctOptionId"); else data["correctOptionId"] = JsonNode.Parse(raw);
        f.Handler.Data = data;
        using var response = await c.PostAsync(AnswerPath, Json(Answer));
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable); NoStore(response);
    }

    [Fact]
    public async Task StudentLettersErrorHasFixedSafeMessageAsync()
    {
        using var f = new VocabularyFactory(); using var c = Client(f); f.Handler.Status = 400; f.Handler.Code = "VOCAB_LETTERS_INVALID";
        using var response = await c.PostAsync(AnswerPath, Json(LettersBody("[\"a\"]")));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest); NoStore(response);
        var data = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        data["errorCode"]!.GetValue<string>().Should().Be("VOCAB_LETTERS_INVALID");
        data["message"]!.GetValue<string>().Should().Be("填入的字母无效，请检查后重试");
    }

    [Theory]
    [InlineData("daily")]
    [InlineData("free")]
    [InlineData("answer")]
    public async Task AllLearningResponsesAreUncacheableIncludingDeniedAndInvalidAsync(string route)
    {
        using var f = new VocabularyFactory(); using var c = Client(f); using var anonymous = Client(f, false);
        var path = route == "answer" ? AnswerPath : NextPath(route == "free");
        var body = route == "answer" ? Answer : NextBody(route == "free");
        using var denied = await anonymous.PostAsync(path, Json(body));
        denied.StatusCode.Should().Be(HttpStatusCode.Unauthorized); NoStore(denied);
        using var unrelated = await c.PostAsync(path.Replace(Student, Other), Json(body));
        unrelated.StatusCode.Should().Be(HttpStatusCode.Forbidden); NoStore(unrelated);
        using var invalid = await c.PostAsync(path, Json("[]"));
        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest); NoStore(invalid);
        f.Handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("daily")]
    [InlineData("free")]
    [InlineData("answer")]
    public async Task LearningCancellationReachesStudentAsync(string route)
    {
        using var f = new VocabularyFactory(); using var c = Client(f); f.Handler.Failure = "cancel";
        using var cancellation = new CancellationTokenSource();
        var request = c.PostAsync(route == "answer" ? AnswerPath : NextPath(route == "free"),
            Json(route == "answer" ? LettersBody("[\"a\"]") : NextBody(route == "free")), cancellation.Token);
        await f.Handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await f.Handler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData("daily")]
    [InlineData("free")]
    [InlineData("answer")]
    public async Task TransportFailuresAndInvalidDataAreSafeOnLearningRoutesAsync(string route)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var path = route == "answer" ? AnswerPath : NextPath(route == "free");
        var body = route == "answer" ? LettersBody("[\"a\"]") : NextBody(route == "free");
        foreach (var failure in new[] { "network", "timeout", "malformed" })
        {
            f.Handler.Failure = failure;
            using var response = await c.PostAsync(path, Json(body));
            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable); NoStore(response);
            (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_UNAVAILABLE").And.NotContain("private");
        }
        f.Handler.Failure = null;
        foreach (var raw in new[] { "[]", "42", "{}", "{\"status\":\"question\",\"question\":42}", "{\"result\":\"Correct\",\"result\":\"Wrong\",\"status\":\"question\"}" })
        {
            f.Handler.Data = JsonNode.Parse(raw);
            using var response = await c.PostAsync(path, Json(body));
            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable); NoStore(response);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DuplicateQuestionPropertiesFailClosedAsync(bool free)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        var raw = FillQuestion().ToJsonString();
        f.Handler.Data = JsonNode.Parse("{\"status\":\"question\",\"question\":" + raw.TrimEnd('}') + ",\"pattern\":[null]}}");
        using var response = await c.PostAsync(NextPath(free), Json(NextBody(free)));
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable); NoStore(response);
    }

    [Theory]
    [InlineData("new", "55555555-5555-4555-8555-555555555555")]
    [InlineData("extra", "invalid")]
    [InlineData("extra", "00000000-0000-0000-0000-000000000000")]
    public async Task ExtraBatchIdsAreValidatedBeforeDownstreamAsync(string mode, string batch)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        using var response = await c.PostAsync($"/api/vocabulary/students/{Student}/questions/next?{DateQuery}",
            Json(new JsonObject { ["mode"] = mode, ["extraBatchId"] = batch }.ToJsonString()));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        f.Handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, "extra")]
    [InlineData(true, "extra")]
    [InlineData(false, "extra-review")]
    [InlineData(true, "extra-review")]
    public async Task ExtraBatchCanonicalizationAndProgressProjectionExcludeSavedWordsAsync(bool done, string mode)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        const string batch = "55555555-5555-4555-8555-555555555555";
        f.Handler.Data = new JsonObject
        {
            ["status"] = "done", ["reason"] = "extra-batch-completed",
            ["extraBatch"] = new JsonObject { ["id"] = batch, ["target"] = 20, ["required"] = 20, ["completed"] = done ? 20 : 7,
                ["completedAt"] = done ? "2026-10-26T12:00:00Z" : null, ["words"] = "answer-canary" },
        };
        if (!done)
        {
            f.Handler.Data!["status"] = "question";
            f.Handler.Data.AsObject().Remove("reason");
            f.Handler.Data["question"] = new JsonObject
            {
                ["id"] = Question, ["kind"] = mode == "extra-review" ? "Review" : "Extra", ["direction"] = "EnglishToChinese", ["prompt"] = "hello", ["expiresAt"] = "2026-10-26T12:00:00Z",
                ["options"] = new JsonArray(Enumerable.Range(0, 4).Select(i => (JsonNode)new JsonObject { ["optionId"] = Guid.NewGuid().ToString(), ["text"] = $"Option {i}" }).ToArray()),
            };
        }
        using var response = await c.PostAsync($"/api/vocabulary/students/{Student}/questions/next?{DateQuery}",
            Json(new JsonObject { ["Mode"] = $" {mode.ToUpperInvariant()} ", ["extraBatchId"] = "{" + batch + "}" }.ToJsonString()));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        f.Handler.Requests.Single().Body!["extraBatchId"]!.GetValue<string>().Should().Be(batch);
        f.Handler.Requests.Single().Body!["mode"]!.GetValue<string>().Should().Be(mode);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("answer-canary").And.NotContain("words");
        var progress = JsonNode.Parse(text)!["data"]!["extraBatch"]!.AsObject();
        progress.Count.Should().Be(5);
        progress["required"]!.GetValue<int>().Should().Be(20);
        progress["completed"]!.GetValue<int>().Should().Be(done ? 20 : 7);
    }

    [Theory]
    [InlineData("no-reviewable-words", 0, false, false)]
    [InlineData("no-reviewable-words", 3, true, false)]
    [InlineData("no-reviewable-words", 0, true, true)]
    [InlineData("extra-batch-completed", 0, true, false)]
    public async Task ExtraReviewCompletionMustMatchItsReasonAsync(string reason, int required, bool closed, bool accepted)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        f.Handler.Data = new JsonObject { ["status"] = "done", ["reason"] = reason, ["extraBatch"] = new JsonObject
        {
            ["id"] = Other, ["target"] = 50, ["required"] = required, ["completed"] = required,
            ["completedAt"] = closed ? "2026-10-26T12:00:00Z" : null
        } };
        using var response = await c.PostAsync($"/api/vocabulary/students/{Student}/questions/next?{DateQuery}",
            Json("""{"mode":"extra-review"}"""));
        response.StatusCode.Should().Be(accepted ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable);
    }

    [Theory]
    [InlineData(-1, 20, 0)]
    [InlineData(20, 21, 0)]
    [InlineData(20, 20, 21)]
    [InlineData(20, 20, 20)]
    public async Task InvalidExtraBatchProgressFailsClosedAsync(int target, int required, int completed)
    {
        using var f = new VocabularyFactory(); using var c = Client(f);
        f.Handler.Data = new JsonObject { ["status"] = "done", ["reason"] = "extra-batch-completed", ["extraBatch"] = new JsonObject
        { ["id"] = Other, ["target"] = target, ["required"] = required, ["completed"] = completed, ["completedAt"] = null } };
        using var response = await c.PostAsync($"/api/vocabulary/students/{Student}/questions/next?{DateQuery}", Json("{\"mode\":\"extra\"}"));
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

}
