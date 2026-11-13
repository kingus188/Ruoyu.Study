using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;

namespace Ruoyu.Study.AdminConsole;

internal sealed class AdminConsoleTicketStore(TimeProvider clock) : ITicketStore, IDisposable
{
    private static readonly object Revocation = new();
    private readonly MemoryCache _tickets = new(new MemoryCacheOptions { SizeLimit = 10_000 });
    private readonly object _gate = new();

    public Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        lock (_gate)
            Save(key, ticket);
        return Task.FromResult(key);
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        lock (_gate)
        {
            // A request racing with logout may finish, but cannot restore a removed session.
            if (_tickets.TryGetValue(key, out _))
                Save(key, ticket);
        }
        return Task.CompletedTask;
    }

    public Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var ticket = _tickets.Get<AuthenticationTicket>(key);
        return Task.FromResult(ticket?.Properties.ExpiresUtc > clock.GetUtcNow() ? ticket : null);
    }

    public Task RemoveAsync(string key)
    {
        Revoke(key);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, HttpContext context, CancellationToken cancellationToken)
    {
        // Only the request that removed the ticket can initiate provider logout.
        if (Revoke(key))
            context.Items[Revocation] = true;
        return Task.CompletedTask;
    }

    internal static bool WasRevoked(HttpContext context) => context.Items.ContainsKey(Revocation);

    private bool Revoke(string key)
    {
        lock (_gate)
        {
            var found = _tickets.TryGetValue(key, out _);
            _tickets.Remove(key);
            return found;
        }
    }

    private void Save(string key, AuthenticationTicket ticket) =>
        _tickets.Set(key, ticket, new MemoryCacheEntryOptions
        {
            AbsoluteExpiration = ticket.Properties.ExpiresUtc,
            Size = 1
        });

    public void Dispose() => _tickets.Dispose();
}
