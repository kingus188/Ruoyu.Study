using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Ruoyu.Study.AdminConsole.Tests;

public sealed class HostedLoginTests
{
    [Fact]
    public async Task Administrator_SignsIn_AndReachesConsoleApi()
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();

        var (callback, cookies) = await host.SignInAsync(browser, "admin");

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/console/", callback.Headers.Location!.OriginalString);
        Assert.Contains(ConsoleHost.Portal.SessionCookieName + "=", cookies);

        var session = await GetJsonAsync(browser, "/api/console/auth/session", cookies);
        Assert.True(session.GetProperty("success").GetBoolean());
        Assert.True(session.GetProperty("data").GetProperty("authenticated").GetBoolean());
        Assert.Equal("fake-name", session.GetProperty("data").GetProperty("displayName").GetString());

        using var whoami = await SendAsync(browser, HttpMethod.Get, "/api/console/whoami", cookies);
        Assert.Equal(HttpStatusCode.OK, whoami.StatusCode);
        Assert.Equal("no-store", whoami.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task AccessToken_IsReadFromTheServerSideSession()
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();
        var (_, cookies) = await host.SignInAsync(browser, "admin");

        var signedIn = await GetJsonAsync(browser, "/api/console/token", cookies);
        var token = signedIn.GetProperty("token").GetString();

        // The console's own access token: its audience is the console application.
        Assert.False(string.IsNullOrEmpty(token));
        var payload = JsonDocument.Parse(Base64Url(token!.Split('.')[1])).RootElement;
        Assert.Equal("admin", payload.GetProperty("role").GetString());
        Assert.Equal(FakeAuthority.ClientId, payload.GetProperty("aud").GetString());

        // A forged session key is no session at all.
        using var forged = await SendAsync(browser, HttpMethod.Get, "/api/console/token", ConsoleHost.Portal.SessionCookieName + "=forged");
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
    }

