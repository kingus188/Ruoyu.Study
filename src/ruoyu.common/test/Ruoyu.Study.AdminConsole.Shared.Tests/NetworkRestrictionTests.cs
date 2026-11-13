using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Ruoyu.Study.AdminConsole.Tests;

public sealed class NetworkRestrictionTests
{
    [Theory]
    [InlineData(null, "192.168.1.10", null, false)]
    [InlineData("", "127.0.0.1", null, false)]
    [InlineData("192.168.0.0/16", "192.168.0.0", null, true)]
    [InlineData("192.168.0.0/16", "192.168.255.255", null, true)]
    [InlineData("192.168.0.0/16", "192.169.0.1", null, false)]
    [InlineData("192.168.0.0/16", "::ffff:192.168.1.2", null, true)]
    [InlineData("::ffff:192.168.0.0/112", "192.168.1.2", null, true)]
    [InlineData("2001:db8::/32", "2001:db8:1::1", null, true)]
    [InlineData("2001:db8::/32", "2001:db9::1", null, false)]
    [InlineData("192.168.1.2/32", "192.168.1.2", null, true)]
    [InlineData("192.168.1.2/32", "192.168.1.3", null, false)]
    [InlineData("::1/128", "::1", null, true)]
    [InlineData("192.168.0.0/16", "127.0.0.1", null, false)]
    [InlineData("192.168.0.0/16", "172.17.0.1", null, false)]
    [InlineData("192.168.0.0/16", "172.18.0.5", "192.168.1.2, 172.17.0.1", true)]
    [InlineData("192.168.0.0/16", "127.0.0.1", "192.168.1.2", true)]
    [InlineData("192.168.0.0/16", "::1", "::ffff:192.168.1.2", true)]
    [InlineData("192.168.0.0/16", "10.0.0.2", " 192.168.1.2 , 10.0.0.1", true)]
    [InlineData("2001:db8::/32", "fd00::2", "2001:db8::2, fd00::1", true)]
    [InlineData("192.168.0.0/16", "192.168.1.3", "203.0.113.8, 192.168.1.2", false)]
    [InlineData("192.168.0.0/16", "172.18.0.2", "192.168.1.10, 203.0.113.8, 172.17.0.1", false)]
    [InlineData("192.168.0.0/16", "172.18.0.2", "192.168.1.10, invalid", false)]
    [InlineData("192.168.0.0/16", "203.0.113.8", "192.168.1.2", false)]
    [InlineData("203.0.113.8/32", "203.0.113.8", "192.168.1.2", true)]
    [InlineData("192.168.0.0/16", "192.168.1.3", "", false)]
    [InlineData("192.168.0.0/16", "192.168.1.3", ",192.168.1.2", false)]
    [InlineData("192.168.0.0/16", "192.168.1.3", "unknown,192.168.1.2", false)]
    [InlineData("192.168.0.0/16", "192.168.1.3", "192.168.1.2:8001", false)]
    [InlineData("192.168.0.0/16", null, "192.168.1.2", false)]
    [InlineData("192.168.0.0/16;invalid", "192.168.1.2", null, false)]
    [InlineData("192.168.0.0/16;", "192.168.1.2", null, false)]
    [InlineData("192.168.1.10/24", "192.168.1.2", null, true)]
    [InlineData("192.168.0.0/33", "192.168.1.2", null, false)]
    [InlineData("::/129", "::1", null, false)]
    public void CidrAndOriginResolution_FailClosed(string? networks, string? remote, string? forwarded, bool allowed)
    {
        var gate = new AdminConsoleNetworkGate(Options.Create(new AdminConsoleOptions
        {
            AllowedNetworks = networks?.Split(';') ?? []
        }), NullLogger<AdminConsoleNetworkGate>.Instance);
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = remote is null ? null : IPAddress.Parse(remote);
        if (forwarded is not null) context.Request.Headers["X-Forwarded-For"] = forwarded;
        Assert.Equal(allowed, gate.IsAllowed(context));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/teacher")]
    [InlineData("/assistant")]
    public async Task MissingAllowlist_RejectsAllConsoleRoutes_WithoutAffectingEndUsers(string pathBase)
    {
        await using var host = await ConsoleHost.StartAsync(pathBase: pathBase, allowedNetworks: []);
        using var browser = host.Browser();
        foreach (var path in new[] { "/whoami", "/echo", "/unknown", "/auth/start", "/auth/callback", "/auth/session", "/auth/csrf", "/auth/logout", "/auth/logout/return", "/auth/logout/continue", "/auth/signin-failed" })
        {
            using var request = new HttpRequestMessage(path is "/echo" or "/auth/logout" ? HttpMethod.Post : HttpMethod.Get,
                pathBase + "/api/console" + path);
            request.Headers.Add("Cookie", ConsoleHost.Portal.SessionCookieName + "=canary-session");
            using var response = await browser.SendAsync(request);
            await AssertUnavailableAsync(response);
        }
        using var endUser = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        endUser.Headers.Authorization = new("Bearer", "end-user");
        using var normal = await browser.SendAsync(endUser);
        Assert.Equal(HttpStatusCode.OK, normal.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/teacher")]
    [InlineData("/assistant")]
    public async Task AuthMapping_ProtectsEveryOidcEndpoint_WithoutBoundaryMiddleware(string pathBase)
    {
        await using var host = await ConsoleHost.StartAsync(pathBase: pathBase, remoteAddress: "203.0.113.8", useMiddleware: false);
        using var browser = host.Browser();
        foreach (var path in new[] { "start", "callback", "session", "csrf", "logout", "logout/return", "logout/continue", "signin-failed" })
        {
            using var request = new HttpRequestMessage(path == "logout" ? HttpMethod.Post : HttpMethod.Get,
                pathBase + "/api/console/auth/" + path);
            using var response = await browser.SendAsync(request);
            await AssertUnavailableAsync(response);
        }
    }

    [Theory]
    [InlineData("192.168.1.10, 172.17.0.1", true)]
    [InlineData("203.0.113.8, 192.168.1.10", false)]
    [InlineData("invalid, 192.168.1.10", false)]
    public async Task PrivateProxy_UsesTheOrigin_ForLoginAndApi(string forwarded, bool allowed)
    {
        await using var host = await ConsoleHost.StartAsync(remoteAddress: "172.18.0.2");
        using var browser = host.Browser();
        browser.DefaultRequestHeaders.Add("X-Forwarded-For", forwarded);
        using var session = await browser.GetAsync("/api/console/auth/session");
        using var api = await browser.GetAsync("/api/console/whoami");
        if (allowed)
        {
            Assert.Equal(HttpStatusCode.OK, session.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, api.StatusCode);
            var (callback, _) = await host.SignInAsync(browser, "admin");
            Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
            Assert.Equal("/console/", callback.Headers.Location!.OriginalString);
        }
        else
        {
            await AssertUnavailableAsync(session);
            await AssertUnavailableAsync(api);
        }
    }

    [Fact]
    public async Task ExistingAdministratorSession_CannotBypassNetworkGate_OrLogoutFromDeniedNetwork()
    {
        await using var host = await ConsoleHost.StartAsync(remoteAddress: "172.18.0.2");
        using var browser = host.Browser();
        browser.DefaultRequestHeaders.Add("X-Forwarded-For", "192.168.50.10");
        var (callback, cookies) = await host.SignInAsync(browser, "admin");
        using (callback) Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        browser.DefaultRequestHeaders.Add("Cookie", cookies);
        using var initial = await browser.GetAsync("/api/console/whoami");
        Assert.Equal(HttpStatusCode.OK, initial.StatusCode);

        browser.DefaultRequestHeaders.Remove("X-Forwarded-For");
        browser.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.8");
        using var deniedApi = await browser.GetAsync("/api/console/whoami");
        using var deniedSession = await browser.GetAsync("/api/console/auth/session");
        using var deniedLogout = await browser.PostAsync("/api/console/auth/logout", null);
        await AssertUnavailableAsync(deniedApi);
        await AssertUnavailableAsync(deniedSession);
        await AssertUnavailableAsync(deniedLogout);

        browser.DefaultRequestHeaders.Remove("X-Forwarded-For");
        browser.DefaultRequestHeaders.Add("X-Forwarded-For", "192.168.50.10");
        using var restored = await browser.GetAsync("/api/console/whoami");
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
    }

    [Theory]
    [InlineData("192.168.0.0/16,")]
    [InlineData("192.168.0.0/16,invalid")]
    public async Task MalformedBoundConfiguration_DisablesOnlyConsole(string networks)
    {
        await using var host = await ConsoleHost.StartAsync(allowedNetworks: networks.Split(','));
        using var browser = host.Browser();
        using var console = await browser.GetAsync("/api/console/auth/start");
        await AssertUnavailableAsync(console);
        browser.DefaultRequestHeaders.Authorization = new("Bearer", "end-user");
        using var normal = await browser.GetAsync("/api/me");
        Assert.Equal(HttpStatusCode.OK, normal.StatusCode);
    }

    private static async Task AssertUnavailableAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Null(response.Headers.Location);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Equal("sign_in_unavailable", body.GetProperty("errorCode").GetString());
    }
}
