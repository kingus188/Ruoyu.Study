using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;
using Xunit;

namespace WebApi.Tests;

public sealed class AgentQuestionsTests(CustomWebApplicationFactory factory) : TestBase(factory)
{
    [Fact]
    public async Task HistoryAndStreamingRecheckOwnershipAndNeverForwardBrowserContextAsync()
    {
        var upstream = new SyntheticUpstream();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["IdentityService:Authority"] = "https://identity.example",
            ["IdentityService:AppId"] = "source", ["IdentityService:AppSecret"] = "synthetic",
            ["OpenAgent:Router"] = "https://router.example", ["OpenAgent:MeshClientCertificate"] = "true",
            ["OpenAgent:Enabled"] = "true", ["OpenAgent:ScopeSecret"] = new string('s', 32),
            ["OpenAgent:Audience"] = "resource", ["OpenAgent:Role"] = "member",
            ["OpenAgent:Tenant"] = "tenant", ["OpenAgent:AgentId"] = "guide", ["OpenAgent:Accounts:0"] = "*"
        }).Build();
        using var host = Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(sp => new AgentGateway(config, sp.GetRequiredService<IHttpClientFactory>()));
            foreach (string name in new[] { "AgentToken", "AgentRouter" })
                services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => upstream);
        }));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", GenerateJwtToken());
        Factory.AllowedStudents = [new() { Id = "alpha", Grade = 8, Name = "Private" }, new() { Id = "beta", Grade = 7 }];
        const string root = "/api/agent-questions/";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(root + "conversations?studentId=other")).StatusCode);
        Assert.Empty(upstream.Partitions);
        var response = await client.PostAsJsonAsync(root + "chat/stream?studentId=ALPHA", new { message = "Hello" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stream = await response.Content.ReadAsStringAsync();
        Assert.Contains("visible", stream);
        Assert.DoesNotContain("hidden", stream);
        Assert.DoesNotContain("delegated-token", stream);
        Assert.DoesNotContain("Private", upstream.Body);
        Assert.Contains("externalContext", upstream.Body);
        Assert.DoesNotContain("alpha", upstream.Body);
        var forged = await client.PostAsJsonAsync(root + "chat?studentId=alpha", new { message = "Hello", scopeId = "bad" });
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        foreach (string id in new[] { "alpha", "beta" })
        {
            var history = await client.GetStringAsync(root + "conversations?studentId=" + id);
            Assert.DoesNotContain("hidden", history);
        }
        Assert.Equal(upstream.Partitions[0], upstream.Partitions[1]);
        Assert.NotEqual(upstream.Partitions[0], upstream.Partitions[2]);
        Assert.Equal(1, upstream.Exchanges);
        Assert.Equal("attachment", await client.GetStringAsync(root + "files/f1/download?studentId=alpha&conversationId=c1"));
        Factory.AllowedStudents = [];
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(root + "files/f1/download?studentId=alpha")).StatusCode);
        Assert.Equal(4, upstream.Partitions.Count);
    }

    private sealed class GatewayPeer : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (ctx, go) =>
            {
                ctx.Connection.RemoteIpAddress = IPAddress.Parse(ctx.Request.Headers.ContainsKey("TestPeer")
                    ? "192.0.2.1" : "192.0.2.2");
                await go();
            });
            next(app);
        };
    }

    [Fact]
    public async Task ContextProviderRequiresPeerIdentityBrowserSubjectAndRevisionAsync()
    {
        var upstream = new SyntheticUpstream();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["IdentityService:Authority"] = "https://identity.example",
            ["IdentityService:AppId"] = "source", ["IdentityService:AppSecret"] = "synthetic",
            ["OpenAgent:Router"] = "https://router.example", ["OpenAgent:MeshClientCertificate"] = "true",
            ["OpenAgent:Enabled"] = "true", ["OpenAgent:ScopeSecret"] = new string('s', 32),
            ["OpenAgent:Audience"] = "resource", ["OpenAgent:Role"] = "member",
            ["OpenAgent:ContextPeer"] = "192.0.2.1",
            ["OpenAgent:Tenant"] = "tenant", ["OpenAgent:AgentId"] = "guide", ["OpenAgent:Accounts:0"] = "*"
        }).Build();
        using var host = Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter, GatewayPeer>();
            services.AddSingleton(new AgentContextStore(config));
            services.AddSingleton(sp => new AgentGateway(config, sp.GetRequiredService<IHttpClientFactory>()));
            foreach (string name in new[] { "AgentToken", "AgentRouter" })
                services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => upstream);
        }));
        using var portal = host.CreateClient();
        using var chat = host.CreateClient();
        var account = Guid.NewGuid().ToString();
        var marker = "active-" + new string('A', 32);
        portal.DefaultRequestHeaders.Authorization = new("Bearer", GenerateJwtToken(account, clientId: "source"));
        Factory.AllowedStudents = [new() { Id = "alpha", Grade = 8, Name = "First" }, new() { Id = "beta", Grade = 7 }];
        const string root = "/api/agent-questions/";
        var selection = new { studentId = "alpha", prefer = true };
        Assert.Equal(HttpStatusCode.NotFound, (await portal.PostAsJsonAsync(root + "selection", selection)).StatusCode);
        portal.DefaultRequestHeaders.Add("Cookie", "__Host-browser-context=" + marker);
        var response = await portal.PostAsJsonAsync(root + "selection", selection);
        response.EnsureSuccessStatusCode();
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("contextId").GetString();
        await portal.GetStringAsync(root + "conversations?studentId=alpha");
        chat.DefaultRequestHeaders.Add("X-Context-Issuer", "https://identity.example");
        chat.DefaultRequestHeaders.Add("X-Context-Browser", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(marker))));
        chat.DefaultRequestHeaders.Add("X-Context-Subject", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await chat.GetAsync(root + "contexts")).StatusCode);
        chat.DefaultRequestHeaders.Add("TestPeer", "1");
        Assert.Equal(HttpStatusCode.NoContent, (await chat.GetAsync(root + "contexts")).StatusCode);
        chat.DefaultRequestHeaders.Remove("X-Context-Subject");
        chat.DefaultRequestHeaders.Add("X-Context-Subject", account);
        var directory = await chat.GetFromJsonAsync<JsonElement>(root + "contexts");
        Assert.Equal(id, directory.GetProperty("preferred").GetString());
        Assert.DoesNotContain("alpha", directory.ToString());
        var path = root + "contexts/" + id + "/conversations";
        Assert.Equal(HttpStatusCode.Conflict, (await chat.GetAsync(path)).StatusCode);
        chat.DefaultRequestHeaders.Add("X-Context-Revision", directory.GetProperty("items")[0].GetProperty("revision").GetString());
        await chat.GetStringAsync(path);
        Assert.Equal(upstream.Partitions[0], upstream.Partitions[1]);
        Assert.Equal(HttpStatusCode.BadRequest, (await chat.GetAsync(path + "?studentId=beta")).StatusCode);
        var second = directory.GetProperty("items")[1].GetProperty("contextId").GetString();
        (await chat.PostAsync(root + "contexts/" + second + "/activate", null)).EnsureSuccessStatusCode();
        (await portal.PostAsJsonAsync(root + "selection", new { studentId = "alpha", prefer = false })).EnsureSuccessStatusCode();
        Assert.Equal(second, (await chat.GetFromJsonAsync<JsonElement>(root + "contexts")).GetProperty("preferred").GetString());
        Factory.AllowedStudents = [new() { Id = "beta", Grade = 7 }];
        Assert.Equal(HttpStatusCode.Conflict, (await chat.GetAsync(path)).StatusCode);
        (await portal.PostAsync(root + "forget", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Gone, (await chat.GetAsync(path)).StatusCode);
    }

    private sealed class SyntheticUpstream : HttpMessageHandler
    {
        public int Exchanges;
        public readonly List<string> Partitions = [];
        public string Body = "";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.Host == "identity.example")
            {
                Assert.Equal("/oauth2/token", request.RequestUri.AbsolutePath);
                Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
                Assert.Contains("subject_token=", await request.Content!.ReadAsStringAsync(ct));
                Exchanges++;
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "delegated-token",
                    token_type = "Bearer", expires_in = 180, issued_token_type = "urn:ietf:params:oauth:token-type:access_token" }) };
            }
            Assert.Equal("Bearer delegated-token", request.Headers.Authorization?.ToString());
            Partitions.Add(request.Headers.GetValues("X-OpenAgent-Scope-Id").Single());
            var result = new HttpResponseMessage(HttpStatusCode.OK);
            result.Headers.Add("X-OpenAgent-Contract", "1");
            if (request.RequestUri.AbsolutePath.EndsWith("/chat/stream"))
            {
                Body = await request.Content!.ReadAsStringAsync(ct);
                Assert.Equal(Partitions.Last(), JsonDocument.Parse(Body).RootElement.GetProperty("context").GetProperty("scopeId").GetString());
                result.Content = new StringContent("event: reasoning\ndata: {\"content\":\"hidden\"}\n\nevent: content\ndata: {\"content\":\"visible\"}\n\nevent: done\ndata: {}\n\n");
            }
            else if (request.RequestUri.AbsolutePath.EndsWith("/download"))
            {
                Assert.Equal("?conversationId=c1", request.RequestUri.Query);
                result.Content = new StringContent("attachment");
            }
            else
            {
                Assert.Equal("/api/v1/agent/conversations", request.RequestUri.AbsolutePath);
                result.Content = JsonContent.Create(new[] { new { conversationId = "c1", userId = "hidden" } });
            }
            return result;
        }
    }
}
