using System.Text;
using System.Text.Json;
using ModelContextProtocol;
using Microsoft.AspNetCore.Http.Features;
using ModelContextProtocol.Protocol;

namespace WebApi.Mcp;

// The installed SDK handles legacy initialization. This adapter handles the pinned
// per-request protocol only after the ordinary device middleware establishes access.
internal sealed class SkillProtocol(RequestDelegate next)
{
    internal const string Revision = "2026-07-28";
    private const string Prefix = "io.modelcontextprotocol/";
    private const string Version = Prefix + "protocolVersion";

    public async Task InvokeAsync(HttpContext http, IConfiguration config)
    {
        var request = http.Request;
        if (http.Features.Get<ProviderAccess>() is not { } access || !HttpMethods.IsPost(request.Method) ||
            !config.GetValue<bool>("Mcp:ProviderDiscovery") || !config.GetValue<bool>("Mcp:Skills") ||
            (request.Headers["MCP-Protocol-Version"] != Revision && !request.Headers.ContainsKey("Mcp-Method")))
        {
            await next(http);
            return;
        }

        var ct = http.RequestAborted;
        JsonElement? id = null;
        Task Error(int code, string message, int status = 200, object? data = null)
        {
            http.Response.StatusCode = status;
            return http.Response.WriteAsJsonAsync(new { jsonrpc = "2.0", id, error = new { code, message, data } }, ct);
        }

        try
        {
            if (!request.HasJsonContentType()) { await Error(-32600, "Expected JSON.", 400); return; }
            var buffer = new byte[65537];
            int count = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, false, ct);
            if (count > 65536) { http.Response.StatusCode = 413; return; }
            using var body = JsonDocument.Parse(buffer.AsMemory(0, count),
                new JsonDocumentOptions { MaxDepth = 32, AllowDuplicateProperties = false });
            var rpc = body.RootElement;
            if (rpc.ValueKind != JsonValueKind.Object || String(rpc, "jsonrpc") != "2.0" ||
                !rpc.TryGetProperty("id", out var requestId) || requestId.ValueKind is not (JsonValueKind.Number or JsonValueKind.String) ||
                String(rpc, "method") is not { } method || !Object(rpc, "params", out var args) ||
                !Object(args, "_meta", out var meta))
            {
                await Error(-32600, "Invalid request.", 400);
                return;
            }
            id = requestId.Clone();
            var version = String(meta, Version);
            var name = method switch
            {
                "tools/call" => String(args, "name"),
                "resources/read" => String(args, "uri"),
                _ => null
            };
            if (version == null || request.Headers["MCP-Protocol-Version"] != version ||
                request.Headers["Mcp-Method"] != method ||
                (method is "tools/call" or "resources/read" && (name == null || !MatchesName(request, name))))
            {
                await Error(-32020, "Header mismatch.", 400);
                return;
            }
            if (version != Revision)
            {
                ProviderRouter.Observe(ProviderRouter.ClientPath.UnsupportedVersion);
                await Error(-32022, "Unsupported protocol version.", 400, new { supported = new[] { Revision }, requested = version });
                return;
            }
            if (!Object(meta, Prefix + "clientInfo", out var client) || String(client, "name") == null ||
                String(client, "version") == null || !Object(meta, Prefix + "clientCapabilities", out _) ||
                args.TryGetProperty("cursor", out _))
            {
                await Error(-32602, "Invalid metadata or expired cursor.");
                return;
            }
            var router = http.RequestServices.GetRequiredService<ProviderRouter>();
            var skills = http.RequestServices.GetRequiredService<SkillDirectory>();
            var result = await DispatchAsync(http, router, skills, access, method, args, ct);
            if (result == null) { await Error(-32601, "Method not found."); return; }
            if (!await access.StillGrantedAsync(ct)) { await Error(-32602, "Access denied."); return; }
            ProviderRouter.Observe(ProviderRouter.ClientPath.Native);
            await http.Response.WriteAsJsonAsync(new { jsonrpc = "2.0", id, result }, ct);
        }
        catch (JsonException) when (!http.Response.HasStarted) { await Error(-32700, "Invalid JSON.", 400); }
        catch (McpException) when (!http.Response.HasStarted) { await Error(-32602, "Unavailable or invalid resource."); }
    }

    private static bool MatchesName(HttpRequest request, string name)
    {
        var values = request.Headers["Mcp-Name"];
        if (values.Count != 1 || values[0] is not { } value) return false;
        if (!value.StartsWith("=?base64?", StringComparison.Ordinal)) return value == name;
        return value == "=?base64?" + Convert.ToBase64String(Encoding.UTF8.GetBytes(name)) + "?=";
    }

    private static string? String(JsonElement obj, string field) =>
        obj.TryGetProperty(field, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Object(JsonElement obj, string field, out JsonElement value) =>
        obj.TryGetProperty(field, out value) && value.ValueKind == JsonValueKind.Object;

    private static async Task<object?> DispatchAsync(HttpContext http, ProviderRouter router, SkillDirectory directory,
        ProviderAccess access, string method, JsonElement args, CancellationToken ct)
    {
        const string resultType = "complete", cacheScope = "private";
        const int ttlMs = 0;
        if (method == "server/discover")
            return new
            {
                resultType, ttlMs, cacheScope, supportedVersions = new[] { Revision },
                capabilities = new
                {
                    tools = new { }, resources = new { },
                    extensions = new Dictionary<string, object> { [Prefix + "skills"] = new { } }
                },
                _meta = new Dictionary<string, object> { [Prefix + "serverInfo"] = new { name = "ruoyu", version = "1.0.0" } }
            };
        if (method == "ping") return new { resultType };
        if (method == "tools/call")
        {
            var call = new CallToolRequestParams
            {
                Name = String(args, "name")!,
                Meta = System.Text.Json.Nodes.JsonObject.Create(args.GetProperty("_meta"))
            };
            if (args.TryGetProperty("arguments", out var inputs))
            {
                if (inputs.ValueKind != JsonValueKind.Object) throw new McpException("Invalid arguments.");
                call.Arguments = inputs.Deserialize<Dictionary<string, JsonElement>>();
            }
            var result = http.Features.GetRequiredFeature<McpStudentScope>().Bind(http, call)
                ?? await directory.InvokeAsync(http.Features.GetRequiredFeature<ProviderAccess>(), call, ct);
            return new { resultType, result.Content, result.IsError, result.StructuredContent };
        }
        if (method is not ("tools/list" or "resources/list" or "resources/read" or "skills/list" or "skills/get")) return null;
        var visible = await router.ListAsync(access, [], null, ct);
        if (method == "tools/list")
        {
            var catalog = http.Features.GetRequiredFeature<McpStudentScope>().Describe(visible);
            return new { resultType, ttlMs, cacheScope, catalog.Tools };
        }
        var packages = await directory.AvailableAsync(access, visible.Tools, ct);
        if (method == "skills/list") return new { resultType, ttlMs, cacheScope, skills = packages.Select(p => p.Metadata) };
        var uri = String(args, "uri");
        if (method == "skills/get")
        {
            var match = packages.SingleOrDefault(p => p.Entry == uri) ?? throw new McpException("Unknown skill.");
            return new { resultType, ttlMs, cacheScope, skill = match.Metadata };
        }
        var files = packages.SelectMany(p => p.Files);
        if (method == "resources/list")
            return new { resultType, ttlMs, cacheScope, resources = files.Select(f => new { f.Uri, name = f.Uri, f.MimeType }) };
        var file = files.SingleOrDefault(f => f.Uri == uri) ?? throw new McpException("Unknown resource.");
        return new { resultType, ttlMs, cacheScope, contents = new[] { new { file.Uri, file.Text, file.MimeType } } };
    }
}
