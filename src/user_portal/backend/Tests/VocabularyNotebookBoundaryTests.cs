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

/// <summary>
/// ADR-0027 生词本：只转发当前账户可访问学生的请求，actor 固定为 student，请求体只保留白名单字段。
/// The resubmit route needs word and meaning, forwards only word, partOfSpeech and meaning, and maps the new 409 code.
/// Photo import forwards exactly one JPEG or PNG file part for a verified student, and refuses anything else first.
/// </summary>
public sealed class VocabularyNotebookBoundaryTests
{
    private const string StudentId = "11111111-1111-1111-1111-111111111111";
    private const string OtherId = "22222222-2222-2222-2222-222222222222";
    private const string ItemId = "33333333-3333-3333-3333-333333333333";

    private static HttpClient Client(VocabularyFactory factory, bool authenticated = true, string account = "fixture-account")
    {
        factory.AllowedStudents = new() { new StudentInfo { Id = StudentId, Name = "Fixture student" } };
        var client = factory.CreateClient();
        if (authenticated)
        {
            var token = new JwtSecurityToken(claims: new[] { new Claim("sub", account) });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                new JwtSecurityTokenHandler().WriteToken(token));
        }
        return client;
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private const string Resubmit = "{\"word\":\"qwzx\",\"meaning\":\"乱码\"}";

