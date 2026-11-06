using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.AdminConsole.Testing;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

/// <summary>
/// The student sign-in page's motivational line: the anonymous random read, and the pool in the
/// administration console, against a faked Student service.
/// </summary>
public sealed class LoginQuoteTests : IDisposable
{
    private readonly QuoteFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task SignInPage_ReadsOneRandomLine_Anonymously()
    {
        _factory.Student.Respond = _ => Ok(new { text = "把每一次订正，都变成底气" });

        using var response = await _factory.CreateClient().GetAsync("/api/auth/login-quote");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        Assert.Equal("把每一次订正，都变成底气", (await Body(response)).GetProperty("data").GetProperty("text").GetString());
        Assert.Equal("/api/login-quotes/random", _factory.Student.Requests.Single().Path);
    }

    [Fact]
    public async Task SignInPage_KeepsItsDefault_WhenStudentIsDown()
    {
        _factory.Student.Respond = _ => throw new HttpRequestException("down");

        using var response = await _factory.CreateClient().GetAsync("/api/auth/login-quote");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await Body(response)).GetProperty("data").GetProperty("text").ValueKind);
    }

    [Fact]
    public async Task Console_RequiresAnAdministrator()
    {
        using var response = await _factory.CreateClient().GetAsync("/api/console/login-quotes");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task Console_ListsThePool_AndAddsPickedCandidatesAsAi()
    {
        _factory.Student.Respond = r => r.Method == HttpMethod.Get
            ? Ok(new { items = new[] { new { id = Guid.NewGuid(), text = "一个单词，一点进步", enabled = true, source = "manual", createdAt = DateTimeOffset.UtcNow } }, aiConfigured = true })
            : Ok(new { added = Array.Empty<object>(), skipped = 1 });

        using (var list = await Admin(HttpMethod.Get, "/api/console/login-quotes"))
        {
            var data = (await Body(list)).GetProperty("data");
            Assert.True(data.GetProperty("aiConfigured").GetBoolean());
            Assert.Equal("一个单词，一点进步", data.GetProperty("items")[0].GetProperty("text").GetString());
        }

        using var add = await Admin(HttpMethod.Post, "/api/console/login-quotes", new { texts = new[] { " 今天的订正，是明天的底气 " }, source = "ai" });

        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        var body = JsonDocument.Parse(_factory.Student.Requests.Last().Body!).RootElement;
        Assert.Equal("ai", body.GetProperty("source").GetString());
        Assert.Equal("今天的订正，是明天的底气", body.GetProperty("texts")[0].GetString());
    }

    [Theory]
    [InlineData("[]", "manual")]
    [InlineData("[\"好\"]", "manual")]
    [InlineData("[\"一个单词，一点进步\"]", "robot")]
    public async Task Console_ChecksLinesBeforeStudent(string texts, string source)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/console/login-quotes").AsAdmin();
        request.Content = new StringContent($"{{\"texts\":{texts},\"source\":\"{source}\"}}", Encoding.UTF8, "application/json");

        using var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Student.Requests);
    }

    [Fact]
    public async Task Console_Generate_RelaysCandidates_AndExplainsAMissingProvider()
    {
        _factory.Student.Respond = _ => Ok(new { candidates = new[] { "今天的订正，是明天的底气" } });
        using (var ok = await Admin(HttpMethod.Post, "/api/console/login-quotes/generate", new { count = 5, theme = "背单词" }))
        {
            Assert.Equal("今天的订正，是明天的底气", (await Body(ok)).GetProperty("data").GetProperty("candidates")[0].GetString());
            var sent = JsonDocument.Parse(_factory.Student.Requests.Single().Body!).RootElement;
            Assert.Equal((5, "背单词"), (sent.GetProperty("count").GetInt32(), sent.GetProperty("theme").GetString()));
        }

        _factory.Student.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("{\"success\":false,\"errorKind\":\"ai_not_configured\",\"message\":\"ai_not_configured\"}", Encoding.UTF8, "application/json"),
        };
        using var missing = await Admin(HttpMethod.Post, "/api/console/login-quotes/generate", new { count = 5 });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, missing.StatusCode);
        Assert.Equal("ai_not_configured", (await Body(missing)).GetProperty("errorCode").GetString());

        using var tooMany = await Admin(HttpMethod.Post, "/api/console/login-quotes/generate", new { count = 30 });
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);

        // A 503 from anything else (here: listing the pool) is an outage, not missing AI.
        _factory.Student.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        using var list = await Admin(HttpMethod.Get, "/api/console/login-quotes");
        Assert.Equal(HttpStatusCode.BadGateway, list.StatusCode);
        Assert.Equal("upstream_unavailable", (await Body(list)).GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Console_TogglesAndDeletes()
    {
        var id = Guid.NewGuid();
        _factory.Student.Respond = r => r.Method == HttpMethod.Delete
            ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"success\":false,\"message\":\"x\"}", Encoding.UTF8, "application/json") }
            : Ok(null);

        using var off = await Admin(HttpMethod.Put, $"/api/console/login-quotes/{id}", new { enabled = false });
        using var gone = await Admin(HttpMethod.Delete, $"/api/console/login-quotes/{id}");

        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.False(JsonDocument.Parse(_factory.Student.Requests[0].Body!).RootElement.GetProperty("enabled").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    private async Task<HttpResponseMessage> Admin(HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path).AsAdmin();
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _factory.CreateClient().SendAsync(request);
    }

    private static async Task<JsonElement> Body(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static HttpResponseMessage Ok(object? data)
        => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new { success = true, data }), Encoding.UTF8, "application/json") };

    private sealed class QuoteFactory : CustomWebApplicationFactory
    {
        public RecordingHandler Student { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.AddConsoleTestSession();
                services.AddHttpClient<ConsoleStudentClient>().ConfigurePrimaryHttpMessageHandler(() => Student);
            });
        }
    }
}
