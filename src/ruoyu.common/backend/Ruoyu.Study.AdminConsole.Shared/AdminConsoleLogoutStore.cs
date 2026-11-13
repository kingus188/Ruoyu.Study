using Microsoft.Extensions.Caching.Memory;

namespace Ruoyu.Study.AdminConsole;

internal sealed class AdminConsoleLogoutStore : IDisposable
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly MemoryCache _requests = new(new MemoryCacheOptions { SizeLimit = 1_000 });
    private readonly object _gate = new();

    internal bool TryAdd(string key, string redirect)
    {
        lock (_gate)
        {
            _requests.Set(key, new PendingLogout(redirect), new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = Lifetime,
                Size = 1
            });
            return _requests.TryGetValue(key, out _);
        }
    }

    internal string? TakeRedirect(string key)
    {
        lock (_gate)
        {
            if (!_requests.TryGetValue<PendingLogout>(key, out var pending))
                return null;

            var redirect = pending!.Redirect;
            pending.Redirect = null;
            return redirect;
        }
    }

    internal bool Complete(string key)
    {
        lock (_gate)
        {
            if (!_requests.TryGetValue<PendingLogout>(key, out var pending) || pending!.Redirect is not null)
                return false;

            _requests.Remove(key);
            return true;
        }
    }

    private sealed class PendingLogout(string redirect)
    {
        internal string? Redirect { get; set; } = redirect;
    }

    public void Dispose() => _requests.Dispose();
}
