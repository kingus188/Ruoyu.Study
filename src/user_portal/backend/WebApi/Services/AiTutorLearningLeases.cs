using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;

namespace WebApi.Services;

/// <summary>Operation-local capabilities. Login credentials never leave the BFF.</summary>
public sealed class AiTutorLearningLeases(Ruoyu.Study.MistakeBff.HttpClients.SharedOriginalsAccess originals)
{
    internal const string SharedHeader = "X-Ruoyu-Shared-Originals";
    internal Lease? ForRequest(HttpRequestMessage request, HttpContext context, string student, CancellationToken ct,
        bool canSubmit, Guid? conversation, bool detail = false)
    {
        if (detail && !originals.CanRead) return null;
        var lease = Open(context, student, ct, canSubmit, conversation, detail);
        request.Headers.Add(Header, lease.Token);
        if (originals.CanAttach(student)) request.Headers.Add(SharedHeader, "1");
        return lease;
    }
    internal const string Header = "X-Ruoyu-Learning-Token";
    private readonly ConcurrentDictionary<string, Lease> leases = new(StringComparer.Ordinal);

    internal Lease Open(HttpContext context, string studentId, CancellationToken cancellation, bool canSubmit = true, Guid? conversation = null, bool detail = false)
    {
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        if (long.TryParse(context.User.FindFirstValue("exp"), NumberStyles.None, CultureInfo.InvariantCulture, out var expiry))
            expires = DateTimeOffset.FromUnixTimeSeconds(Math.Min(expiry, expires.ToUnixTimeSeconds()));
        var lease = new Lease(token, studentId, new ClaimsPrincipal(context.User), expires,
            cancellation, () => leases.TryRemove(token, out _), conversation)
        { CanSubmit = canSubmit, CanReadOriginal = originals.CanRead, CanAttach = !detail && originals.CanAttach(studentId), Detail = detail };
        leases[token] = lease;
        return lease;
    }

    internal Lease? Find(HttpContext context, bool original = false)
    {
        var value = context.Request.Headers[Header];
        if (value.Count != 1 || value[0] is not { Length: 64 } token || !leases.TryGetValue(token, out var lease)
            || lease.Cancellation.IsCancellationRequested || lease.Expires <= DateTimeOffset.UtcNow) return null;
        return (original ? Interlocked.Increment(ref lease.OriginalCalls) <= 96 : Interlocked.Increment(ref lease.Calls) <= 12) ? lease : null;
    }

    internal sealed class Lease : IDisposable
    {
        private readonly CancellationTokenSource lifetime;
        private readonly Action close;
        private int disposed;
        internal string Token { get; }
        internal string StudentId { get; }
        internal ClaimsPrincipal User { get; }
        internal DateTimeOffset Expires { get; }
        internal CancellationToken Cancellation { get; }
        internal int Calls, OriginalCalls;
        internal bool CanSubmit { get; init; }
        internal bool CanReadOriginal { get; init; }
        internal bool CanAttach { get; init; }
        internal bool Detail { get; init; }
        private Guid? conversation;
        private readonly object conversationLock = new();
        internal bool Matches(Guid requested)
        {
            lock (conversationLock) return (conversation ??= requested) == requested;
        }
        internal Dictionary<string, Task<object>> Saves { get; } = new(StringComparer.Ordinal);

        internal Lease(string token, string studentId, ClaimsPrincipal user,
            DateTimeOffset expires, CancellationToken cancellation, Action close, Guid? conversation)
        {
            this.conversation = conversation;
            Token = token; StudentId = studentId; User = user;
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
