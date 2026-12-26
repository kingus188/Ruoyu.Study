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
using Microsoft.EntityFrameworkCore.Infrastructure;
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

namespace TeacherWebApi.Tests;

/// <summary>
/// ADR-0027 教师管理学生生词本：只有管辖该学生的英语教师可访问，写入以 teacher actor 转发。
/// The resubmit route needs word and meaning, forwards only word, partOfSpeech and meaning, and maps the new 409 code.
/// Photo import forwards exactly one JPEG or PNG file part for a managed English student, and refuses anything else first.
/// </summary>
public sealed class VocabularyNotebookBoundaryTests
{
    private static readonly Guid Teacher = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Student = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Other = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid Item = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    [Fact]
    public async Task WordFamilyForwardsTheVerifiedTeacherAsync()
    {
        using var factory = new Factory();
        using var client = factory.Client();
        var route = $"/api/admin/vocabulary/students/{Student}/notebook/word-family";
        (await client.GetAsync($"{route}/sources?actor=student&q=joy&page=2&size=10")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsync($"{route}/items", Json("""
            {"sourceWordKey":"joy","items":[{"relationId":"r1","meaningId":"m1","actor":"private"}],
            "actor":{"type":"student","teacherId":"private"}}
            """))).StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Calls.Should().Equal(
            $"/api/vocabulary/students/{Student}/word-family/sources?actor=teacher&teacherId={Teacher}&page=2&size=10&q=joy",
            $"/api/vocabulary/students/{Student}/word-family/items");
        var sent = factory.Bodies.Should().ContainSingle().Subject!;
        sent["actor"]!["teacherId"]!.GetValue<string>().Should().Be(Teacher.ToString());
        sent["actor"]!["type"]!.GetValue<string>().Should().Be("teacher");
        sent["items"]!.ToJsonString().Should().Be("""[{"relationId":"r1","meaningId":"m1"}]""");
        factory.CredentialSeen.Should().BeFalse();
    }

