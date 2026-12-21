using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public static class BrowserSession
{
    private const string Header = "X-Browser-Session";
    private const string Proof = "__Host-sso-proof";
    private const string Ticket = "__Host-sso-ticket";
    private const string Context = "__Host-browser-context";

    private static CookieOptions Cookie(TimeSpan? lifetime = null) => new()
    {
        HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, Path = "/", MaxAge = lifetime
    };

    public static void Prepare(HttpContext? context)
    {
        if (context == null || context.Request.Headers[Header] != "1" ||
            context.Request.Headers["Sec-Fetch-Site"] != "same-origin") return;
        var response = context.Response;
        response.Headers[Header] = "1";
        if (!context.Request.Cookies.ContainsKey(Proof))
            response.Cookies.Append(Proof, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), Cookie());
    }

    public static IdentityTokenRequest Bind(HttpContext? context, IdentityTokenRequest request)
    {
        if (context == null || context.Request.Headers[Header] != "1" ||
            context.Request.Headers["Sec-Fetch-Site"] != "same-origin")
            return request;
        var settings = context.RequestServices.GetRequiredService<IOptions<IdentitySmsSettings>>().Value;
        if (!Uri.TryCreate(settings.Authority, UriKind.Absolute, out var authority) ||
            authority.Scheme != "https" || authority.GetLeftPart(UriPartial.Authority) != context.Request.Headers.Origin.ToString())
            return request;
        if (context.Request.Cookies[Proof] is not { Length: 64 } proof || !proof.All(char.IsAsciiHexDigit))
        {
            // A lost proof must never let a new login reuse another browser identity.
            return context.Request.Cookies.ContainsKey(Context) ? request with { BrowserChallenge = "" } : request;
        }
        return request with { BrowserChallenge = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(proof))) };
    }

    public static void Complete(HttpContext? context, IdentityTokenRequest request, IdentityTokenResponse response)
    {
        if (context == null || request.BrowserChallenge == null || !response.Success) return;
        var result = context.Response;
        result.Headers.CacheControl = "no-store";
        result.Cookies.Append(Context, "pending-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)), Cookie());
        if (response.BrowserSessionTicket is { Length: 64 } ticket && ticket.All(char.IsAsciiHexDigit))
        {
            result.Cookies.Append(Ticket, ticket, Cookie(TimeSpan.FromSeconds(60)));
            result.Headers[Header] = "1";
        }
        else
        {
            result.Cookies.Delete(Ticket, Cookie());
            result.Headers[Header] = "unavailable";
        }
    }
}
