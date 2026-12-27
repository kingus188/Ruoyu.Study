using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using WebApi.Mcp;
using Xunit;

namespace WebApi.Tests;

public sealed partial class McpGatewayTests
{
    private const string SampleRead = "sample_get_mistake";

    private sealed class SampleProvider(SkillPackage.Policy foreign) : IReadProvider, ISkillSource
    {
        private static readonly string Policy = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures/sample.v1.json"));
        public ProviderContract Contract { get; } = new("sample", new Uri("https://sample.invalid/api/mcp"), "Sample:Key", Policy);
        public string Mode = "offline";
        public readonly Guid Item = Guid.NewGuid();
        public readonly List<ProviderAccess> Seen = [];
        public int Calls;
        public int SkillReads;
        public bool Enabled = true;

        public Task<ListToolsResult> DiscoverAsync(ProviderAccess access, CancellationToken ct)
        {
            Seen.Add(access);
            if (Mode == "offline") throw new HttpRequestException("sample-private");
            var descriptor = JsonNode.Parse(Policy)!;
            var operation = descriptor["operations"]![0]!;
            if (Mode == "conflict") operation["permission"] = "mistake_summary";
            if (Mode == "version") descriptor["version"] = 2;
            if (Mode == "write") operation["effect"] = "write";
            return Task.FromResult(new ListToolsResult
            {
                Tools = [new Tool { Name = "get_mistake", Description = "sample-private",
                    InputSchema = operation["inputSchema"].Deserialize<JsonElement>() }],
                Meta = new JsonObject { [ProviderContract.MetadataKey] = descriptor }
            });
        }

        public bool Allows(ProviderAccess access, ProviderContract.Operation operation, IDictionary<string, JsonElement>? args) =>
            Enabled && access.Grant.StudentId == "student-a" && operation.Permission == SampleRead &&
            (args == null || args["id"].GetGuid() == Item);

        public Task<CallToolResult> CallAsync(ProviderAccess access, ProviderContract.Operation operation,
            IDictionary<string, JsonElement> arguments, CancellationToken ct)
        {
            Seen.Add(access);
            Calls++;
            if (Mode == "failure") throw new HttpRequestException("sample-private");
            if (Mode == "withdraw") Enabled = false;
            return Task.FromResult(new CallToolResult { Content = [new TextContentBlock { Text = "sample-private" }] });
        }

        public IReadOnlyList<SkillPackage.Policy> Releases => Mode == "broken-skills"
            ? throw new IOException("sample-private")
            : [foreign, foreign with { Provider = "sample", Required = [SampleRead], Optional = ["mistake_summary"] }];

