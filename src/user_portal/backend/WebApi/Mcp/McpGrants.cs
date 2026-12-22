using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace WebApi.Mcp;

public sealed class McpGrants
{
    internal sealed record Grant(Guid Id, string Owner, string StudentId, string? Phone,
        string[] Tools, string DeviceSuffix)
    {
        public override string ToString() => Id.ToString();
    }
    private sealed record Pairing(string DeviceHash, DateTimeOffset Deadline, Grant? Approved = null);
    private readonly object gate = new();
    private readonly Dictionary<string, Pairing> pending = [];
    private readonly TimeProvider clock;
    private readonly string path;
    private Dictionary<string, Grant> active;

    public McpGrants(TimeProvider clock, IWebHostEnvironment environment)
        : this(clock, Path.Combine(environment.ContentRootPath, "mcp-data")) { }

    internal McpGrants(TimeProvider clock, string directory)
    {
        this.clock = clock;
        path = Path.Combine(directory, "grants.json");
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

    internal IResult Begin()
    {
        lock (gate)
        {
            Prune();
            if (pending.Count >= 512) return Results.StatusCode(429);
            var device = Secret();
            var pairing = new Pairing(Hash(device), clock.GetUtcNow().AddMinutes(5));
            string code;
            do { code = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)); } while (!pending.TryAdd(code, pairing));
            return Results.Ok(new { code, device, expiresIn = 300, interval = 5, endpoint = "/mcp" });
        }
    }

    internal bool Approve(string code, Grant grant)
    {
        lock (gate)
        {
            Prune();
            if (!pending.TryGetValue(code, out var pairing) || pairing.Approved != null)
                return false;
            pending[code] = pairing with { Approved = grant };
            return true;
        }
    }

    internal IResult Redeem(string code, string device)
    {
        lock (gate)
        {
            Prune();
            if (!pending.TryGetValue(code, out var pairing) || pairing.DeviceHash != Hash(device)) return Results.Unauthorized();
            if (pairing.Approved is not { } grant) return Results.StatusCode(202);
            if (active.Count >= 4096) return Results.StatusCode(429);
            var token = "rmcp_" + Secret();
            Save(new Dictionary<string, Grant>(active) { [Hash(token)] = grant });
            pending.Remove(code);
            return Results.Ok(new { token, grant.Id, grant.Tools, endpoint = "/mcp" });
        }
    }

    internal Grant? Find(string token)
    {
        lock (gate)
        {
            return active.GetValueOrDefault(Hash(token));
        }
    }

    internal Grant[] List(string owner)
    {
        lock (gate)
        {
            Prune();
            return active.Values.Concat(pending.Values.Select(p => p.Approved).OfType<Grant>())
                .Where(g => g.Owner == owner).ToArray();
        }
    }

    internal bool Revoke(string owner, Guid id)
    {
        lock (gate)
        {
            foreach (var entry in active)
            {
                if (entry.Value.Id != id || entry.Value.Owner != owner) continue;
                var updated = new Dictionary<string, Grant>(active);
                updated.Remove(entry.Key);
                Save(updated);
                return true;
            }
            foreach (var entry in pending)
                if (entry.Value.Approved is { } grant && grant.Id == id && grant.Owner == owner) return pending.Remove(entry.Key);
            return false;
        }
    }
}
