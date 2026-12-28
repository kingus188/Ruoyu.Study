using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace WebApi.Mcp;

public sealed class McpGrants
{
    internal sealed record Grant(Guid Id, string Owner, string StudentId, string? Phone,
        string[] Tools, string DeviceSuffix, bool AllStudents = false)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public bool Pending { get; init; }
        internal string[] IssuedTools => AllStudents ? [.. Tools, McpStudentScope.ListName] : Tools;
        public override string ToString() => Id.ToString();
    }
    private sealed record Pairing(string DeviceHash, DateTimeOffset Deadline, Grant? Approved = null, bool Replace = false);
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly PostgresMcpGrants? postgres;
    private readonly Dictionary<string, Pairing> pending = [];
    private readonly TimeProvider clock;
    private readonly string path;
    private Dictionary<string, Grant> active;

    public McpGrants(TimeProvider clock, IWebHostEnvironment environment, IConfiguration config)
        : this(clock, Path.Combine(environment.ContentRootPath, "mcp-data"), config.GetConnectionString("Mcp")) { }

    internal Task InitializeAsync(CancellationToken ct) =>
        postgres?.InitializeAsync(path, ct) ?? Task.CompletedTask;

    internal McpGrants(TimeProvider clock, string directory, string? connectionString = null)
    {
        this.clock = clock;
        path = Path.Combine(directory, "grants.json");
        if (connectionString is not null)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("ConnectionStrings:Mcp must not be empty.");
            postgres = new PostgresMcpGrants(connectionString);
            active = [];
            return;
        }
        if (File.Exists(path + ".migrated"))
            throw new InvalidOperationException("Restore ConnectionStrings:Mcp for migrated grants.");
        active = File.Exists(path)
            ? JsonSerializer.Deserialize<Dictionary<string, Grant>>(File.ReadAllBytes(path))
                ?? throw new InvalidDataException("Invalid MCP grant store.")
            : [];
    }

    // Publish changes only after the atomic replacement succeeds under the lock.
    private void Save(Dictionary<string, Grant> updated)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var file = new FileStream(temporary, options))
        {
            JsonSerializer.Serialize(file, updated);
            file.Flush(true);
        }
        File.Move(temporary, path, overwrite: true);
        active = updated;
    }

    private static string Secret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private void Prune()
    {
        var now = clock.GetUtcNow();
        foreach (var entry in pending)
            if (entry.Value.Deadline <= now) pending.Remove(entry.Key);
    }

    internal async Task<IResult> BeginAsync(CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            Prune();
            if (pending.Count >= 512) return Results.StatusCode(429);
            var device = Secret();
            var pairing = new Pairing(Hash(device), clock.GetUtcNow().AddMinutes(5));
            string code;
            do { code = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)); } while (!pending.TryAdd(code, pairing));
            return Results.Ok(new { code, device, expiresIn = 300, interval = 5, endpoint = "/mcp" });
        }
        finally { gate.Release(); }
    }

    internal async Task<bool> ApproveAsync(string code, Grant grant, bool replace, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            Prune();
            if (!pending.TryGetValue(code, out var pairing) || pairing.Approved != null)
                return false;
            if (replace)
            {
                var previous = (await ActiveAsync(grant.Owner, ct)).SingleOrDefault(g => g.Id == grant.Id);
                if (previous == null || previous.AllStudents != grant.AllStudents || previous.StudentId != grant.StudentId
                    || !previous.Tools.Order().SequenceEqual(grant.Tools.Order())
                    || pending.Values.Any(p => p.Approved?.Id == grant.Id)) return false;
                grant = grant with { Tools = previous.Tools };
                if (pairing.Deadline <= clock.GetUtcNow()) return false;
            }
            pending[code] = pairing with { Approved = grant, Replace = replace };
            return true;
        }
        finally { gate.Release(); }
    }

    internal async Task<IResult> RedeemAsync(string code, string device, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            Prune();
            if (!pending.TryGetValue(code, out var pairing) || pairing.DeviceHash != Hash(device)) return Results.Unauthorized();
            if (pairing.Approved is not { } grant) return Results.StatusCode(202);

            var token = "rmcp_" + Secret();
            if (postgres != null)
            {
                if (!await postgres.SaveAsync(Hash(token), grant, pairing.Replace, ct))
                {
                    if (!pairing.Replace) return Results.StatusCode(429);
                    pending.Remove(code);
                    return Results.Unauthorized();
                }
            }
            else
            {
                var updated = new Dictionary<string, Grant>(active);
                if (pairing.Replace)
                {
                    var old = active.SingleOrDefault(p => p.Value.Id == grant.Id && p.Value.Owner == grant.Owner);
                    if (old.Key == null) return Results.Unauthorized();
                    updated.Remove(old.Key);
                }
                if (updated.Count >= 4096) return Results.StatusCode(429);
                updated.Add(Hash(token), grant);
                Save(updated);
            }
            pending.Remove(code);
            return Results.Ok(new { token, grant.Id, tools = grant.IssuedTools, endpoint = "/mcp" });
        }
        finally { gate.Release(); }
    }

    internal async Task<Grant?> FindAsync(string token, CancellationToken ct)
    {
        var digest = Hash(token);
        if (postgres != null) return (await postgres.ReadAsync(null, digest, ct)).SingleOrDefault();
        await gate.WaitAsync(ct);
        try
        {
            return active.GetValueOrDefault(digest);
        }
        finally { gate.Release(); }
    }

    private Task<Grant[]> ActiveAsync(string owner, CancellationToken ct) =>
        postgres?.ReadAsync(owner, null, ct) ?? Task.FromResult(active.Values.Where(g => g.Owner == owner).ToArray());

    internal async Task<Grant[]> ListAsync(string owner, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            Prune();
            var approvals = pending.Values.Select(p => p.Approved).OfType<Grant>().Where(g => g.Owner == owner).ToArray();
            var waiting = approvals.Select(g => g.Id).ToHashSet();
            return (await ActiveAsync(owner, ct)).Where(g => !waiting.Contains(g.Id))
                .Concat(approvals.Select(g => g with { Pending = true })).ToArray();
        }
        finally { gate.Release(); }
    }

    internal async Task<bool> RevokeAsync(string owner, Guid id, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            var removed = false;
            if (postgres != null) removed = await postgres.RevokeAsync(owner, id, ct);
            else
            {
                var old = active.SingleOrDefault(p => p.Value.Id == id && p.Value.Owner == owner);
                if (old.Key != null)
                {
                    var updated = new Dictionary<string, Grant>(active);
                    updated.Remove(old.Key);
                    Save(updated);
                    removed = true;
                }
            }
            foreach (var entry in pending)
                if (entry.Value.Approved is { } grant && grant.Id == id && grant.Owner == owner)
                    removed |= pending.Remove(entry.Key);
            return removed;
        }
        finally { gate.Release(); }
    }
}