        public Task<SkillPackage> LoadAsync(ProviderAccess access, SkillPackage.Policy release, CancellationToken ct)
        {
            SkillReads++;
            throw new InvalidOperationException("Foreign package must never reach this source.");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TwoProvidersShareOneSessionWithoutSharingPermissions(bool additionalConsent)
    {
        using var directory = new TempDirectory();
        var store = new McpGrants(TimeProvider.System, directory.Path);
        using var fixture = new CustomWebApplicationFactory
        {
            AllowedStudents = [new StudentInfo { Id = "student-a", Name = "A" }]
        };
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var upstream = new EmendaHandler(true);
        var second = new SampleProvider(upstream.Package.Policy);
        using var factory = fixture.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton(store);
            s.AddSingleton<IReadProvider>(second);
            if (upstream.Package.Policy.Name == "emenda-exercise") s.AddSingleton(upstream.Package.Policy);
            s.AddSingleton(signing.Options);
            s.AddSingleton(_ => new EmendaStudentAssertionSigner(signing.Options));
            s.AddHttpClient(McpAccessMiddleware.ClientName).ConfigurePrimaryHttpMessageHandler(() => upstream);
        }));
        var config = factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        config["MistakeService:ApiKey"] = "fixture-key";
        config["Mcp:ProviderDiscovery"] = config["Mcp:Skills"] = "true";
        using var human = factory.CreateClient();
        using var device = factory.CreateClient();
        Login(human, "owner");
        var pair = await (await device.PostAsync("/api/mcp/device", null)).Content.ReadFromJsonAsync<JsonElement>();
        var code = pair.GetProperty("code").GetString()!;
        var tools = EmendaTools.Names.Append(SampleRead).ToArray();
        // No real provider was approved for onboarding. Public consent must still reject the fixture.
        var denied = await human.PostAsJsonAsync("/api/mcp/approve", new { code, studentId = "student-a", tools });
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        var grant = new McpGrants.Grant(Guid.NewGuid(), "owner", "student-a", null,
            additionalConsent ? tools : EmendaTools.Names.ToArray(), code[^4..]);
        Assert.True(await store.ApproveAsync(code, grant, false, default));
        var issued = await device.PostAsJsonAsync("/api/mcp/token", pair);
        device.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await issued.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString());
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(device.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp
        }, device));
        Assert.Equal("ruoyu", client.ServerInfo.Name);
        static string Text(CallToolResult result) => Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        async Task CheckCatalog(bool sample)
        {
            var catalog = await client.ListToolsAsync();
            var expected = EmendaTools.Names.Concat(SkillDirectory.Fallback.Select(t => t.Name));
            if (sample) expected = expected.Append(SampleRead);
            Assert.Equal(expected.Order(), catalog.Select(t => t.Name).Order());
            Assert.All(catalog, t => Assert.DoesNotContain("sample-private", t.Description ?? ""));
            Assert.Equal("first", Text(await client.CallToolAsync("mistake_summary")));
            var skills = JsonSerializer.Deserialize<JsonElement>(Text(await client.CallToolAsync("list_skills")));
            Assert.Equal(upstream.Package.Policy.Root + "SKILL.md",
                Assert.Single(skills.GetProperty("skills").EnumerateArray()).GetProperty("uri").GetString());
            Assert.Equal(0, second.SkillReads);
        }
        var args = new Dictionary<string, object?> { ["id"] = second.Item };
        async Task Rejected(string name, Dictionary<string, object?> input)
        {
            var result = await client.CallToolAsync(name, input);
            Assert.True(result.IsError);
            Assert.DoesNotContain("sample-private", Text(result));
        }
        foreach (var mode in new[] { "offline", "version", "conflict", "write" })
        {
            second.Mode = mode;
            await CheckCatalog(false);
            await Rejected(SampleRead, args);
        }
        second.Mode = "ok";
        await CheckCatalog(additionalConsent);
        if (!additionalConsent)
        {
            await Rejected(SampleRead, args);
            Assert.Empty(second.Seen);
            return;
        }
        await Rejected(SampleRead, new(args) { ["studentId"] = "student-b" });
        await Rejected(SampleRead, new(args) { ["id"] = Guid.NewGuid() });
        await Rejected("emenda_get_mistake", args);
        Assert.Equal(0, second.Calls);
        Assert.Equal("sample-private", Text(await client.CallToolAsync(SampleRead, args)));
        second.Mode = "broken-skills";
        await CheckCatalog(true);
        second.Mode = "failure";
        await Rejected(SampleRead, args);
        await CheckCatalog(true);
        second.Mode = "withdraw";
        await Rejected(SampleRead, args);
        await CheckCatalog(false);
        await Rejected(SampleRead, args);
        Assert.Equal(3, second.Calls);
        second.Mode = "ok";
        second.Enabled = true;
        await CheckCatalog(true);
        Assert.Equal("sample-private", Text(await client.CallToolAsync(SampleRead, args)));
        Assert.All(second.Seen, observed =>
        {
            Assert.Equal(SampleRead, Assert.Single(observed.Grant.Tools));
            Assert.Equal("student-a", observed.Grant.StudentId);
            Assert.Empty(observed.Grant.DeviceSuffix);
            Assert.Null(observed.Grant.Phone);
            Assert.Null(observed.Exams);
            Assert.Null(observed.RecheckExamAsync);
        });
        fixture.AllowedStudents = [];
        Assert.Equal(HttpStatusCode.Forbidden, (await device.PostAsJsonAsync("/mcp", new { })).StatusCode);
        Assert.Equal(4, second.Calls);
    }
}
