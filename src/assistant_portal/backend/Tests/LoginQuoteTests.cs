using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.AdminConsole.Testing;
using Ruoyu.Study.LoginQuotes;
using Ruoyu.Study.MistakeBff.HttpClients;
using AssistantWebApi.Database;
using Xunit;

namespace AssistantWebApi.Tests;

/// <summary>
/// The assistant sign-in page's rotation pool (shared Ruoyu.Study.LoginQuotes over this Portal's
/// database): the anonymous read and the console routes under /assistant/api/console.
/// </summary>
public sealed class LoginQuoteTests : IDisposable
{
    private QuoteFactory? _factory;

    public void Dispose() => _factory?.Dispose();

    private QuoteFactory Factory(bool ai = false) => _factory = new QuoteFactory(ai);

    [Fact]
    public async Task SignInPage_ReadsOneEnabledLine_OrNull()
    {
        var f = Factory();
        using (var empty = await f.CreateClient().GetAsync("/api/auth/login-quote"))
        {
            Assert.Equal("no-store", empty.Headers.CacheControl!.ToString());
            Assert.Equal(JsonValueKind.Null, (await Body(empty)).GetProperty("data").GetProperty("text").ValueKind);
        }

        using (await Admin(f, HttpMethod.Post, "/assistant/api/console/login-quotes", new { texts = new[] { "把每一次审核，都变成学生的底气", "认真批阅，就是最好的陪伴" } })) { }
        var items = (await Body(await Admin(f, HttpMethod.Get, "/assistant/api/console/login-quotes"))).GetProperty("data").GetProperty("items");
        using (await Admin(f, HttpMethod.Put, $"/assistant/api/console/login-quotes/{items[0].GetProperty("id").GetGuid()}", new { enabled = false })) { }

        for (var i = 0; i < 5; i++)
        {
            using var read = await f.CreateClient().GetAsync("/api/auth/login-quote");
            Assert.Equal(items[1].GetProperty("text").GetString(), (await Body(read)).GetProperty("data").GetProperty("text").GetString());
        }
    }

    [Fact]
    public async Task Console_AddsSkipsTogglesAndDeletes()
    {
        var f = Factory();

        using (var add = await Admin(f, HttpMethod.Post, "/assistant/api/console/login-quotes", new { texts = new[] { " 认真批阅，​就是最好的陪伴 ", "认真批阅，就是最好的陪伴" }, source = "ai" }))
        {
            var data = (await Body(add)).GetProperty("data");
            Assert.Equal(1, data.GetProperty("added").GetArrayLength());
            Assert.Equal(1, data.GetProperty("skipped").GetInt32());
        }
        using (var again = await Admin(f, HttpMethod.Post, "/assistant/api/console/login-quotes", new { texts = new[] { "认真批阅，就是最好的陪伴" } }))
            Assert.Equal(0, (await Body(again)).GetProperty("data").GetProperty("added").GetArrayLength());

        var list = (await Body(await Admin(f, HttpMethod.Get, "/assistant/api/console/login-quotes"))).GetProperty("data");
        Assert.False(list.GetProperty("aiConfigured").GetBoolean());
        var item = list.GetProperty("items")[0];
        Assert.Equal(("认真批阅，就是最好的陪伴", "ai"), (item.GetProperty("text").GetString(), item.GetProperty("source").GetString()));

        var id = item.GetProperty("id").GetGuid();
        using (var delete = await Admin(f, HttpMethod.Delete, $"/assistant/api/console/login-quotes/{id}")) Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        using (var gone = await Admin(f, HttpMethod.Put, $"/assistant/api/console/login-quotes/{id}", new { enabled = true }))
        {
            Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
            Assert.Equal("not_found", (await Body(gone)).GetProperty("errorCode").GetString());
        }
    }

