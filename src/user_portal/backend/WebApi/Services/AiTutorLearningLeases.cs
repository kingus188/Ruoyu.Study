using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;

namespace WebApi.Services;

/// <summary>Operation-local capabilities. Login credentials never leave the BFF.</summary>
public sealed class AiTutorLearningLeases
{
    internal const string Header = "X-Ruoyu-Learning-Token";
    private readonly ConcurrentDictionary<string, Lease> leases = new(StringComparer.Ordinal);

    internal Lease Open(HttpContext context, string studentId, CancellationToken cancellation)
    {
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        if (long.TryParse(context.User.FindFirstValue("exp"), NumberStyles.None, CultureInfo.InvariantCulture, out var expiry))
            expires = DateTimeOffset.FromUnixTimeSeconds(Math.Min(expiry, expires.ToUnixTimeSeconds()));
        var lease = new Lease(token, studentId, new ClaimsPrincipal(context.User), context.Request.Headers.Authorization.ToString(), expires,
            cancellation, () => leases.TryRemove(token, out _));
        leases[token] = lease;
        return lease;
    }

    internal Lease? Find(HttpContext context)
    {
        var value = context.Request.Headers[Header];
        if (value.Count != 1 || value[0] is not { Length: 64 } token || !leases.TryGetValue(token, out var lease)
            || lease.Cancellation.IsCancellationRequested || lease.Expires <= DateTimeOffset.UtcNow) return null;
        return Interlocked.Increment(ref lease.Calls) <= 12 ? lease : null;
    }

    internal sealed class Lease : IDisposable
    {
        private readonly CancellationTokenSource lifetime;
        private readonly Action close;
        private int disposed;
        internal string Token { get; }
        internal string StudentId { get; }
        internal ClaimsPrincipal User { get; }
        internal string Authorization { get; }
        internal DateTimeOffset Expires { get; }
        internal CancellationToken Cancellation { get; }
        internal int Calls;

        internal Lease(string token, string studentId, ClaimsPrincipal user, string authorization,
            DateTimeOffset expires, CancellationToken cancellation, Action close)
        {
            Token = token; StudentId = studentId; User = user; Authorization = authorization;
            Expires = expires; this.close = close;
            lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            // Cache the token: a callback may acquire this lease just before disposal.
            Cancellation = lifetime.Token;
            var remaining = expires - DateTimeOffset.UtcNow;
            lifetime.CancelAfter(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            close();
            try { lifetime.Cancel(); }
            finally { lifetime.Dispose(); }
        }
    }
}
