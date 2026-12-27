using System.Collections.Frozen;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace WebApi.Mcp;

internal sealed class ProviderRouter
{
    private static readonly Meter Metrics = new("Ruoyu.Study.Mcp");
    private static readonly Counter<long> Calls = Metrics.CreateCounter<long>("ruoyu.mcp.operation.calls");
    private static readonly Counter<long> Compatibility = Metrics.CreateCounter<long>("ruoyu.mcp.compatibility");
    internal enum ClientPath { LegacyList, GatewayList, SkillTool, Native, UnsupportedVersion }
    internal static void Observe(ClientPath path) =>
        Compatibility.Add(1, new KeyValuePair<string, object?>("path", path.ToString()));
    private static bool AllowedEffect(ProviderContract.Operation tool, ProviderAccess access)
    {
        var exam = ExamOperations.Find(tool.Permission);
        return exam == null ? tool.Effect == "read" :
            exam.Writes == (tool.Effect == "write") && access.RecheckExamAsync != null &&
            ExamOperations.Eligible(access.Membership, access.Grant.Owner);
    }
    private sealed record Snapshot(DateTimeOffset Until, FrozenDictionary<string, ProviderContract.Route> Routes);
    private sealed class Slot(IReadProvider provider)
    {
        internal readonly IReadProvider Provider = provider;
        internal readonly SemaphoreSlim Gate = new(1, 1);
        internal volatile Snapshot? Current;
    }

    private readonly Slot[] slots;
    private readonly TimeProvider clock;
    private readonly ILogger<ProviderRouter> log;
    internal IEnumerable<(ProviderContract Contract, ISkillSource Source)> SkillSources =>
        slots.Where(s => s.Provider is ISkillSource).Select(s => (s.Provider.Contract, (ISkillSource)s.Provider));

    public ProviderRouter(IEnumerable<IReadProvider> providers, TimeProvider clock, ILogger<ProviderRouter> log)
    {
        this.clock = clock;
        this.log = log;
        slots = providers.Select(p => new Slot(p)).ToArray();
        ProviderContract.ValidateRegistry(slots.Select(s => s.Provider.Contract));
    }