    [Theory]
    [InlineData("[]", "manual")]
    [InlineData("[\"好\"]", "manual")]
    [InlineData("[\"认真批阅，就是最好的陪伴\"]", "robot")]
    public async Task Console_RejectsBadLines(string texts, string source)
    {
        var f = Factory();
        var request = new HttpRequestMessage(HttpMethod.Post, "/assistant/api/console/login-quotes").AsAdmin();
        request.Content = new StringContent($"{{\"texts\":{texts},\"source\":\"{source}\"}}", Encoding.UTF8, "application/json");

        using var response = await f.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", (await Body(response)).GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData("POST", "", "{\"texts\":\"x\"}")]
    [InlineData("POST", "", "not json")]
    [InlineData("PUT", "/00000000-0000-0000-0000-000000000001", "{\"enabled\":\"yes\"}")]
    [InlineData("POST", "/generate", "{\"count\":\"many\"}")]
    public async Task Console_AnswersMalformedBodiesInItsEnvelope(string method, string path, string body)
    {
        var f = Factory();
        var request = new HttpRequestMessage(new HttpMethod(method), "/assistant/api/console/login-quotes" + path).AsAdmin();
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await f.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", (await Body(response)).GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Console_RequiresAnAdministrator()
    {
        var f = Factory();

        using var anonymous = await f.CreateClient().GetAsync("/assistant/api/console/login-quotes");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task Generate_WithoutAProvider_SaysSo()
    {
        var f = Factory();

        using var response = await Admin(f, HttpMethod.Post, "/assistant/api/console/login-quotes/generate", new { count = 5 });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("ai_not_configured", (await Body(response)).GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Generate_AsksForAssistantLines_AndSkipsKnownOnes()
    {
        var f = Factory(ai: true);
        using (await Admin(f, HttpMethod.Post, "/assistant/api/console/login-quotes", new { texts = new[] { "认真批阅，就是最好的陪伴" } })) { }
        f.Ai.Content = "说明[见下]：[\"认真批阅，就是最好的陪伴\", \"每一次审核，都是一次托举\"]";

        using var response = await Admin(f, HttpMethod.Post, "/assistant/api/console/login-quotes/generate", new { count = 5, theme = "期末" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["每一次审核，都是一次托举"], (await Body(response)).GetProperty("data").GetProperty("candidates").EnumerateArray().Select(c => c.GetString()));
        var prompt = JsonDocument.Parse(f.Ai.Body!).RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
        Assert.Contains("学习助教", prompt);
        Assert.Contains("期末", prompt);

        f.Ai.Status = HttpStatusCode.BadRequest;
        using var failed = await Admin(f, HttpMethod.Post, "/assistant/api/console/login-quotes/generate", new { count = 5 });
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
    }

    private static async Task<HttpResponseMessage> Admin(QuoteFactory f, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path).AsAdmin();
        if (body is not null) request.Content = JsonContent.Create(body);
        return await f.CreateClient().SendAsync(request);
    }

    private static async Task<JsonElement> Body(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    internal sealed class FakeAi : HttpMessageHandler
    {
        public string Content { get; set; } = "[]";
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var answer = JsonSerializer.Serialize(new { choices = new[] { new { message = new { role = "assistant", content = Content } } } });
            return new HttpResponseMessage(Status) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class QuoteFactory : WebApplicationFactory<Program>
    {
        public FakeAi Ai { get; } = new();

        private readonly bool _ai;

        public QuoteFactory(bool ai)
        {
            _ai = ai;
            Environment.SetEnvironmentVariable("IdentityService__AppId", "test-app-id");
            Environment.SetEnvironmentVariable("IdentityService__AppSecret", "test-app-secret");
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            if (_ai)
            {
                // Per factory, not process-wide environment variables: test classes run in parallel.
                builder.UseSetting("LoginQuoteAi:ApiKey", "test-key");
                builder.UseSetting("LoginQuoteAi:BaseUrl", "https://ai.example.test/v1");
                builder.UseSetting("LoginQuoteAi:Model", "test-model");
            }
            var databaseName = $"assistant_quotes_{Guid.NewGuid():N}";
            builder.ConfigureTestServices(services =>
            {
                services.AddHttpClient(LoginQuoteServiceCollectionExtensions.AiClientName).ConfigurePrimaryHttpMessageHandler(() => Ai);
                services.RemoveAll(typeof(IStudentHttpClient));
                services.AddSingleton(new Mock<IStudentHttpClient>().Object);
                services.RemoveAll(typeof(IMistakeHttpClient));
                services.AddSingleton(new Mock<IMistakeHttpClient>().Object);
                services.RemoveAll<DbContextOptions<AssistantDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AssistantDbContext>>();
                services.AddDbContext<AssistantDbContext>(options => options.UseInMemoryDatabase(databaseName));
                services.AddConsoleTestSession();
            });
        }
    }
}
