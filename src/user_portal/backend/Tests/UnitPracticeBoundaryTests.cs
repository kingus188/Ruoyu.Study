using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

public sealed class UnitPracticeBoundaryTests
{
    [Fact]
    public async Task AuthorizedScopeIsForwardedExactlyAndPromptHidesAnswerAsync()
    {
        using var factory = new VocabularyFactory();
        var student = Guid.NewGuid();
        factory.AllowedStudents = [new StudentInfo { Id = student.ToString(), Name = "Fixture" }];
        using var client = factory.CreateClient();
        var path = $"/api/vocabulary/students/{student}/unit-practice";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", "fixture")])));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/unit-practice")).StatusCode);
        var session = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path,
            new { sessionId = session, bookId = "book", unitIds = new[] { "u1", "u3" } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path,
            new { sessionId = session, bookId = "book", unitId = " " })).StatusCode);
        Assert.Empty(factory.Handler.Requests);
        factory.Handler.RoutedData["/unit-practice"] = null;
        var empty = await client.GetFromJsonAsync<JsonObject>(path);
        Assert.Null(empty!["data"]);
        factory.Handler.RoutedData.Clear();
        factory.Handler.Data = new JsonObject { ["nextQuestion"] = new JsonObject {
            ["meaning"] = "test", ["word"] = "private answer", ["spellingHint"] = "t___" } };
        var started = await client.PostAsJsonAsync(path, new { sessionId = session, bookId = "b", unitId = "u3", actor = "teacher" });
        started.EnsureSuccessStatusCode();
        var data = (await started.Content.ReadFromJsonAsync<JsonObject>())!["data"]!;
        Assert.Null(data["nextQuestion"]!["word"]);
        Assert.Equal("t___", data["nextQuestion"]!["spellingHint"]!.ToString());
        var forwarded = factory.Handler.Requests.Last().Body!;
        Assert.Equal("u3", forwarded["unitId"]!.ToString());
        Assert.False(forwarded.ContainsKey("unitIds"));
        Assert.False(forwarded.ContainsKey("actor"));
        (await client.PostAsJsonAsync(path, new { sessionId = Guid.NewGuid(), bookId = "b", unitId = "u1", previousSessionId = session })).EnsureSuccessStatusCode();
        var single = factory.Handler.Requests.Last().Body!;
        Assert.Equal("u1", single["unitId"]!.ToString());
        Assert.False(single.ContainsKey("unitIds"));
        Assert.Equal(session.ToString(), single["previousSessionId"]!.ToString());
        var answers = $"{path}/{session}/answers";
        var questionId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(answers, new { questionId, answer = "word", unknown = true })).StatusCode);
        (await client.PostAsJsonAsync(answers, new { questionId, unknown = true })).EnsureSuccessStatusCode();
        (await client.PutAsync($"{path}/{session}/rounds/2", null)).EnsureSuccessStatusCode();
        Assert.All(factory.Handler.Requests, r => Assert.False(r.HasCredentials));
        factory.Handler.Status = 503;
        factory.Handler.Code = "VOCAB_LEARNING_UNAVAILABLE";
        var unavailable = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal("VOCAB_LEARNING_UNAVAILABLE", (await unavailable.Content.ReadFromJsonAsync<JsonObject>())!["errorCode"]!.ToString());
    }

    [Fact]
    public async Task ModesAndAnswerKindsAreForwardedAndChoicesHideCorrectnessAsync()
    {
        using var factory = new VocabularyFactory();
        var student = Guid.NewGuid();
        factory.AllowedStudents = [new StudentInfo { Id = student.ToString(), Name = "Fixture" }];
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", "fixture")])));
        var path = $"/api/vocabulary/students/{student}/unit-practice";
        var session = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path,
            new { sessionId = session, bookId = "b", unitId = "u1", mode = "Choice" })).StatusCode);
        Assert.Empty(factory.Handler.Requests);
        var option = Guid.NewGuid();
        factory.Handler.Data = new JsonObject
        {
            ["mode"] = "choice",
            ["nextQuestion"] = new JsonObject
            {
                ["questionId"] = Guid.NewGuid(), ["position"] = 1, ["type"] = "ChineseToEnglish", ["prompt"] = "苹果",
                ["answerWord"] = "apple", ["options"] = new JsonArray(new JsonObject { ["optionId"] = option, ["text"] = "apple", ["isCorrect"] = true })
            }
        };
        var started = await client.PostAsJsonAsync(path, new { sessionId = session, bookId = "b", unitId = "u1", mode = "choice" });
        started.EnsureSuccessStatusCode();
        var data = (await started.Content.ReadFromJsonAsync<JsonObject>())!["data"]!;
        Assert.Equal("choice", data["mode"]!.ToString());
        var question = data["nextQuestion"]!.AsObject();
        Assert.Equal("ChineseToEnglish", question["type"]!.ToString());
        Assert.Equal("苹果", question["prompt"]!.ToString());
        Assert.False(question.ContainsKey("answerWord"));
        var shown = Assert.Single(question["options"]!.AsArray())!.AsObject();
        Assert.Equal(["optionId", "text"], shown.Select(p => p.Key).Order());
        Assert.Equal("choice", factory.Handler.Requests.Last().Body!["mode"]!.ToString());
        (await client.PostAsJsonAsync(path, new { sessionId = Guid.NewGuid(), bookId = "b", unitId = "u1", previousSessionId = session })).EnsureSuccessStatusCode();
        Assert.False(factory.Handler.Requests.Last().Body!.ContainsKey("mode"));

        factory.Handler.Data = new JsonObject
        {
            ["nextQuestion"] = new JsonObject { ["type"] = "FillLetters", ["prompt"] = "苹果", ["pattern"] = new JsonArray("a", null, "p", null, "e"), ["answerWord"] = "apple" }
        };
        var fill = (await client.GetFromJsonAsync<JsonObject>(path))!["data"]!["nextQuestion"]!.AsObject();
        Assert.Equal(5, fill["pattern"]!.AsArray().Count);
        Assert.False(fill.ContainsKey("answerWord"));

        var answers = $"{path}/{session}/answers";
        var questionId = Guid.NewGuid();
        var before = factory.Handler.Requests.Count;
        foreach (var invalid in new object[]
        {
            new { questionId, optionId = option, answer = "apple" },
            new { questionId, optionId = Guid.Empty },
            new { questionId, letters = Array.Empty<string>() },
            new { questionId, letters = new[] { "p", "" } },
            new { questionId, letters = new[] { "p" }, unknown = true }
        }) Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(answers, invalid)).StatusCode);
        Assert.Equal(before, factory.Handler.Requests.Count);
        (await client.PostAsJsonAsync(answers, new { questionId, optionId = option })).EnsureSuccessStatusCode();
        Assert.Equal(option.ToString(), factory.Handler.Requests.Last().Body!["optionId"]!.ToString());
        (await client.PostAsJsonAsync(answers, new { questionId, letters = new[] { "P", "l" } })).EnsureSuccessStatusCode();
        var letters = factory.Handler.Requests.Last().Body!;
        Assert.Equal("[\"P\",\"l\"]", letters["letters"]!.ToJsonString());
        Assert.False(letters.ContainsKey("answer"));
    }
}