    private async Task<Snapshot?> LoadAsync(Slot slot, ProviderAccess access, CancellationToken ct)
    {
        if (slot.Current is { } cached && cached.Until > clock.GetUtcNow()) return cached;
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(10));
        var provider = slot.Provider;
        try
        {
            await slot.Gate.WaitAsync(budget.Token);
            try
            {
                if (slot.Current is { } fresh && fresh.Until > clock.GetUtcNow()) return fresh;
                var result = await provider.DiscoverAsync(access, budget.Token);
                var contract = provider.Contract;
                var descriptor = result.Meta?[ProviderContract.MetadataKey]?.ToJsonString();
                if (descriptor is null || descriptor.Length > 65536 || result.NextCursor != null)
                    throw new InvalidDataException("Incomplete provider discovery.");
                var routes = contract.Admit(contract.Endpoint, descriptor);
                var actual = result.Tools.ToDictionary(t => t.Name, StringComparer.Ordinal);
                if (actual.Count != routes.Count || routes.Values.Any(r =>
                    !actual.TryGetValue(r.Tool.Name, out var t) || !JsonElement.DeepEquals(t.InputSchema, r.Tool.InputSchema)))
                    throw new InvalidDataException("Discovery disagrees with the descriptor.");

                // Only pinned local metadata enters a shared snapshot.
                return slot.Current = new Snapshot(clock.GetUtcNow().AddMinutes(2), routes);
            }
            finally { slot.Gate.Release(); }
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("MCP {Trace} {Provider} discovery unavailable", access.CorrelationId, provider.Contract.Key);
            return null;
        }
    }

    public async Task<ListToolsResult> ListAsync(ProviderAccess access, IList<Tool> existing, string? cursor, CancellationToken ct)
    {
        if (cursor != null) throw new McpException("Expired catalog cursor.");
        var grant = access.Grant;
        var groups = await Task.WhenAll(slots.Where(s => s.Provider.Contract.Permissions.Any(grant.Tools.Contains))
            .Select(async slot =>
            {
                var scoped = access.For(slot.Provider.Contract);
                var snapshot = await LoadAsync(slot, scoped, ct);
                if (snapshot == null) return Array.Empty<Tool>();
                try
                {
                    return snapshot.Routes.Values
                        .Where(r => AllowedEffect(r.Tool, access) && grant.Tools.Contains(r.Tool.Permission)
                            && slot.Provider.Allows(scoped, r.Tool, null))
                        .Select(r =>
                        {
                            var local = existing.FirstOrDefault(t => t.Name == r.Tool.Permission);
                            return new Tool
                            {
                                Name = r.Tool.Permission, InputSchema = r.Tool.InputSchema,
                                Description = local?.Description ?? ExamOperations.Find(r.Tool.Permission)?.Label,
                                Annotations = local?.Annotations
                            };
                        }).ToArray();
                }
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    log.LogWarning("MCP {Trace} {Provider} visibility unavailable", access.CorrelationId, slot.Provider.Contract.Key);
                    return Array.Empty<Tool>();
                }
            }));
        if (!await access.StillGrantedAsync(ct)) throw new McpException("Access denied.");
        return new ListToolsResult { Tools = groups.SelectMany(g => g).OrderBy(t => t.Name, StringComparer.Ordinal).ToList() };
    }

    public async Task<CallToolResult> InvokeAsync(ProviderAccess access, CallToolRequestParams request, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        access = access with { Invocation = Guid.NewGuid() };
        var name = request.Name;
        var slot = slots.SingleOrDefault(s => s.Provider.Contract.Permissions.Contains(name, StringComparer.Ordinal));
        var outcome = "denied";
        try
        {
            if (slot == null || !access.Grant.Tools.Contains(name)) return Failure("Tool access denied.");
            var scoped = access.For(slot.Provider.Contract);
            var snapshot = await LoadAsync(slot, scoped, ct);
            if (snapshot == null)
            {
                outcome = "unavailable";
                return Failure("Provider unavailable.");
            }
            var args = request.Arguments ?? new Dictionary<string, JsonElement>();
            if (!snapshot.Routes.TryGetValue(name, out var route) || !AllowedEffect(route.Tool, access) ||
                !ValidInput(route.Tool, args) || !slot.Provider.Allows(scoped, route.Tool, args) ||
                !await access.StillGrantedAsync(ct) || snapshot.Until <= clock.GetUtcNow())
                return Failure("Tool access denied.");

            using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
            budget.CancelAfter(TimeSpan.FromSeconds(route.Tool.TimeoutSeconds));
            if (ExamOperations.Find(name) != null)
            {
                var subject = await ExamOperations.ResolveAsync(access, route.Tool.Name, args, budget.Token);
                if (subject == null || snapshot.Until <= clock.GetUtcNow()) return Failure("Tool access denied.");
                scoped = scoped with { ExamSubject = subject };
            }
            var result = await slot.Provider.CallAsync(scoped, route.Tool, args, budget.Token);
            budget.Token.ThrowIfCancellationRequested();
            if (!slot.Provider.Allows(scoped, route.Tool, args) || !await access.StillGrantedAsync(ct) ||
                scoped.ExamSubject is int authorized &&
                await ExamOperations.ResolveAsync(access, route.Tool.Name, args, budget.Token) != authorized)
                return Failure("Tool access denied.");
            outcome = result.IsError == true ? "failed" : "ok";
            return result.IsError == true ? Failure("Provider rejected the request.") : result;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            outcome = "unavailable";
            return Failure("Provider unavailable.");
        }
        finally
        {
            Calls.Add(1, new KeyValuePair<string, object?>("operation", slot == null ? "unknown" : name),
                new KeyValuePair<string, object?>("outcome", outcome));
            log.LogInformation("MCP {Trace} invocation {Invocation} grant {Grant} provider {Provider} operation {Operation} v1 {Outcome} {ElapsedMs}ms",
                access.CorrelationId, access.Invocation, access.Grant.Id, slot?.Provider.Contract.Key ?? "unknown",
                slot == null ? "unknown" : name, outcome, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    private static CallToolResult Failure(string message) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = message }] };

    // The only new string field is a bounded payload checked again before signing.
    private static bool ValidInput(ProviderContract.Operation operation, IDictionary<string, JsonElement> args)
    {
        var schema = operation.InputSchema;
        if (JsonSerializer.SerializeToUtf8Bytes(args).Length > operation.MaxRequestBytes ||
            schema.GetProperty("required").EnumerateArray().Any(k => !args.ContainsKey(k.GetString()!))) return false;
        var fields = schema.GetProperty("properties");
        foreach (var (key, value) in args)
        {
            if (!fields.TryGetProperty(key, out var field)) return false;
            var types = field.GetProperty("type");
            bool HasType(string type) => types.ValueKind == JsonValueKind.Array
                ? types.EnumerateArray().Any(t => t.ValueEquals(type)) : types.ValueEquals(type);
            if (value.ValueKind == JsonValueKind.Null && HasType("null")) continue;
            if (value.ValueKind == JsonValueKind.String && HasType("string"))
            {
                if (field.TryGetProperty("format", out var format) && format.ValueEquals("uuid") &&
                    value.TryGetGuid(out var id) && (id != Guid.Empty || ExamOperations.Find(operation.Permission) == null)) continue;
                if (key == "payload" && ExamOperations.Find(operation.Permission) != null &&
                    field.TryGetProperty("maxLength", out var limit) && value.GetString()!.Length <= limit.GetInt32()) continue;
                return false;
            }
            if (!HasType("integer") || value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number) ||
                (field.TryGetProperty("minimum", out var min) && number < min.GetInt32()) ||
                (field.TryGetProperty("maximum", out var max) && number > max.GetInt32())) return false;
        }
        return true;
    }
}
