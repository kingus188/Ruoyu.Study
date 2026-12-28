using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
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

public sealed partial class McpGatewayTests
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
        var paths = new ConcurrentBag<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, current) =>
        {
            if (instrument.Meter.Name == "Ruoyu.Study.Mcp" && instrument.Name == "ruoyu.mcp.compatibility")
                current.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
            paths.Add(value == 1 && tags.Length == 1 && tags[0].Key == "path" ? (string)tags[0].Value! : "invalid"));
        listener.Start();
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
        if (skills)
        {
            var unsupported = await SkillFixture.NativeAsync(agent, "server/discover", null, ct, version: "2099-01-01");
            Assert.Equal(-32022, unsupported.GetProperty("error").GetProperty("code").GetInt32());
            await upstream.Package.CompareAsync(agent, client, ct);
            Assert.Contains("UnsupportedVersion", paths);
            Assert.Contains("Native", paths);
            Assert.Contains("SkillTool", paths);
        }
        Assert.Contains(discovery ? "GatewayList" : "LegacyList", paths);
        Assert.All(paths, value => Assert.Contains(value, Enum.GetNames<ProviderRouter.ClientPath>()));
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExamGrantsRequireSeparateConsentAndCurrentSubjectForEveryPartAsync(bool rehearseRollback)
    {
        using var directory = new TempDirectory();
        var owner = Guid.NewGuid();
        var learner = Guid.NewGuid();
        var exam = Guid.NewGuid();
        int[] subjects = [];
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = learner.ToString(), Name = "Learner" }] };
        fixture.MockTeacherHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK)
                { Content = JsonContent.Create(new { isTeacher = true, studentPortalEnabled = false, subjects }) });
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var upstream = new EmendaHandler(true) { Student = learner.ToString(), Actor = owner };
        var exams = new Mock<IEmendaHttpClient>();
        var current = 2;
        exams.Setup(c => c.CollectionAsync(learner, HttpMethod.Get, $"exams/{exam}", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new EmendaCollectionResponse(JsonSerializer.SerializeToUtf8Bytes(
                new { data = new { id = exam, subject = current } }), "application/json"));
        using var factory = fixture.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton(new McpGrants(TimeProvider.System, directory.Path));
            s.AddSingleton(signing.Options);
            s.AddSingleton(exams.Object);
            s.AddSingleton(_ => new EmendaStudentAssertionSigner(signing.Options));
            s.AddHttpClient(McpAccessMiddleware.ClientName).ConfigurePrimaryHttpMessageHandler(() => upstream);
        }));
        var config = factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        config["MistakeService:ApiKey"] = "fixture-key";
        config["Mcp:ProviderDiscovery"] = "true";
        config["Mcp:ExamOperations"] = "true";
        using var human = factory.CreateClient();
        using var agent = factory.CreateClient();
        Login(human, owner.ToString());
        using var started = await agent.PostAsync("/api/mcp/device", null);
        var pair = await started.Content.ReadFromJsonAsync<JsonElement>();
        const string tool = "emenda_save_exam_report";
        const string legacy = "mistake_summary";
        string[] tools = rehearseRollback ? [tool, legacy] : [tool];
        var approval = new { code = pair.GetProperty("code"), studentId = learner, tools };
        Assert.Equal(HttpStatusCode.Forbidden, (await human.PostAsJsonAsync("/api/mcp/approve", approval)).StatusCode);
        subjects = [2];
        if (rehearseRollback)
        {
            config["Mcp:ExamOperations"] = "false";
            var before = await human.GetFromJsonAsync<JsonElement>("/api/mcp/grants");
            Assert.Empty(before.GetProperty("examOperations").EnumerateArray());
            config["Mcp:ExamOperations"] = "true";
        }
        var choices = await human.GetFromJsonAsync<JsonElement>("/api/mcp/grants");
        Assert.Contains(choices.GetProperty("examOperations").EnumerateArray(),
            op => op.GetProperty("name").ValueEquals(tool) && op.GetProperty("writes").GetBoolean());
        var issued = await human.PostAsJsonAsync("/api/mcp/approve", approval);
        issued.EnsureSuccessStatusCode();
        var grant = (await issued.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var token = await agent.PostAsJsonAsync("/api/mcp/token", pair);
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await token.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString());
        var options = new HttpClientTransportOptions
        {
            Endpoint = new Uri(agent.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp
        };
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(options, agent));
        Assert.Equal(tools.Order(), (await client.ListToolsAsync()).Select(t => t.Name).Order());
        var requestId = Guid.NewGuid();
        ValueTask<CallToolResult> Call(string payload, string name = tool) => client.CallToolAsync(name,
            new Dictionary<string, object?> { ["requestId"] = requestId, ["examId"] = exam, ["payload"] = payload });
        Assert.True((await Call("""{"author":{"actor":"other"}}""")).IsError);
        Assert.True((await Call("""{"studentId":"another"}""")).IsError);
        Assert.True((await Call("{}", "emenda_publish_exam_report")).IsError);
        Assert.Empty(upstream.Delegations);
        const string part = """{"stage":"part","index":1}""";
        Assert.False((await Call(part)).IsError is true);
        Assert.False((await Call(part)).IsError is true);
        Assert.Equal(2, upstream.Delegations.Count);
        Assert.NotEqual(upstream.Delegations[0], upstream.Delegations[1]);
        foreach (var value in upstream.Delegations)
            Assert.StartsWith($"v1.{grant}.{owner}.{exam}.2.{requestId}.", value);
        current = 3;
        Assert.True((await Call(part)).IsError);
        current = 2;
        subjects = [3];
        Assert.True((await Call("""{"stage":"receipt"}""")).IsError);
        subjects = [2];
        upstream.Fail = true;
        Assert.True((await Call(part)).IsError);
        upstream.Fail = false;
        if (rehearseRollback)
        {
            config["Mcp:ExamOperations"] = "false";
            Assert.Equal(legacy, Assert.Single(await client.ListToolsAsync()).Name);
            Assert.True((await Call(part)).IsError);
            Assert.Equal(2, upstream.Delegations.Count);
            Assert.False((await client.CallToolAsync(legacy)).IsError is true);
            config["Mcp:ProviderDiscovery"] = "false";
            upstream.LegacyOnly = true;
            Assert.Equal(legacy, Assert.Single(await client.ListToolsAsync()).Name);
            Assert.Equal("first", Assert.IsType<TextContentBlock>(Assert.Single((await client.CallToolAsync(legacy)).Content)).Text);
            Assert.Equal(2, upstream.Delegations.Count);
            Assert.Equal(HttpStatusCode.NoContent, (await human.DeleteAsync($"/api/mcp/grants/{grant}")).StatusCode);
            return;
        }
        upstream.AfterCall = () => current = 3;
        Assert.True((await Call(part)).IsError);
        current = 2;
        upstream.AfterCall = () => subjects = [];
        Assert.True((await Call(part)).IsError);
        Assert.Empty(await client.ListToolsAsync());
        Assert.Equal(4, upstream.Delegations.Count);
        Assert.Equal(HttpStatusCode.NoContent, (await human.DeleteAsync($"/api/mcp/grants/{grant}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await agent.PostAsJsonAsync("/mcp", new { })).StatusCode);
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
        public bool LegacyOnly { get; set; } = !discovery;
        public string Student { get; init; } = "student-a";
        public Guid? Actor { get; init; }
        public List<string> Delegations { get; } = [];
        public Action? AfterCall { get; set; }
        public bool Fail { get; set; }
        public SkillFixture Package { get; } = new();
        public ExamScenario? Paper { get; set; }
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
            Assert.Equal(Student, assertion.Subject);
            var operation = LegacyOnly ? null : request.Headers.GetValues("X-Emenda-Mcp-Operation").Single();
            var delegation = request.Headers.TryGetValues("X-Emenda-Mcp-Delegation", out var values) ? values.Single() : null;
            Assert.Equal(delegation != null ? $"mcp-exam:{operation}:{delegation}" :
                LegacyOnly ? "mcp-read" : "mcp-read:" + operation, assertion.Payload["purpose"]);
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
                result = Paper?.Resources() ?? Package.Resources();
            }
            else if (rpc.GetProperty("method").GetString() == "resources/read")
            {
                Assert.Equal("resources/read", operation);
                var uri = parameters.GetProperty("uri").GetString()!;
                result = Paper?.Read(uri) ?? Package.Read(uri);
            }
            else if (rpc.GetProperty("method").GetString() == "tools/list")
            {
                Assert.Equal("tools/list", operation);
                var policy = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures/emenda.v1.json"), ct);
                var descriptor = JsonSerializer.Deserialize<JsonElement>(Actor != null ? ExamOperations.AppendPolicy(policy) : policy);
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
                if (!LegacyOnly) Assert.Equal(name, operation);
                if (Paper != null)
                {
                    Assert.NotNull(delegation);
                    var data = Paper.Call(name!, parameters.GetProperty("arguments"));
                    if (data == null) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                    result = new { content = new[] { new { type = "text", text = JsonSerializer.Serialize(new { success = true, data }) } } };
                }
                else if (name == "save_exam_report")
                {
                    if (Fail) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                    Assert.NotNull(delegation);
                    Delegations.Add(delegation);
                    AfterCall?.Invoke();
                    result = new { content = new[] { new { type = "text", text = "accepted" } } };
                }
                else if (name == "get_mistake_image")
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
