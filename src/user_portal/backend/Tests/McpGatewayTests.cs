using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Moq;
using Moq.Protected;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using WebApi.Mcp;
using Xunit;

namespace WebApi.Tests;

public sealed class McpGatewayTests
{
    private static void Login(HttpClient http, string owner)
    {
        var jwt = new JwtSecurityToken(claims: [new Claim("sub", owner)], expires: DateTime.UtcNow.AddHours(1));
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task DeviceConsentIsSingleUseScopedAndRevocableAsync(bool teacherWithoutStudentAccess, bool discovery)
    {
        using var directory = new TempDirectory();
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = "student-a", Name = "Learner A" }] };
        if (teacherWithoutStudentAccess)
        {
            fixture.MockTeacherHandler.Protected()
                .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
                .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK)
                    { Content = JsonContent.Create(new { isTeacher = true, studentPortalEnabled = false }) });
        }
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var upstream = new EmendaHandler(discovery);
        bool skills = discovery && !teacherWithoutStudentAccess;
        using var factory = fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(new McpGrants(TimeProvider.System, directory.Path));
            services.AddSingleton(signing.Options);
            if (skills && upstream.Package.Policy.Name == "emenda-exercise") services.AddSingleton(upstream.Package.Policy);
            services.AddSingleton(_ => new EmendaStudentAssertionSigner(signing.Options));
            services.AddHttpClient(McpAccessMiddleware.ClientName).ConfigurePrimaryHttpMessageHandler(() => upstream);
        }));
        factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["MistakeService:ApiKey"] = "fixture-key";
        factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["Mcp:ProviderDiscovery"] = discovery.ToString();
        factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["Mcp:Skills"] = skills.ToString();
        using var human = factory.CreateClient();
        using var agent = factory.CreateClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        using var anonymous = await agent.PostAsJsonAsync("/mcp", new { }, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.True(anonymous.Headers.CacheControl?.NoStore);
        using var started = await agent.PostAsync("/api/mcp/device", null, ct);
        var pair = await started.Content.ReadFromJsonAsync<JsonElement>(ct);
        var code = pair.GetProperty("code").GetString();
        var device = pair.GetProperty("device").GetString();
        Task<HttpResponseMessage> RedeemAsync() => agent.PostAsJsonAsync("/api/mcp/token", new { code, device }, ct);
        Assert.Equal(HttpStatusCode.Accepted, (await RedeemAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await human.GetAsync("/api/mcp/students", ct)).StatusCode);
        Login(human, "owner");
        if (teacherWithoutStudentAccess)
        {
            using var homework = await human.GetAsync("/api/homework?studentId=student-a", ct);
            Assert.Equal(HttpStatusCode.Forbidden, homework.StatusCode);
            var profile = await human.GetFromJsonAsync<JsonElement>("/api/auth/me", ct);
            Assert.Empty(profile.GetProperty("students").EnumerateArray());
        }
        using var choices = await human.GetAsync("/api/mcp/students", ct);
        Assert.True(choices.Headers.CacheControl?.NoStore);
        var linked = Assert.Single((await choices.Content.ReadFromJsonAsync<JsonElement>(ct)).EnumerateArray());
        Assert.Equal("student-a", linked.GetProperty("id").GetString());
        Assert.Equal("Learner A", linked.GetProperty("name").GetString());
        Assert.Equal(2, linked.EnumerateObject().Count());
        Assert.Equal("owner", Assert.Single(fixture.FetcherRequestedAccountIds));
        var tools = new[] { "mistake_summary", "get_mistake_image" };
        Task<HttpResponseMessage> ApproveAsync(string studentId) => human.PostAsJsonAsync("/api/mcp/approve", new { code, studentId, tools }, ct);
        Assert.Equal(HttpStatusCode.Forbidden, (await ApproveAsync("student-b")).StatusCode);
        using var approval = await ApproveAsync("student-a");
        var id = (await approval.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await ApproveAsync("student-a")).StatusCode);
        using var issued = await RedeemAsync();
        var token = (await issued.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("token").GetString();
        Assert.Equal(HttpStatusCode.Unauthorized, (await RedeemAsync()).StatusCode);
        var restored = new McpGrants(new FutureClock(), directory.Path);
        Assert.Equal(id, (await restored.FindAsync(token!, ct))?.Id);
        Assert.DoesNotContain(token!, await File.ReadAllTextAsync(Path.Combine(directory.Path, "grants.json"), ct));
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        agent.DefaultRequestHeaders.Add("Origin", "https://browser.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync("/mcp", new { }, ct)).StatusCode);
        agent.DefaultRequestHeaders.Remove("Origin");
        var options = new HttpClientTransportOptions
        {
            Endpoint = new Uri(agent.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp
        };
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(options, agent), cancellationToken: ct);
        Assert.Equal("ruoyu", client.ServerInfo.Name);
        var listed = await client.ListToolsAsync(cancellationToken: ct);
        var expected = skills ? tools.Concat(SkillDirectory.Fallback.Select(t => t.Name)) : tools;
        Assert.Equal(expected.Order(), listed.Select(t => t.Name).Order());
        Assert.All(listed, tool => Assert.DoesNotContain("studentId", tool.JsonSchema.ToString()));
        if (skills) await upstream.Package.CompareAsync(agent, client, ct);
        var requests = upstream.Requests;
        Assert.Equal(discovery, requests > 0);
        Assert.True((await client.CallToolAsync("list_mistakes", cancellationToken: ct)).IsError);
        if (discovery)
        {
            var injected = new Dictionary<string, object?> { ["studentId"] = "student-b" };
            Assert.True((await client.CallToolAsync("mistake_summary", injected, cancellationToken: ct)).IsError);
            Assert.True((await client.CallToolAsync("emenda_mistake_summary", cancellationToken: ct)).IsError);
        }
        Assert.Equal(requests, upstream.Requests);
        var summary = await client.CallToolAsync("mistake_summary", cancellationToken: ct);
        Assert.Equal("first", Assert.IsType<TextContentBlock>(Assert.Single(summary.Content)).Text);
        var item = Guid.NewGuid();
        var image = await client.CallToolAsync("get_mistake_image", new Dictionary<string, object?> { ["id"] = item, ["index"] = 2 }, cancellationToken: ct);
        Assert.IsType<ImageContentBlock>(Assert.Single(image.Content));
        Assert.Equal(item, upstream.ImageId);
        using var reconnect = await agent.PostAsync("/api/mcp/device", null, ct);
        var second = await reconnect.Content.ReadFromJsonAsync<JsonElement>(ct);
        code = second.GetProperty("code").GetString();
        device = second.GetProperty("device").GetString();
        var replacement = new { code, studentId = "student-a", tools, replaceGrantId = id };
        Login(human, "other");
        Assert.Equal(HttpStatusCode.Conflict, (await human.PostAsJsonAsync("/api/mcp/approve", replacement, ct)).StatusCode);
        Login(human, "owner");
        Assert.Equal(HttpStatusCode.OK, (await human.PostAsJsonAsync("/api/mcp/approve", replacement, ct)).StatusCode);
        using var reissued = await RedeemAsync();
        var result = await reissued.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(id, result.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Unauthorized, (await agent.PostAsJsonAsync("/mcp", new { }, ct)).StatusCode);
        token = result.GetProperty("token").GetString();
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        fixture.AllowedStudents = [];
        var remaining = await human.GetFromJsonAsync<JsonElement>("/api/mcp/students", ct);
        Assert.Empty(remaining.EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync("/mcp", new { }, ct)).StatusCode);
        fixture.StudentFetcherException = new HttpRequestException("Mapping service unavailable");
        using var unavailable = await human.GetAsync("/api/mcp/students", ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        var path = "/api/mcp/grants/" + id;
        Login(human, "other");
        Assert.Equal(HttpStatusCode.NotFound, (await human.DeleteAsync(path, ct)).StatusCode);
        Login(human, "owner");
        var listing = await human.GetStringAsync("/api/mcp/grants", ct);
        Assert.Contains(id.ToString(), listing);
        Assert.DoesNotContain(token!, listing);
        Assert.Equal(HttpStatusCode.NoContent, (await human.DeleteAsync(path, ct)).StatusCode);
        Assert.Null(await new McpGrants(TimeProvider.System, directory.Path).FindAsync(token!, ct));
        Assert.Equal(HttpStatusCode.Unauthorized, (await agent.PostAsJsonAsync("/mcp", new { }, ct)).StatusCode);
    }

    private sealed class FutureClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow.AddYears(10);
    }

    private sealed class TempDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory().FullName;
        public void Dispose() => Directory.Delete(Path, true);
    }

    private sealed class EmendaHandler(bool discovery) : HttpMessageHandler
    {
        public SkillFixture Package { get; } = new();
        public int Requests;
        public Guid ImageId { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Requests);
            Assert.Equal("https://emenda.test/api/mcp", request.RequestUri?.AbsoluteUri);
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("Cookie"));
            Assert.True(request.Headers.Contains("X-Emenda-Api-Key"));
            var assertion = new JwtSecurityTokenHandler().ReadJwtToken(request.Headers.GetValues("X-Emenda-Student-Assertion").Single());
            Assert.Equal("student-a", assertion.Subject);
            var operation = discovery ? request.Headers.GetValues("X-Emenda-Mcp-Operation").Single() : null;
            Assert.Equal(discovery ? "mcp-read:" + operation : "mcp-read", assertion.Payload["purpose"]);
            Assert.Equal("/api/mcp", assertion.Payload["route"]);
            if (request.Method != HttpMethod.Post) return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
            var rpc = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
            if (!rpc.TryGetProperty("id", out var id)) return new HttpResponseMessage(HttpStatusCode.Accepted);
            rpc.TryGetProperty("params", out var parameters);
            object result;
            if (rpc.GetProperty("method").GetString() == "initialize")
            {
                result = new { protocolVersion = parameters.GetProperty("protocolVersion"), capabilities = new { tools = new { }, resources = new { } },
                    serverInfo = new { name = "test-emenda", version = "1" } };
            }
            else if (rpc.GetProperty("method").GetString() == "resources/list")
            {
                Assert.Equal("resources/list", operation);
                result = Package.Resources();
            }
            else if (rpc.GetProperty("method").GetString() == "resources/read")
            {
                Assert.Equal("resources/read", operation);
                result = Package.Read(parameters.GetProperty("uri").GetString()!);
            }
            else if (rpc.GetProperty("method").GetString() == "tools/list")
            {
                Assert.Equal("tools/list", operation);
                var descriptor = JsonSerializer.Deserialize<JsonElement>(
                    await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures/emenda.v1.json"), ct));
                result = new
                {
                    tools = descriptor.GetProperty("operations").EnumerateArray().Select(o =>
                        new { name = o.GetProperty("name"), inputSchema = o.GetProperty("inputSchema") }).ToArray(),
                    _meta = new Dictionary<string, JsonElement> { [ProviderContract.MetadataKey] = descriptor }
                };
            }
            else
            {
                Assert.Equal("tools/call", rpc.GetProperty("method").GetString());
                var name = parameters.GetProperty("name").GetString();
                if (discovery) Assert.Equal(name, operation);
                if (name == "get_mistake_image")
                {
                    var args = parameters.GetProperty("arguments");
                    ImageId = args.GetProperty("id").GetGuid();
                    Assert.Equal(2, args.GetProperty("index").GetInt32());
                    result = new { content = new[] { new { type = "image", data = "AQID", mimeType = "image/png" } } };
                }
                else
                {
                    Assert.Equal("mistake_summary", name);
                    result = new { content = new[] { new { type = "text", text = "first" } } };
                }
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { jsonrpc = "2.0", id, result }) };
        }
    }
}
