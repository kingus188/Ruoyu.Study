using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace WebApi.Mcp;

internal sealed class EmendaReadProvider(IHttpClientFactory clients, EmendaServiceOptions options,
    EmendaStudentAssertionSigner signer) : IReadProvider
{
    public ProviderContract Contract { get; } = new("emenda", new Uri(options.BaseUrl.TrimEnd('/') + "/api/mcp"),
        EmendaServiceOptions.SectionName + ":ApiKey", LoadPolicy());

    private static string LoadPolicy()
    {
        using var stream = typeof(EmendaReadProvider).Assembly.GetManifestResourceStream("Ruoyu.Mcp.Emenda.v1")
            ?? throw new InvalidOperationException("Missing Emenda admission policy.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private Task<McpClient> ConnectAsync(HttpClient http, ProviderAccess access, string operation, CancellationToken ct)
    {
        var transport = new HttpClientTransportOptions
        {
            Endpoint = Contract.Endpoint,
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string>
            {
                ["X-Emenda-Api-Key"] = options.ApiKey,
                ["X-Emenda-Mcp-Operation"] = operation,
                ["X-Emenda-Student-Assertion"] = signer.SignMcpRead(access.Grant.StudentId, operation)
            }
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
        EmendaTools.Names.Contains(operation.Name) && operation.Effect == "read";

    public async Task<CallToolResult> CallAsync(ProviderAccess access, ProviderContract.Operation operation,
        IDictionary<string, JsonElement> arguments, CancellationToken ct)
    {
        using var http = clients.CreateClient(McpAccessMiddleware.ClientName);
        await using var client = await ConnectAsync(http, access, operation.Name, ct);
        return await client.CallToolAsync(operation.Name,
            arguments.ToDictionary(p => p.Key, p => (object?)p.Value), cancellationToken: ct);
    }
}