    private static byte[] Base64Url(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '='));
    }

    [Fact]
    public async Task PortalUnderAPathBase_KeepsTheWholeConsoleUnderIt()
    {
        // Teacher Portal is served under /teacher; its proxy forwards console routes unstripped.
        await using var host = await ConsoleHost.StartAsync(pathBase: "/teacher");
        using var browser = host.Browser();

        var (callback, cookies) = await host.SignInAsync(browser, "admin");
        using var whoami = await SendAsync(browser, HttpMethod.Get, "/teacher/api/console/whoami", cookies);
        using var write = await SendAsync(browser, HttpMethod.Post, "/teacher/api/console/echo", cookies);
        using var foreign = await browser.GetAsync("/teacher/api/console/auth/start?returnUrl=%2Fconsole%2F");

        Assert.Equal("/teacher/console/", callback.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, whoami.StatusCode);
        Assert.Equal("no-store", whoami.Headers.CacheControl!.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal("/teacher/console/?authError=sign_in_failed", foreign.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("teacher")]
    [InlineData("Admin")]
    [InlineData(null)]
    public async Task NonAdministrator_IsDenied_WithoutSession(string? role)
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();

        var (callback, cookies) = await host.SignInAsync(browser, role);

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/console/?authError=denied", callback.Headers.Location!.OriginalString);
        Assert.DoesNotContain(ConsoleHost.Portal.SessionCookieName + "=", cookies);
    }

    [Fact]
    public async Task ReturnUrl_OtherThanConsolePage_IsRejected()
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();

        var (start, _) = await host.SignInAsync(browser, "admin", returnUrl: "/students");

        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal("/console/?authError=sign_in_failed", start.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task ConsoleApi_WithoutSession_Answers401Json()
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();

        using var response = await SendAsync(browser, HttpMethod.Get, "/api/console/whoami");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.Equal("unauthorized", body.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task ConsoleApi_IgnoresSession_WhenAuthorizationHeaderIsPresent()
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();
        var (_, cookies) = await host.SignInAsync(browser, "admin");

        using var bearerOnly = await SendAsync(browser, HttpMethod.Get, "/api/console/whoami", bearer: "end-user");
        using var both = await SendAsync(browser, HttpMethod.Get, "/api/console/whoami", cookies, bearer: "end-user");
        using var session = await SendAsync(browser, HttpMethod.Get, "/api/console/auth/session", cookies, bearer: "end-user");

        Assert.Equal(HttpStatusCode.Unauthorized, bearerOnly.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, both.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
    }

    [Fact]
    public async Task EndUserRoutes_DoNotAcceptConsoleSession()
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();
        var (_, cookies) = await host.SignInAsync(browser, "admin");

        using var withSession = await SendAsync(browser, HttpMethod.Get, "/api/me", cookies);
        using var withBearer = await SendAsync(browser, HttpMethod.Get, "/api/me", bearer: "end-user");

        Assert.Equal(HttpStatusCode.Unauthorized, withSession.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withBearer.StatusCode);
    }

    [Fact]
    public async Task ConsoleWrite_RequiresCsrfToken()
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();
        var (_, cookies) = await host.SignInAsync(browser, "admin");

        using var missing = await SendAsync(browser, HttpMethod.Post, "/api/console/echo", cookies);
        Assert.Equal(HttpStatusCode.Forbidden, missing.StatusCode);
        Assert.Equal("csrf_invalid", (await missing.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errorCode").GetString());

        var (token, csrfCookies) = await CsrfAsync(browser, cookies);
        using var valid = await SendAsync(browser, HttpMethod.Post, "/api/console/echo", cookies + "; " + csrfCookies, csrf: token);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);

        using var wrong = await SendAsync(browser, HttpMethod.Post, "/api/console/echo", cookies + "; " + csrfCookies, csrf: token + "x");
        Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
    }

    [Fact]
    public async Task Logout_EndsTheSession()
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();
        var (_, cookies) = await host.SignInAsync(browser, "admin");
        var (token, csrfCookies) = await CsrfAsync(browser, cookies);

        using var logout = await SendAsync(browser, HttpMethod.Post, "/api/console/auth/logout", cookies + "; " + csrfCookies, csrf: token);

        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        var body = await logout.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("data").GetProperty("logoutUrl").ValueKind);
        using var after = await SendAsync(browser, HttpMethod.Get, "/api/console/whoami", cookies);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task Unconfigured_PortalStarts_AndSignInIsUnavailable()
    {
        await using var host = await ConsoleHost.StartAsync(configured: false);
        using var browser = host.Browser();

        using var start = await browser.GetAsync("/api/console/auth/start?returnUrl=%2Fconsole%2F");
        var session = await GetJsonAsync(browser, "/api/console/auth/session");
        using var api = await SendAsync(browser, HttpMethod.Get, "/api/console/whoami");

        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal("/console/?authError=unavailable", start.Headers.Location!.OriginalString);
        Assert.False(session.GetProperty("data").GetProperty("authenticated").GetBoolean());
        Assert.False(session.GetProperty("data").GetProperty("requiresReauthentication").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, api.StatusCode);
    }

    [Fact]
    public async Task AntiforgeryCookie_KeepsThePackageProfile_UnderThePortalsOwnName()
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();

        using var response = await SendAsync(browser, HttpMethod.Get, "/api/console/auth/csrf");

        var cookie = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith(ConsoleHost.Portal.AntiforgeryCookieName + "=", StringComparison.Ordinal));
        // The redirect URI is https, so the package's Secure, SameSite=Strict profile applies.
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("https")]
    [InlineData("http,https")]
    public async Task BehindProxy_ForwardedHttpsLetsAntiforgeryRun(string forwardedProto)
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();
        // The Portal API receives plain HTTP from its Web nginx.
        browser.BaseAddress = new Uri("http://portal.example.test");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/console/auth/csrf");
        request.Headers.Add("X-Forwarded-Proto", forwardedProto);
        using var response = await browser.SendAsync(request);

        // Without the header the package's antiforgery refuses its Secure profile over plain HTTP.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<(string Token, string Cookies)> CsrfAsync(HttpClient browser, string cookies)
    {
        using var response = await SendAsync(browser, HttpMethod.Get, "/api/console/auth/csrf", cookies);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (body.GetProperty("token").GetString()!, ConsoleHost.Cookies(response));
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient browser, string path, string? cookies = null)
    {
        using var response = await SendAsync(browser, HttpMethod.Get, path, cookies);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient browser, HttpMethod method, string path,
        string? cookies = null, string? bearer = null, string? csrf = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (!string.IsNullOrEmpty(cookies)) request.Headers.Add("Cookie", cookies);
        if (bearer is not null) request.Headers.Add("Authorization", "Bearer " + bearer);
        if (csrf is not null) request.Headers.Add("X-SignaCore-CSRF", csrf);
        if (method == HttpMethod.Post) request.Content = JsonContent.Create(new { });
        return browser.SendAsync(request);
    }
}
