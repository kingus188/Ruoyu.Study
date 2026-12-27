using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace WebApi.Mcp;

internal sealed class EmendaReadProvider(IHttpClientFactory clients, EmendaServiceOptions options,
    EmendaStudentAssertionSigner signer, IEnumerable<SkillPackage.Policy> releases) : IReadProvider, ISkillSource
{
    public IReadOnlyList<SkillPackage.Policy> Releases { get; } = releases.Where(r => r.Provider == "emenda").ToArray();

    public async Task<SkillPackage> LoadAsync(ProviderAccess access, SkillPackage.Policy release, CancellationToken ct)
    {
        using var http = clients.CreateClient(McpAccessMiddleware.ClientName);
        await using var index = await ConnectAsync(http, access, "resources/list", ct);
        var result = await index.ListResourcesAsync(new ListResourcesRequestParams(), ct);
        var allowed = result.Resources.Select(r => r.Uri).ToHashSet(StringComparer.Ordinal);
        if (result.NextCursor != null || !allowed.Contains(release.Manifest))
            throw new InvalidDataException("Skill package unavailable.");
        await using var reader = await ConnectAsync(http, access, "resources/read", ct);
        return await SkillPackage.LoadAsync(release, async uri =>
        {
            if (!allowed.Contains(uri)) throw new InvalidDataException("Unlisted skill file.");
            var file = await reader.ReadResourceAsync(uri, cancellationToken: ct);
            return file.Contents.Single() is TextResourceContents text && text.Uri == uri
                ? text.Text : throw new InvalidDataException("Unexpected skill response.");
        });
    }

    public ProviderContract Contract { get; } = new("emenda", new Uri(options.BaseUrl.TrimEnd('/') + "/api/mcp"),
        EmendaServiceOptions.SectionName + ":ApiKey", LoadPolicy());

    private static string LoadPolicy()
    {
        using var stream = typeof(EmendaReadProvider).Assembly.GetManifestResourceStream("Ruoyu.Mcp.Emenda.v1")
            ?? throw new InvalidOperationException("Missing Emenda admission policy.");
        using var reader = new StreamReader(stream);
        return ExamOperations.AppendPolicy(reader.ReadToEnd());
    }

    private Task<McpClient> ConnectAsync(HttpClient http, ProviderAccess access, string operation, CancellationToken ct,
        string? delegation = null)
    {
        var headers = new Dictionary<string, string>
        {
            ["X-Emenda-Api-Key"] = options.ApiKey,
            ["X-Emenda-Mcp-Operation"] = operation,
            ["X-Emenda-Student-Assertion"] = delegation == null ? signer.SignMcpRead(access.Grant.StudentId, operation)
                : signer.SignMcpExam(access.Grant.StudentId, operation, delegation)
        };
        if (delegation != null) headers["X-Emenda-Mcp-Delegation"] = delegation;
        var transport = new HttpClientTransportOptions
        {
            Endpoint = Contract.Endpoint,
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = headers
        };
        return McpClient.CreateAsync(new HttpClientTransport(transport, http), cancellationToken: ct);
    }

    public async Task<ListToolsResult> DiscoverAsync(ProviderAccess access, CancellationToken ct)
    {
        using var http = clients.CreateClient(McpAccessMiddleware.ClientName);
        await using var client = await ConnectAsync(http, access, "tools/list", ct);
        var page = await client.ListToolsAsync(new ListToolsRequestParams(), ct);
        var tools = page.Tools.ToList();
        var cursors = new HashSet<string>(StringComparer.Ordinal);
        var meta = page.Meta;
        while (page.NextCursor is { } cursor)
        {
            if (cursor.Length is 0 or > 1024 || !cursors.Add(cursor) || cursors.Count >= 128 || tools.Count >= 128)
                throw new InvalidDataException("Invalid provider pagination.");
            page = await client.ListToolsAsync(new ListToolsRequestParams { Cursor = cursor }, ct);
            if (!System.Text.Json.Nodes.JsonNode.DeepEquals(meta?[ProviderContract.MetadataKey], page.Meta?[ProviderContract.MetadataKey]))
                throw new InvalidDataException("Provider changed during discovery.");
            tools.AddRange(page.Tools);
        }
        return new ListToolsResult { Tools = tools, Meta = meta };
    }

    // These four grants always represent a linked family account, including an owner who
    // also teaches. Emenda enforces item ownership and confirmed status for that learner.
    public bool Allows(ProviderAccess access, ProviderContract.Operation operation, IDictionary<string, JsonElement>? arguments) =>
        EmendaTools.Names.Contains(operation.Name) && operation.Effect == "read" ||
        ExamOperations.Find(operation.Permission) != null && access.RecheckExamAsync != null &&
        ExamOperations.Eligible(access.Membership, access.Grant.Owner);

    public async Task<CallToolResult> CallAsync(ProviderAccess access, ProviderContract.Operation operation,
        IDictionary<string, JsonElement> arguments, CancellationToken ct)
    {
        using var http = clients.CreateClient(McpAccessMiddleware.ClientName);
        var delegation = ExamOperations.Find(operation.Permission) != null ? ExamOperations.Delegation(access, arguments) : null;
        await using var client = await ConnectAsync(http, access, operation.Name, ct, delegation);
        if (delegation != null && !await access.RecheckExamAsync!(access.ExamSubject!.Value, ct))
            throw new InvalidOperationException("Exam delegation revoked.");
        return await client.CallToolAsync(operation.Name,
            arguments.ToDictionary(p => p.Key, p => (object?)p.Value), cancellationToken: ct);
    }
}
