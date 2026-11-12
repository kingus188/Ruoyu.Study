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

    private const string Resubmit = "{\"word\":\"qwzx\",\"meaning\":\"乱码\"}";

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
}
