using System.Security.Cryptography;
using System.Text;

namespace WebApi.Mcp;

public sealed class McpGrants(TimeProvider clock) : BackgroundService
{
    internal sealed record Grant(Guid Id, string Owner, string StudentId, string Authorization, string? Phone,
        string[] Tools, DateTimeOffset Expires, string DeviceSuffix, Guid? SessionId)
    {
        public override string ToString() => Id.ToString();
    }
    private sealed record Pairing(string DeviceHash, DateTimeOffset Deadline, Grant? Approved = null);
    private readonly object gate = new();
    private readonly Dictionary<string, Pairing> pending = [];
    private readonly Dictionary<string, Grant> active = [];

    private static string Secret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            lock (gate) Prune();
        }
    }

    private void Prune()
    {
        var now = clock.GetUtcNow();
        foreach (var entry in pending)
            if (entry.Value.Deadline <= now || entry.Value.Approved?.Expires <= now) pending.Remove(entry.Key);
        foreach (var entry in active)
            if (entry.Value.Expires <= now) active.Remove(entry.Key);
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
            if (!pending.TryGetValue(code, out var pairing) || pairing.Approved != null || grant.Expires <= clock.GetUtcNow())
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
            pending.Remove(code);
            var token = "rmcp_" + Secret();
            active.Add(Hash(token), grant);
            return Results.Ok(new { token, grant.Id, grant.Expires, grant.Tools, endpoint = "/mcp" });
        }
    }

    internal Grant? Find(string token)
    {
        lock (gate)
        {
            var grant = active.GetValueOrDefault(Hash(token));
            return grant?.Expires > clock.GetUtcNow() ? grant : null;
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
                if (entry.Value.Id == id && entry.Value.Owner == owner) return active.Remove(entry.Key);
            foreach (var entry in pending)
                if (entry.Value.Approved is { } grant && grant.Id == id && grant.Owner == owner) return pending.Remove(entry.Key);
            return false;
        }
    }
}