    [Fact]
    public async Task WordFamilyForwardsOnlyVerifiedStudentAndSelectionsAsync()
    {
        using var factory = new VocabularyFactory();
        using var client = Client(factory);
        const string body = """
            {"sourceWordKey":"happy","items":[{"relationId":"r1","meaningId":"m1","studentId":"forged"}],
            "actor":{"type":"teacher"}}
            """;
        const string route = "/api/vocabulary/notebook/word-family";
        (await client.PostAsync($"{route}/items?studentId={OtherId}", Json(body))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        factory.Handler.Requests.Should().BeEmpty();
        (await client.GetAsync($"{route}/candidates?studentId={StudentId}&wordKey=a%2Fb&actor=teacher")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsync($"{route}/items?studentId={StudentId}", Json(body))).StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Handler.Requests[0].Path.Should().Be($"/api/vocabulary/students/{StudentId}/word-family/candidates?actor=student&wordKey=a%2Fb");
        var sent = factory.Handler.Requests[1].Body!;
        sent["actor"]!.ToJsonString().Should().Be("""{"type":"student"}""");
        sent["items"]!.ToJsonString().Should().Be("""[{"relationId":"r1","meaningId":"m1"}]""");
        factory.Handler.Requests.Should().OnlyContain(entry => !entry.HasCredentials);
    }

    [Fact]
    public async Task ForeignOrMissingStudentsNeverReachStudentAsync()
    {
        using var factory = new VocabularyFactory();
        using (var anonymous = Client(factory, false))
            (await anonymous.GetAsync($"/api/vocabulary/notebook?studentId={StudentId}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var client = Client(factory);
        (await client.GetAsync("/api/vocabulary/notebook")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync($"/api/vocabulary/notebook?studentId={OtherId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PostAsync($"/api/vocabulary/notebook/items/{ItemId}/remove?studentId={OtherId}", Json("{}"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PostAsync($"/api/vocabulary/notebook/items/{ItemId}/resubmit?studentId={OtherId}", Json(Resubmit))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PostAsync($"/api/vocabulary/notebook/items/{ItemId}/resubmit", Json(Resubmit))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync($"/api/vocabulary/notebook?studentId={StudentId}&studentId={StudentId}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"meaningId\":\"m\"}")]
    [InlineData("{\"word\":\"apple\"}")]
    [InlineData("{\"word\":\"apple\",\"Word\":\"pear\",\"meaning\":\"x\"}")]
    [InlineData("[]")]
    public async Task InvalidAddNeverCallsStudentAsync(string body)
    {
        using var factory = new VocabularyFactory();
        using var client = Client(factory);
        (await client.PostAsync($"/api/vocabulary/notebook/items?studentId={StudentId}", Json(body))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetAsync($"/api/vocabulary/notebook/search?studentId={StudentId}&keyword=%20")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/vocabulary/notebook/items/not-a-guid/remove?studentId={StudentId}", Json("{}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/vocabulary/notebook/items/{ItemId}/resubmit?studentId={StudentId}", Json(body))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("{\"word\":\"qwzx\",\"meaningId\":\"m\"}")]
    [InlineData("{\"meaning\":\"乱码\"}")]
    [InlineData("{\"word\":\"qwzx\",\"meaning\":1}")]
    [InlineData("{\"word\":\"qwzx\",\"meaning\":\"乱码\",\"Meaning\":\"x\"}")]
    public async Task InvalidResubmitNeverCallsStudentAsync(string body)
    {
        using var factory = new VocabularyFactory();
        using var client = Client(factory);
        (await client.PostAsync($"/api/vocabulary/notebook/items/{ItemId}/resubmit?studentId={StudentId}", Json(body))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/vocabulary/notebook/items/not-a-guid/resubmit?studentId={StudentId}", Json(Resubmit))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task NotebookReadsUseOnlyTheAuthorizedStudentAndRequestedKeys()
    {
        using var factory = new VocabularyFactory();
        using var client = Client(factory);
        const string route = "/api/vocabulary/notebook";
        var target = $"/api/vocabulary/students/{StudentId}/notebook";
        var keys = Json("""{"keys":[{"wordKey":"go","meaningKey":"move","extra":123}],"actor":"teacher"}""");
        (await client.GetAsync($"{route}/summary?studentId={OtherId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync($"{route}/query?studentId={OtherId}&recent=true")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PostAsync($"{route}/membership?studentId={OtherId}", keys)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync($"{route}/query?studentId={StudentId}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetAsync($"{route}/query?studentId={StudentId}&recent=true&page=0")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"{route}/membership?studentId={StudentId}", Json("""{"keys":[null]}"""))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().BeEmpty();

        (await client.GetAsync($"{route}/summary?studentId={StudentId}")).EnsureSuccessStatusCode();
        (await client.GetAsync($"{route}/query?studentId={StudentId}&teacher=true&recent=true&keyword=%20a%26b%20&page=2&actor=teacher")).EnsureSuccessStatusCode();
        (await client.PostAsync($"{route}/membership?studentId={StudentId}", keys)).EnsureSuccessStatusCode();
        var requests = factory.Handler.Requests;
        requests.Select(request => request.Path).Should().Equal(target + "/summary",
            target + "/query?page=2&keyword=a%26b&teacher=true&recent=true", target + "/membership");
        requests.Last().Body!.ToJsonString().Should().Be("""{"keys":[{"wordKey":"go","meaningKey":"move"}]}""");
        requests.Should().OnlyContain(request => !request.HasCredentials);
    }

    [Fact]
    public async Task RequestsAreForwardedAsTheStudentWithWhitelistedFieldsAsync()
    {
        using var factory = new VocabularyFactory();
        factory.Handler.Data = new JsonObject { ["items"] = new JsonArray() };
        using var client = Client(factory);

        (await client.GetAsync($"/api/vocabulary/notebook?studentId={StudentId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/vocabulary/notebook/search?studentId={StudentId}&keyword=Seren%20dip")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsync($"/api/vocabulary/notebook/items?studentId={StudentId}",
            Json("{\"word\":\"serendipity\",\"meaning\":\"意外发现\",\"actor\":{\"type\":\"teacher\"},\"studentId\":\"x\"}"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsync($"/api/vocabulary/notebook/items/{ItemId}/remove?studentId={StudentId}", Json("{\"actor\":{\"type\":\"teacher\"}}"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsync($"/api/vocabulary/notebook/items/{ItemId}/resubmit?studentId={StudentId}",
            Json("{\"word\":\"qwzx\",\"partOfSpeech\":\"n.\",\"meaning\":\"乱码\",\"meaningId\":\"m\",\"actor\":{\"type\":\"teacher\"},\"studentId\":\"x\"}"))).StatusCode.Should().Be(HttpStatusCode.OK);

        var requests = factory.Handler.Requests;
        requests.Select(request => request.Path).Should().Equal(
            $"/api/vocabulary/students/{StudentId}/notebook",
            "/api/vocabulary/notebook/search?keyword=Seren%20dip",
            $"/api/vocabulary/students/{StudentId}/notebook/items",
            $"/api/vocabulary/students/{StudentId}/notebook/items/{ItemId}/remove",
            $"/api/vocabulary/students/{StudentId}/notebook/items/{ItemId}/resubmit");
        requests[2].Body!["actor"]!["type"]!.GetValue<string>().Should().Be("student");
        requests[2].Body!.ContainsKey("studentId").Should().BeFalse();
        requests[3].Body!["actor"]!["type"]!.GetValue<string>().Should().Be("student");
        requests[4].Body!.Select(field => field.Key).Should().BeEquivalentTo("word", "partOfSpeech", "meaning", "actor");
        requests[4].Body!["actor"]!.ToJsonString().Should().Be("{\"type\":\"student\"}");
        requests[4].Body!["meaning"]!.GetValue<string>().Should().Be("乱码");
        requests.Should().OnlyContain(request => !request.HasCredentials);
    }

    [Fact]
    public async Task StudentErrorsKeepTheirCodesAndHideUpstreamTextAsync()
    {
        using var factory = new VocabularyFactory();
        factory.Handler.Status = 403;
        factory.Handler.Code = "VOCAB_NOTEBOOK_REMOVE_FORBIDDEN";
        using var client = Client(factory);
        var response = await client.PostAsync($"/api/vocabulary/notebook/items/{ItemId}/remove?studentId={StudentId}", Json("{}"));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().Contain("VOCAB_NOTEBOOK_REMOVE_FORBIDDEN").And.Contain("老师加入的词只能由老师移除").And.NotContain("private upstream body");

        factory.Handler.Status = 409;
        factory.Handler.Code = "VOCAB_NOTEBOOK_ITEM_NOT_REJECTED";
        response = await client.PostAsync($"/api/vocabulary/notebook/items/{ItemId}/resubmit?studentId={StudentId}", Json(Resubmit));
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        text = await response.Content.ReadAsStringAsync();
        text.Should().Contain("VOCAB_NOTEBOOK_ITEM_NOT_REJECTED").And.Contain("这个词已不需要重新提交，请刷新").And.NotContain("private upstream body");
    }

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];

    private static MultipartFormDataContent Photo(byte[] bytes, string type, string name = "file")
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(type);
        return new MultipartFormDataContent { { file, name, "photo.jpg" } };
    }

    [Fact]
    public async Task PhotoImportIsVerifiedThenForwardedAsOneFilePartAsync()
    {
        using var factory = new VocabularyFactory();
        factory.Handler.Data = new JsonObject { ["candidates"] = new JsonArray() };
        using var client = Client(factory);

        (await client.PostAsync($"/api/vocabulary/notebook/photo?studentId={OtherId}", Photo(Jpeg, "image/jpeg"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PostAsync($"/api/vocabulary/notebook/photo?studentId={StudentId}", Photo(Jpeg, "image/gif"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/vocabulary/notebook/photo?studentId={StudentId}", Photo(Jpeg, "image/jpeg", "image"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/vocabulary/notebook/photo?studentId={StudentId}", Photo([], "image/jpeg"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/vocabulary/notebook/photo?studentId={StudentId}", Json("{}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().BeEmpty();

        var response = await client.PostAsync($"/api/vocabulary/notebook/photo?studentId={StudentId}", Photo(Jpeg, "image/jpeg"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("\"candidates\":[]");
        factory.Handler.Requests.Select(request => request.Path).Should().Equal($"/api/vocabulary/students/{StudentId}/notebook/photo");
        factory.Handler.Requests.Should().OnlyContain(request => !request.HasCredentials);
        factory.Handler.Multipart.Single().Should().Contain("name=file").And.Contain("Content-Type: image/jpeg");
    }

    [Theory]
    [InlineData(503, "VOCAB_PHOTO_IMPORT_UNAVAILABLE", "拍照导入暂时不可用")]
    [InlineData(400, "VOCAB_PHOTO_INVALID", "JPG 或 PNG")]
    public async Task PhotoImportErrorsKeepTheirCodesAsync(int status, string code, string message)
    {
        using var factory = new VocabularyFactory();
        factory.Handler.Status = status;
        factory.Handler.Code = code;
        using var client = Client(factory);

        var response = await client.PostAsync($"/api/vocabulary/notebook/photo?studentId={StudentId}", Photo(Jpeg, "image/jpeg"));

        ((int)response.StatusCode).Should().Be(status);
        (await response.Content.ReadAsStringAsync()).Should().Contain(code).And.Contain(message).And.NotContain("private upstream body");
    }

    [Fact]
    public async Task AcceptedPhotoAndConfirmedRowsSurviveTheCallingClientAsync()
    {
        using var factory = new VocabularyFactory();
        factory.Handler.RoutedData["/photo"] = JsonNode.Parse("""
            {"candidates":[{"word":"apple","meanings":[{"word":"apple","meaningId":"fruit","meaning":"苹果"}]},{"word":"pear","meanings":[]}]}
            """);
        var releasePreview = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseAdds = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecond = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var adds = 0;
        factory.Handler.BeforeReply = (request, ct) =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/photo")) return releasePreview.Task.WaitAsync(ct);
            if (Interlocked.Increment(ref adds) == 1) return releaseAdds.Task.WaitAsync(ct);
            secondStarted.SetResult();
            return releaseSecond.Task.WaitAsync(ct);
        };
        const string route = "/api/vocabulary/notebook/photo";
        string id;
        DateTimeOffset startedAt;
        using (var upload = Client(factory))
        using (var disconnect = new CancellationTokenSource())
        {
            using var response = await upload.PutAsync($"{route}?studentId={StudentId}", Photo(Jpeg, "image/jpeg"), disconnect.Token);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var accepted = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!;
            accepted["state"]!.GetValue<string>().Should().Be("recognizing");
            startedAt = accepted["startedAt"]!.GetValue<DateTimeOffset>();
            id = accepted["id"]!.GetValue<string>();
            disconnect.Cancel();
        }

        using var returned = Client(factory);
        using var anotherAccount = Client(factory, account: "other-account");
        (await GetPhotoAsync(anotherAccount, route)).Should().BeNull();
        (await anotherAccount.DeleteAsync($"{route}/{id}?studentId={StudentId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await returned.GetAsync($"{route}?studentId={OtherId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using (var duplicate = await returned.PutAsync($"{route}?studentId={StudentId}", Photo(Jpeg, "image/jpeg")))
            JsonNode.Parse(await duplicate.Content.ReadAsStringAsync())!["data"]!["id"]!.GetValue<string>().Should().Be(id);
        releasePreview.SetResult();
        var preview = await WaitForPhotoAsync(returned, route, "ready");
        preview["startedAt"]!.GetValue<DateTimeOffset>().Should().Be(startedAt);
        preview["candidates"]!.AsArray().Should().HaveCount(2);
        factory.Handler.Requests.Should().ContainSingle();

        var confirmationRoute = $"{route}/{id}/confirm?studentId={StudentId}";
        (await returned.PostAsync(confirmationRoute, Json("""
            {"rows":[{"key":0,"word":"apple","meaning":"苹果"}]}
            """))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await returned.PostAsync(confirmationRoute, Json("""
            {"version":0,"rows":[{"word":"apple","meaning":"苹果"}]}
            """))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Handler.Requests.Should().ContainSingle();
        const string body = """
            {"version":0,"rows":[{"key":0,"word":"apple","meaningId":"fruit"},{"key":1,"word":"pear","meaning":"梨"}]}
            """;
        (await anotherAccount.PostAsync(confirmationRoute, Json(body))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        using (var confirm = Client(factory))
        using (var disconnect = new CancellationTokenSource())
        {
            using var response = await confirm.PostAsync(confirmationRoute, Json(body), disconnect.Token);
            var adding = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!;
            adding["state"]!.GetValue<string>().Should().Be("adding");
            adding["processed"]!.GetValue<int>().Should().Be(0);
            adding["total"]!.GetValue<int>().Should().Be(2);
            disconnect.Cancel();
        }
        (await returned.PostAsync(confirmationRoute, Json(body))).StatusCode.Should().Be(HttpStatusCode.OK);
        releaseAdds.SetResult();
        try
        {
            await secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var inProgress = await GetPhotoAsync(returned, route);
            inProgress!["processed"]!.GetValue<int>().Should().Be(1);
        }
        finally { releaseSecond.SetResult(); }
        var completed = await WaitForPhotoAsync(returned, route, "ready");
        completed["added"]!.GetValue<int>().Should().Be(2);
        completed["candidates"]!.AsArray().Should().BeEmpty();
        var saved = completed["addedWords"]!.AsArray();
        saved.Select(word => (string?)word!["meaning"]).Should().Equal("苹果", "梨");
        (await returned.PostAsync(confirmationRoute, Json(body))).StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Handler.Requests.Select(request => request.Path).Should().Equal(
            $"/api/vocabulary/students/{StudentId}/notebook/photo",
            $"/api/vocabulary/students/{StudentId}/notebook/items",
            $"/api/vocabulary/students/{StudentId}/notebook/items");
        factory.Handler.Requests.Skip(1).Should().OnlyContain(request => request.Body!["actor"]!["type"]!.GetValue<string>() == "student");
    }

    [Fact]
    public async Task PhotoListKeepsConcurrentImportsIndependentAndScopedAsync()
    {
        using var factory = new VocabularyFactory();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        factory.Handler.BeforeReply = (_, token) => release.Task.WaitAsync(token);
        factory.Handler.RoutedData["/photo"] = JsonNode.Parse("""{"candidates":[]}""");
        using var client = Client(factory);
        using var other = Client(factory, account: "second-account");
        const string route = "/api/vocabulary/notebook/photo";
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        string PathFor(Guid id) => $"{route}?studentId={StudentId}&importId={id}";
        try
        {
            foreach (var id in new[] { a, b, a })
            {
                using var put = await client.PutAsync(PathFor(id), Photo(Jpeg, "image/jpeg"));
                put.EnsureSuccessStatusCode();
                JsonNode.Parse(await put.Content.ReadAsStringAsync())!["data"]!["id"]!.GetValue<Guid>().Should().Be(id);
            }
            var active = (await GetPhotoAsync(client, route + "/tasks"))!["items"]!.AsArray();
            active.Select(row => row!["id"]!.GetValue<Guid>()).Should().BeEquivalentTo(new[] { a, b });
            active.Should().OnlyContain(row => row!["state"]!.GetValue<string>() == "recognizing");
            (await GetPhotoAsync(other, route + "/tasks"))!["items"]!.AsArray().Should().BeEmpty();
            (await other.GetAsync(PathFor(a))).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await client.DeleteAsync($"{route}/{a}?studentId={StudentId}")).EnsureSuccessStatusCode();
            var after = (await GetPhotoAsync(client, route + "/tasks"))!["items"]!.AsArray();
            after.Should().ContainSingle();
            (await client.GetAsync(PathFor(a))).StatusCode.Should().Be(HttpStatusCode.Gone);
            after.Single(row => row!["id"]!.GetValue<Guid>() == b)!["state"]!.GetValue<string>().Should().Be("recognizing");
        }
        finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task OnlyTheLastSuccessfullyHandledRowRemovesANamedImportAsync()
    {
        using var factory = new VocabularyFactory();
        factory.Handler.RoutedData["/photo"] = JsonNode.Parse("""{"candidates":[{"word":"apple","meanings":[]},{"word":"pear","meanings":[]}]}""");
        using var client = Client(factory);
        var id = Guid.NewGuid();
        const string photo = "/api/vocabulary/notebook/photo";
        var path = $"{photo}?studentId={StudentId}&importId={id}";
        var confirm = $"{photo}/{id}/confirm?studentId={StudentId}";
        async Task WaitForAsync(Func<JsonNode, bool> expected)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (true)
            {
                var rows = (await GetPhotoAsync(client, photo + "/tasks"))!["items"]!;
                if (expected(rows)) return;
                await Task.Delay(15, timeout.Token);
            }
        }
        Task<HttpResponseMessage> AddAsync(int version, int key, string word) =>
            client.PostAsync(confirm, Json($$"""{"version":{{version}},"rows":[{"key":{{key}},"word":"{{word}}","meaning":"fruit"}]}"""));

        (await client.PutAsync(path, Photo(Jpeg, "image/jpeg"))).EnsureSuccessStatusCode();
        await WaitForAsync(rows => rows[0]?["remaining"]?.GetValue<int>() == 2);
        (await AddAsync(0, 0, "apple")).EnsureSuccessStatusCode();
        await WaitForAsync(rows => rows[0]?["remaining"]?.GetValue<int>() == 1);
        factory.Handler.Failure = "network";
        (await AddAsync(1, 1, "pear")).EnsureSuccessStatusCode();
        await WaitForAsync(rows => rows[0]?["failed"]?.GetValue<int>() == 1);
        var partial = JsonNode.Parse(await client.GetStringAsync(path))!["data"]!;
        var saved = partial["addedWords"]!.AsArray().Should().ContainSingle().Which!;
        ((int)saved["key"]!).Should().Be(0);
        ((string?)saved["word"]).Should().Be("apple");
        ((string?)saved["meaning"]).Should().Be("fruit");
        factory.Handler.Failure = null;
        (await AddAsync(2, 1, "pear")).EnsureSuccessStatusCode();
        await WaitForAsync(rows => rows.AsArray().Count == 0);
        using var removed = await client.GetAsync(path);
        removed.StatusCode.Should().Be(HttpStatusCode.Gone);
        JsonNode.Parse(await removed.Content.ReadAsStringAsync())!["message"]!.GetValue<string>().Should().Contain("2 个词条");
        (await AddAsync(2, 1, "pear")).StatusCode.Should().Be(HttpStatusCode.Gone);
        (await client.PutAsync(path, Photo(Jpeg, "image/jpeg"))).StatusCode.Should().Be(HttpStatusCode.Gone);
        factory.Handler.Requests.Should().HaveCount(4);
    }

    private static async Task<JsonNode?> GetPhotoAsync(HttpClient client, string route)
    {
        using var response = await client.GetAsync($"{route}?studentId={StudentId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"];
    }

    private static async Task<JsonNode> WaitForPhotoAsync(HttpClient client, string route, string state)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            var photo = await GetPhotoAsync(client, route);
            if (photo?["state"]?.GetValue<string>() == state) return photo;
            await Task.Delay(20, timeout.Token);
        }
    }
}
