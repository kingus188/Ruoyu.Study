using Ruoyu.Study.PortalAuthBff.Shared.Sessions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;

/// <summary>One bounded, ephemeral access grant per portal, browser generation and subject.</summary>
public sealed class AgentContextStore(IConfiguration config) : IDisposable
{
    private readonly MemoryCache entries = new(new MemoryCacheOptions { SizeLimit = 4096 });
    private readonly IDataProtector protector = new EphemeralDataProtectionProvider().CreateProtector("portal-context-v1");
    private readonly object gate = new();
    public string Client => config["IdentityService:AppId"] ?? "";
    public string Issuer => (config["IdentityService:Issuer"] ?? config["IdentityService:Authority"] ?? "").TrimEnd('/');
    public bool Enabled => IPAddress.TryParse(config["OpenAgent:ContextPeer"], out _);

    public sealed record Grant(string Account, string ProtectedToken, DateTimeOffset Expires,
        string Revision, string? Preferred, long SelectedAt, long UpdatedAt);

    public static string? BrowserKey(HttpRequest request, string account)
    {
        string generation = request.Cookies["__Host-browser-context"] ?? "";
        if (!Regex.IsMatch(generation, @"\Aactive-[0-9A-F]{32}\z")) return null;
        return account + ":" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(generation)));
    }

    public static string Id(Grant grant, string scope) => Convert.ToHexStringLower(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(new[] { grant.Revision, scope })));

    public Grant? Read(string key) => entries.Get<Grant>(key);

    public Grant? Publish(string key, string account, string token, DateTimeOffset expires, string? scope, long at)
    {
        lock (gate)
        {
            if (expires <= DateTimeOffset.UtcNow) return null;
            var old = Read(key);
            var grant = old ?? new Grant(account, protector.Protect(token), expires,
                Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)), null, 0, at);
            if (old != null && expires >= old.Expires && at >= old.UpdatedAt)
                grant = old with { ProtectedToken = protector.Protect(token), Expires = expires, UpdatedAt = at };
            if (scope != null && at > grant.SelectedAt)
                grant = grant with { Preferred = Id(grant, scope), SelectedAt = at };
            entries.Set(key, grant, new MemoryCacheEntryOptions { AbsoluteExpiration = grant.Expires, Size = 1 });
            return Read(key);
        }
    }

    public bool Activate(string key, string revision, string id, long at)
    {
        lock (gate)
        {
            if (Read(key) is not { } grant || grant.Revision != revision || grant.SelectedAt > at) return false;
            entries.Set(key, grant with { Preferred = id, SelectedAt = at },
                new MemoryCacheEntryOptions { AbsoluteExpiration = grant.Expires, Size = 1 });
            return true;
        }
    }

    public void Forget(string key)
    {
        lock (gate) entries.Remove(key);
    }

    // Only the allowlisted internal gateway may restore the original portal bearer.
    // The normal JWT handler and portal membership middleware still run after this step.
    internal async Task RestoreAsync(HttpContext ctx, RequestDelegate next)
    {
        var headers = ctx.Request.Headers;
        var peer = ctx.Connection.RemoteIpAddress;
        if (peer?.IsIPv4MappedToIPv6 == true) peer = peer.MapToIPv4();
        var subject = headers["X-Context-Subject"].ToString();
        var browser = headers["X-Context-Browser"].ToString();
        ctx.Response.Headers.CacheControl = "no-store";
        if (!Enabled || peer == null || !peer.Equals(IPAddress.Parse(config["OpenAgent:ContextPeer"]!))
            || headers["X-Context-Issuer"] != Issuer || !Guid.TryParseExact(subject, "D", out _)
            || !Regex.IsMatch(browser, @"\A[0-9A-F]{64}\z") || headers.ContainsKey("Authorization"))
        {
            ctx.Response.StatusCode = 404;
            return;
        }
        var key = subject + ":" + browser;
        if (ctx.RequestServices.GetService<PortalSessionManager>() is { } manager
            && await manager.GetAsync(Guid.Empty, "", key, ctx.RequestAborted) is { } row)
        {
            if (row.ContextKey != key || row.Account != subject)
            {
                ctx.Response.StatusCode = 410;
                return;
            }
            ctx.Items[typeof(PortalSessionStore.Row)] = row;
            ctx.Items[typeof(Grant)] = key;
            headers.Authorization = "Bearer " + manager.Access(row);
            await next(ctx);
            return;
        }
        if (Read(key) is not { } grant)
        {
            ctx.Response.StatusCode = ctx.Request.RouteValues.ContainsKey("contextId") ? 410 : 204;
            return;
        }
        ctx.Items[typeof(Grant)] = key;
        headers.Authorization = "Bearer " + protector.Unprotect(grant.ProtectedToken);
        await next(ctx);
    }

    public void Dispose() => entries.Dispose();
}
