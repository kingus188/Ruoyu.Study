using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace WebApi.Mcp;

internal sealed class SkillDirectory(ProviderRouter router, ILogger<SkillDirectory> log)
{
    private static Tool Tool(string name, string description, params string[] fields) => new()
    {
        Name = name,
        Description = description,
        InputSchema = JsonSerializer.SerializeToElement(new
        {
            type = "object", additionalProperties = false, required = fields,
            properties = fields.ToDictionary(f => f, _ => new { type = "string" })
        })
    };

    internal static readonly Tool[] Fallback =
    [
        Tool("list_skills", "List available workflows and release digests."),
        Tool("get_skill", "Read a listed SKILL.md by URI and its pinned manifest digest.", "uri", "sha256"),
        Tool("get_skill_reference", "Read a listed skill reference by URI and its pinned manifest digest.", "uri", "sha256")
    ];

    internal async Task<SkillPackage[]> AvailableAsync(ProviderAccess access, IList<Tool> visible, CancellationToken ct,
        string? operation = null)
    {
        var permissions = visible.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
        var packages = new List<SkillPackage>();
        foreach (var (contract, source) in router.SkillSources)
        {
            var scoped = access.For(contract);
            if (!scoped.Grant.Tools.Any(permissions.Contains)) continue;
            try
            {
                foreach (var policy in source.Releases)
                {
                    if (policy.Provider != contract.Key ||
                        !policy.Required.Concat(policy.Optional ?? []).All(contract.Permissions.Contains)) continue;
                    await LoadAsync(source, policy, scoped);
                }
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                log.LogWarning("MCP {Trace} {Provider} skill catalog unavailable", access.CorrelationId, contract.Key);
            }
        }
        if (!await access.StillGrantedAsync(ct)) throw new McpException("Access denied.");
        return packages.GroupBy(p => p.Entry).Where(g => g.Count() == 1).Select(g => g.Single()).ToArray();

        async Task LoadAsync(ISkillSource source, SkillPackage.Policy policy, ProviderAccess scoped)
        {
            if (operation != null && (!permissions.Contains(operation) ||
                !(policy.Required.Contains(operation) || policy.Optional?.Contains(operation) == true))) return;
            if (policy.Required.Length == 0 || !policy.Required.All(permissions.Contains) ||
                !policy.Required.All(scoped.Grant.Tools.Contains)) return;
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
            budget.CancelAfter(TimeSpan.FromSeconds(10));
            try
            {
                var package = await source.LoadAsync(scoped, policy, budget.Token);
                if (package.Release == policy && !budget.IsCancellationRequested) packages.Add(package);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                log.LogWarning("MCP {Trace} skill {Skill} version {Version} unavailable",
                    access.CorrelationId, policy.Name, policy.Version);
            }
        }
    }

    internal async Task<CallToolResult> InvokeAsync(ProviderAccess access, CallToolRequestParams request, CancellationToken ct)
    {
        if (request.Meta?.TryGetPropertyValue("ruoyu.study/release", out var pin) == true)
        {
            var visible = await router.ListAsync(access, [], null, ct);
            var packages = await AvailableAsync(access, visible.Tools, ct, request.Name);
            if (pin is not JsonObject release || !packages.Any(p =>
                JsonNode.DeepEquals(release["version"], JsonValue.Create(p.Release.Version)) &&
                JsonNode.DeepEquals(release["sha256"], JsonValue.Create(p.Release.Digest))))
                return new CallToolResult
                {
                    IsError = true,
                    Content = [new TextContentBlock { Text = "Incompatible skill release. Reload the skill before continuing." }]
                };
        }
        return await router.InvokeAsync(access, request, ct);
    }

    internal async Task<CallToolResult> FallbackAsync(ProviderAccess access, CallToolRequestParams request, CancellationToken ct)
    {
        static CallToolResult Text(string value, bool failed = false) =>
            new() { Content = [new TextContentBlock { Text = value }], IsError = failed };

        var visible = await router.ListAsync(access, [], null, ct);
        var packages = await AvailableAsync(access, visible.Tools, ct);
        var args = request.Arguments;
        if (request.Name == "list_skills" && args is not { Count: > 0 })
            return Text(JsonSerializer.Serialize(new { skills = packages.Select(p => p.Metadata) }));
        if (args is { Count: 2 } && args.TryGetValue("uri", out var uri) && uri.ValueKind == JsonValueKind.String &&
            args.TryGetValue("sha256", out var digest) && digest.ValueKind == JsonValueKind.String)
        {
            foreach (var package in packages)
            {
                var file = package.Files.SingleOrDefault(f => f.Uri == uri.GetString());
                if (file == null || (request.Name == "get_skill") != (file.Uri == package.Entry)) continue;
                if (!digest.ValueEquals(package.Release.Digest)) return Text("Release changed. Reload the skill before writing.", true);
                return Text(file.Text);
            }
        }
        return Text("Skill unavailable. Check permission and refresh the release before writing.", true);
    }
}
