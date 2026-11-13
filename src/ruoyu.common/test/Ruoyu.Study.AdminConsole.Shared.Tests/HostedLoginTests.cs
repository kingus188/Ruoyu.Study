using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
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

    [Theory]
    [InlineData("")]
    [InlineData("/teacher")]
    [InlineData("/assistant")]
    public async Task Administrator_SignsInAndOutWithStandardOidc(string prefix)
    {
        await using var host = await ConsoleHost.StartAsync(pathBase: prefix);
        using var browser = host.Browser();
        var auth = prefix + "/api/console/auth";
        var landing = prefix + "/console/";
        var (callback, cookies) = await host.SignInAsync(browser, "admin");
        using (callback) Assert.Equal(landing, callback.Headers.Location?.OriginalString);
        var (token, csrfCookies) = await CsrfAsync(browser, cookies, auth);
        var cookieHeader = cookies + "; " + csrfCookies;

        using var rejected = await SendAsync(browser, HttpMethod.Post, auth + "/logout", cookieHeader, csrf: token + "x");
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal("csrf_rejected", (await rejected.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("outcome").GetString());
        using var stillSignedIn = await SendAsync(browser, HttpMethod.Get, prefix + "/api/console/whoami", cookies);
        Assert.Equal(HttpStatusCode.OK, stillSignedIn.StatusCode);

        using var logout = await SendAsync(browser, HttpMethod.Post, auth + "/logout", cookieHeader, csrf: token);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        Assert.Null(logout.Headers.Location);
        var body = await logout.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("success").GetBoolean());
        var continuation = body.GetProperty("data").GetProperty("logoutUrl").GetString();
        Assert.Equal(auth + "/logout/continue", continuation);
        var logoutCookie = ConsoleHost.Cookies(logout);

        using var after = await SendAsync(browser, HttpMethod.Get, prefix + "/api/console/whoami", cookies);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        using var anonymous = await SendAsync(browser, HttpMethod.Get, continuation!);
        Assert.Equal(landing + "?authError=logout_failed", anonymous.Headers.Location?.OriginalString);
        using var upstream = await SendAsync(browser, HttpMethod.Get, continuation!, logoutCookie);
        var target = upstream.Headers.Location!;
        Assert.Equal(FakeAuthority.Issuer + "/oauth2/session/end", target.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(target.Query);
        Assert.Equal(FakeAuthority.Origin + auth + "/logout/return", query["post_logout_redirect_uri"]);
        Assert.NotEmpty(query["id_token_hint"].ToString());

        var returnPath = QueryHelpers.AddQueryString(auth + "/logout/return", "state", query["state"].ToString());
        using var invalidReturn = await SendAsync(browser, HttpMethod.Get, returnPath);
        Assert.Equal(landing + "?authError=logout_failed", invalidReturn.Headers.Location?.OriginalString);
        using var returned = await SendAsync(browser, HttpMethod.Get, returnPath, logoutCookie);
        Assert.Equal(landing, returned.Headers.Location?.OriginalString);
        using var replay = await SendAsync(browser, HttpMethod.Get, returnPath, logoutCookie);
        Assert.Equal(landing + "?authError=logout_failed", replay.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Logout_WithoutRegisteredReturn_StillStartsProviderLogout()
    {
        await using var host = await ConsoleHost.StartAsync(registerLogoutReturn: false);
        using var browser = host.Browser();
        var (_, cookies) = await host.SignInAsync(browser, "admin");
        var (token, csrfCookies) = await CsrfAsync(browser, cookies);

        using var logout = await SendAsync(browser, HttpMethod.Post, "/api/console/auth/logout", cookies + "; " + csrfCookies, csrf: token);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        using var continuation = await SendAsync(browser, HttpMethod.Get, "/api/console/auth/logout/continue", ConsoleHost.Cookies(logout));
        Assert.Equal(HttpStatusCode.Redirect, continuation.StatusCode);
        var query = QueryHelpers.ParseQuery(continuation.Headers.Location!.Query);
        Assert.False(query.ContainsKey("post_logout_redirect_uri"));
        Assert.NotEmpty(query["id_token_hint"].ToString());
    }

    [Fact]
    public async Task Logout_WithoutProviderEndpoint_StillRevokesLocalSession()
    {
        await using var host = await ConsoleHost.StartAsync(providerLogout: false);
        using var browser = host.Browser();
        var (_, cookies) = await host.SignInAsync(browser, "admin");
        var (token, csrfCookies) = await CsrfAsync(browser, cookies);

        using var logout = await SendAsync(browser, HttpMethod.Post, "/api/console/auth/logout", cookies + "; " + csrfCookies, csrf: token);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        var body = await logout.Content.ReadFromJsonAsync<JsonElement>();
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
    public async Task AntiforgeryCookie_UsesThePortalNameAndSecureProfile()
    {
        await using var host = await ConsoleHost.StartAsync();
        using var browser = host.Browser();

        using var response = await SendAsync(browser, HttpMethod.Get, "/api/console/auth/csrf");

        var cookie = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith(ConsoleHost.Portal.AntiforgeryCookieName + "=", StringComparison.Ordinal));
        // The redirect URI is https, so the Secure, SameSite=Strict profile applies.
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

        // Without the header antiforgery refuses its Secure profile over plain HTTP.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<(string Token, string Cookies)> CsrfAsync(HttpClient browser, string cookies, string auth = "/api/console/auth")
    {
        using var response = await SendAsync(browser, HttpMethod.Get, auth + "/csrf", cookies);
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