    [Theory]
    [InlineData("anonymous", 401)]
    [InlineData("non-teacher", 403)]
    [InlineData("no-english", 403)]
    [InlineData("unmanaged", 403)]
    public async Task DeniedTeachersNeverReachStudentAsync(string scenario, int status)
    {
        using var factory = new Factory();
        if (scenario == "non-teacher") factory.Teachers.Setup(d => d.IsTeacherByUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        if (scenario == "no-english") factory.Subjects.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([1]);
        if (scenario == "unmanaged") factory.Students.Setup(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([new StudentInfo { Id = Other.ToString() }]);
        using var client = factory.Client(scenario != "anonymous");
        ((int)(await client.GetAsync($"/api/admin/vocabulary/students/{Student}/notebook")).StatusCode).Should().Be(status);
        ((int)(await client.GetAsync($"/api/admin/vocabulary/students/{Student}/notebook/word-family/sources")).StatusCode).Should().Be(status);
        ((int)(await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items", Json("{\"word\":\"a\",\"meaning\":\"b\"}"))).StatusCode).Should().Be(status);
        ((int)(await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items/{Item}/remove", Json("{}"))).StatusCode).Should().Be(status);
        ((int)(await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items/{Item}/resubmit", Json("{\"word\":\"a\",\"meaning\":\"b\"}"))).StatusCode).Should().Be(status);
        ((int)(await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/photo", Photo(Jpeg, "image/jpeg"))).StatusCode).Should().Be(status);
        ((int)(await client.PutAsync($"/api/admin/vocabulary/students/{Student}/notebook/photo", Photo(Jpeg, "image/jpeg"))).StatusCode).Should().Be(status);
        ((int)(await client.GetAsync($"/api/admin/vocabulary/students/{Student}/notebook/photo")).StatusCode).Should().Be(status);
        ((int)(await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/photo/{Item}/confirm",
            Json("{\"version\":0,\"rows\":[]}"))).StatusCode).Should().Be(status);
        if (scenario != "unmanaged")
            ((int)(await client.GetAsync("/api/admin/vocabulary/notebook/search?keyword=apple")).StatusCode).Should().Be(status);
        factory.Calls.Should().BeEmpty();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"meaning\":\"b\"}")]
    [InlineData("{\"word\":\"a\"}")]
    [InlineData("[]")]
    public async Task InvalidRequestsNeverReachStudentAsync(string body)
    {
        using var factory = new Factory();
        using var client = factory.Client();
        (await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items", Json(body))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetAsync("/api/admin/vocabulary/notebook/search?keyword=")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetAsync("/api/admin/vocabulary/students/garbage/notebook")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items/garbage/remove", Json("{}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items/{Item}/resubmit", Json(body))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items/garbage/resubmit", Json("{\"word\":\"a\",\"meaning\":\"b\"}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/admin/vocabulary/students/garbage/notebook/items/{Item}/resubmit", Json("{\"word\":\"a\",\"meaning\":\"b\"}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Calls.Should().BeEmpty();
    }

    [Theory]
    [InlineData("{\"word\":\"a\",\"meaningId\":\"m1\"}")]
    [InlineData("{\"word\":\"a\",\"meaning\":1}")]
    [InlineData("{\"word\":\"a\",\"meaning\":\"b\",\"WORD\":\"c\"}")]
    public async Task InvalidResubmitsNeverReachStudentAsync(string body)
    {
        using var factory = new Factory();
        using var client = factory.Client();
        (await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items/{Item}/resubmit", Json(body))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task WritesAreForwardedAsTheVerifiedTeacherAsync()
    {
        using var factory = new Factory();
        using var client = factory.Client();
        (await client.GetAsync($"/api/admin/vocabulary/students/{Student}/notebook")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/admin/vocabulary/notebook/search?keyword=Seren")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items",
            Json("{\"word\":\"apple\",\"meaningId\":\"m1\",\"actor\":{\"type\":\"student\"}}"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items/{Item}/remove", Json("{}"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items/{Item}/resubmit",
            Json("{\"word\":\"qwzx\",\"partOfSpeech\":\"n.\",\"meaning\":\"乱码\",\"meaningId\":\"m1\",\"actor\":{\"type\":\"student\"}}"))).StatusCode.Should().Be(HttpStatusCode.OK);

        factory.Calls.Should().Equal(
            $"/api/vocabulary/students/{Student}/notebook",
            "/api/vocabulary/notebook/search?keyword=Seren",
            $"/api/vocabulary/students/{Student}/notebook/items",
            $"/api/vocabulary/students/{Student}/notebook/items/{Item}/remove",
            $"/api/vocabulary/students/{Student}/notebook/items/{Item}/resubmit");
        foreach (var body in factory.Bodies)
        {
            body!["actor"]!["type"]!.GetValue<string>().Should().Be("teacher");
            body["actor"]!["teacherId"]!.GetValue<string>().Should().Be(Teacher.ToString());
        }
        factory.Bodies.Should().HaveCount(3);
        factory.Bodies[2]!.Select(field => field.Key).Should().BeEquivalentTo("word", "partOfSpeech", "meaning", "actor");
        factory.Bodies[2]!["meaning"]!.GetValue<string>().Should().Be("乱码");
        factory.CredentialSeen.Should().BeFalse();
    }

    [Fact]
    public async Task StudentErrorsAreMappedWithoutUpstreamTextAsync()
    {
        using var factory = new Factory
        {
            Reply = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent("{\"success\":false,\"code\":\"VOCAB_NOTEBOOK_ITEM_NOT_FOUND\",\"message\":\"secret\"}")
            })
        };
        using var client = factory.Client();
        var response = await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items/{Item}/remove", Json("{}"));
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_NOTEBOOK_ITEM_NOT_FOUND").And.NotContain("secret");
    }

    [Fact]
    public async Task AWordThatIsNoLongerRejectedIsMappedWithoutUpstreamTextAsync()
    {
        using var factory = new Factory
        {
            Reply = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)
            {
                Content = new StringContent("{\"success\":false,\"code\":\"VOCAB_NOTEBOOK_ITEM_NOT_REJECTED\",\"message\":\"secret\"}")
            })
        };
        using var client = factory.Client();
        var response = await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/items/{Item}/resubmit", Json("{\"word\":\"a\",\"meaning\":\"b\"}"));
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_NOTEBOOK_ITEM_NOT_REJECTED")
            .And.Contain("这个词已不需要重新提交，请刷新").And.NotContain("secret");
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
        using var factory = new Factory();
        using var client = factory.Client();
        var route = $"/api/admin/vocabulary/students/{Student}/notebook/photo";
        (await client.PostAsync(route, Photo(Jpeg, "image/gif"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync(route, Photo(Jpeg, "image/jpeg", "image"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync(route, Photo([], "image/png"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync(route, Json("{}"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsync("/api/admin/vocabulary/students/garbage/notebook/photo", Photo(Jpeg, "image/jpeg"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Calls.Should().BeEmpty();

        (await client.PostAsync(route, Photo(Jpeg, "image/png"))).StatusCode.Should().Be(HttpStatusCode.OK);

        factory.Calls.Should().Equal($"/api/vocabulary/students/{Student}/notebook/photo");
        factory.Multipart.Single().Should().Contain("name=file").And.Contain("Content-Type: image/png");
        factory.CredentialSeen.Should().BeFalse();
    }

    [Fact]
    public async Task PhotoImportUnavailableIsMappedWithoutUpstreamTextAsync()
    {
        using var factory = new Factory
        {
            Reply = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("{\"success\":false,\"code\":\"VOCAB_PHOTO_IMPORT_UNAVAILABLE\",\"message\":\"secret\"}")
            })
        };
        using var client = factory.Client();
        var response = await client.PostAsync($"/api/admin/vocabulary/students/{Student}/notebook/photo", Photo(Jpeg, "image/jpeg"));
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VOCAB_PHOTO_IMPORT_UNAVAILABLE").And.Contain("拍照导入暂时不可用").And.NotContain("secret");
    }

    [Fact]
    public async Task PhotoConfirmationPreservesTeacherActorAndReturnsFailedRowsAsync()
    {
        using var factory = new Factory
        {
            Reply = (request, _) => Task.FromResult(request.RequestUri!.AbsolutePath.EndsWith("/photo")
                ? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = Json("""
                        {"success":true,"data":{"candidates":[{"word":"apple","meanings":[]}]}}
                        """)
                }
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    Content = Json("""
                        {"success":false,"code":"VOCAB_CATALOG_UNAVAILABLE","message":"secret"}
                        """)
                })
        };
        using var client = factory.Client();
        var route = $"/api/admin/vocabulary/students/{Student}/notebook/photo";
        using var upload = await client.PutAsync(route, Photo(Jpeg, "image/jpeg"));
        upload.StatusCode.Should().Be(HttpStatusCode.OK);
        var preview = await WaitForPreviewAsync(client, route, 0);
        var id = preview["id"]!.GetValue<string>();
        using var confirm = await client.PostAsync($"{route}/{id}/confirm", Json("""
            {"version":0,"rows":[{"key":0,"word":"apple","meaning":"苹果","actor":{"type":"student"}}]}
            """));
        confirm.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await WaitForPreviewAsync(client, route, 1);
        result["failed"]!.GetValue<int>().Should().Be(1);
        result["candidates"]![0]!["error"]!.GetValue<string>().Should().Be("词库暂时不可用，请重试");
        factory.Bodies.Single()!["actor"]!.ToJsonString().Should().Be($$"""{"type":"teacher","teacherId":"{{Teacher}}"}""");
        factory.CredentialSeen.Should().BeFalse();
    }

    [Fact]
    public async Task ExplicitCancellationStopsAnAcceptedPreviewAsync()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var factory = new Factory
        {
            Reply = async (_, token) =>
            {
                entered.TrySetResult();
                try { await Task.Delay(Timeout.Infinite, token); }
                catch (OperationCanceledException) { canceled.TrySetResult(); throw; }
                return new HttpResponseMessage(HttpStatusCode.OK);
            }
        };
        using var client = factory.Client();
        var route = $"/api/admin/vocabulary/students/{Student}/notebook/photo";
        using var upload = await client.PutAsync(route, Photo(Jpeg, "image/jpeg"));
        var id = JsonNode.Parse(await upload.Content.ReadAsStringAsync())!["data"]!["id"]!.GetValue<string>();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        (await client.DeleteAsync($"{route}/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        JsonNode.Parse(await client.GetStringAsync(route))!["data"].Should().BeNull();
    }

    private static async Task<JsonNode> WaitForPreviewAsync(HttpClient client, string route, int version)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            var photo = JsonNode.Parse(await client.GetStringAsync(route, timeout.Token))!["data"];
            if (photo?["state"]?.GetValue<string>() == "ready" && photo["version"]?.GetValue<int>() == version) return photo;
            await Task.Delay(20, timeout.Token);
        }
    }

    private sealed class Factory : WebApplicationFactory<Program>
    {
        public Mock<TeacherDbService> Teachers { get; } = new(Mock.Of<IServiceProvider>(), Mock.Of<ILogger<TeacherDbService>>());
        public Mock<ISubjectResolver> Subjects { get; } = new();
        public Mock<IStudentInfoFetcher> Students { get; } = new();
        public List<string> Calls { get; } = [];
        public List<JsonObject?> Bodies { get; } = [];
        public List<string> Multipart { get; } = [];
        public bool CredentialSeen { get; private set; }
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Reply { get; set; } = (_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"success\":true,\"data\":{\"items\":[]}}") });

        public Factory()
        {
            Teachers.Setup(d => d.IsTeacherByUserIdAsync(Teacher.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
            Subjects.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([3]);
            Students.Setup(s => s.FetchAsync(Teacher.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync([new StudentInfo { Id = Student.ToString(), Name = "Fixture" }]);
        }

        public HttpClient Client(bool loggedIn = true)
        {
            var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            if (loggedIn) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", Teacher.ToString())])));
            return client;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            var database = "vocabulary-notebook-" + Guid.NewGuid();
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<TeacherDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TeacherDbContext>>(); services.AddDbContext<TeacherDbContext>(o => o.UseInMemoryDatabase(database));
                services.RemoveAll<TeacherDbService>(); services.AddSingleton(Teachers.Object);
                services.RemoveAll<ISubjectResolver>(); services.AddSingleton(Subjects.Object);
                services.RemoveAll<IStudentInfoFetcher>(); services.AddSingleton(Students.Object);
                services.AddHttpClient<VocabularyNotebookProxyService>().ConfigurePrimaryHttpMessageHandler(() => new Handler(this));
                services.AddHttpClient(VocabularyNotebookProxyService.PhotoClientName).ConfigurePrimaryHttpMessageHandler(() => new Handler(this));
                services.AddAuthentication(BoundaryTestAuthHandler.AuthenticationScheme).AddScheme<AuthenticationSchemeOptions, BoundaryTestAuthHandler>(BoundaryTestAuthHandler.AuthenticationScheme, null);
            });
        }

        private sealed class Handler(Factory factory) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                factory.Calls.Add(request.RequestUri!.PathAndQuery);
                if (request.Content?.Headers.ContentType?.MediaType == "multipart/form-data") factory.Multipart.Add(await request.Content.ReadAsStringAsync(ct));
                else if (request.Content != null) factory.Bodies.Add(JsonNode.Parse(await request.Content.ReadAsStringAsync(ct)) as JsonObject);
                factory.CredentialSeen |= request.Headers.Any(h => h.Key.Contains("Authorization", StringComparison.OrdinalIgnoreCase));
                return await factory.Reply(request, ct);
            }
        }
    }
}
