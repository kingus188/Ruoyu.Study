using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

public sealed class BrowserSessionTests
{
    [Theory]
    [InlineData("https://issuer.example", true)]
    [InlineData("https://other.example", false)]
    public void BindsOnlySameOriginAndNeverSerializesTicket(string origin, bool allowed)
    {
        using var services = new ServiceCollection().Configure<IdentitySmsSettings>(s =>
            s.Authority = "https://issuer.example").BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Headers.Origin = origin;
        http.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        http.Request.Headers["X-Browser-Session"] = "1";
        http.Request.Headers.Cookie = "__Host-sso-proof=" + new string('A', 64);
        var bound = BrowserSession.Bind(http, IdentityTokenRequest.ForPassword("name", "example", "client"));
        Assert.Equal(allowed, bound.BrowserChallenge != null);
        var response = new IdentityTokenResponse { BrowserSessionTicket = new string('C', 64), Success = true };
        BrowserSession.Complete(http, bound, response);
        Assert.Equal(allowed, http.Response.Headers.SetCookie.ToString().Contains("__Host-sso-ticket="));
        Assert.DoesNotContain(response.BrowserSessionTicket, System.Text.Json.JsonSerializer.Serialize(response));
        Assert.DoesNotContain(response.BrowserSessionTicket, response.ToString());
    }
}
