using System.Security.Claims;
using System.Net;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace Ruoyu.Study.AdminConsole.Tests;

/// <summary>
/// A minimal Portal: a default Bearer scheme for end-user routes (as every Portal has), the
/// console registered beside it, one console API route and one end-user route.
/// </summary>
internal sealed class ConsoleHost : IAsyncDisposable
{
    internal static readonly AdminConsolePortal Portal = new("Test.ConsoleSession", "Test.ConsoleCsrf", "/console/");
    private readonly WebApplication _app;

    private readonly string _pathBase;

    private ConsoleHost(WebApplication app, string pathBase, FakeAuthority authority) => (_app, _pathBase, Authority) = (app, pathBase, authority);

    internal FakeAuthority Authority { get; }

    /// <param name="pathBase">The public prefix the Portal is served under, as Teacher Portal's <c>/teacher</c>.</param>
    internal static async Task<ConsoleHost> StartAsync(bool configured = true, string pathBase = "",
        string[]? allowedNetworks = null, string? remoteAddress = "192.168.50.10", bool useMiddleware = true, bool providerLogout = true, bool registerLogoutReturn = true)
    {
        var portal = pathBase.Length == 0 ? Portal : Portal with { LandingPath = pathBase + "/console/", PathBase = pathBase };
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var settings = new Dictionary<string, string?> { ["IdentityService:Authority"] = FakeAuthority.Issuer };
        var networks = allowedNetworks ?? ["192.168.0.0/16"];
        for (var index = 0; index < networks.Length; index++)
            settings[$"AdminConsole:AllowedNetworks:{index}"] = networks[index];
        if (configured)
        {
            settings["AdminConsole:ClientId"] = FakeAuthority.ClientId;
            settings["AdminConsole:ClientSecret"] = FakeAuthority.Secret;
            settings["AdminConsole:RedirectUri"] = FakeAuthority.Origin + pathBase + "/api/console/auth/callback";
            if (registerLogoutReturn)
                settings["AdminConsole:PostLogoutRedirectUri"] = FakeAuthority.Origin + pathBase + "/api/console/auth/logout/return";
        }
        builder.Configuration.AddInMemoryCollection(settings);

        builder.Services.AddAuthentication("Bearer")
            .AddScheme<AuthenticationSchemeOptions, EndUserBearerHandler>("Bearer", null);
        // Every Portal requires an authenticated user by default (RuoyuJwtBearerExtensions).
        builder.Services.AddAuthorization(options => options.FallbackPolicy =
            new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddAdminConsole(builder.Configuration, portal);
        var authority = new FakeAuthority { SupportsLogout = providerLogout };
        builder.Services.Configure<OpenIdConnectOptions>(AdminConsoleDefaults.OidcScheme, options =>
            options.BackchannelHttpHandler = authority);

        var app = builder.Build();
        var host = new ConsoleHost(app, pathBase, authority);
        app.Use((context, next) =>
        {
            context.Connection.RemoteIpAddress = remoteAddress is null ? null : IPAddress.Parse(remoteAddress);
            return next(context);
        });
        if (useMiddleware) app.UseAdminConsole();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapAdminConsoleAuth();
        app.MapGet(pathBase + "/api/console/whoami", (ClaimsPrincipal user) => Results.Ok(new { name = user.FindFirst("nickname")?.Value }))
            .RequireAuthorization(AdminConsoleDefaults.PolicyName);
        app.MapGet(pathBase + "/api/console/token", async (HttpContext context, AdminConsoleAccessToken token) => Results.Ok(new { token = await token.GetAsync(context) }))
            .RequireAuthorization(AdminConsoleDefaults.PolicyName);
        app.MapPost(pathBase + "/api/console/echo", () => Results.Ok(new { ok = true }))
            .RequireAuthorization(AdminConsoleDefaults.PolicyName);
        app.MapGet("/api/me", (ClaimsPrincipal user) => Results.Ok(new { name = user.Identity!.Name }))
            .RequireAuthorization();
        await app.StartAsync();
        return host;
    }

    internal HttpClient Browser()
    {
        var client = _app.GetTestServer().CreateClient();
        client.BaseAddress = new Uri(FakeAuthority.Origin);
        return client;
    }

    /// <summary>Runs start and callback; returns the callback response and the browser's cookies.</summary>
    internal async Task<(HttpResponseMessage Callback, string Cookies)> SignInAsync(HttpClient browser, string? role, string? returnUrl = null)
    {
        returnUrl ??= _pathBase + "/console/";
        var start = await browser.GetAsync(_pathBase + "/api/console/auth/start?returnUrl=" + Uri.EscapeDataString(returnUrl));
        if (start.Headers.Location is not { } location || !location.IsAbsoluteUri || !location.AbsoluteUri.StartsWith(FakeAuthority.Issuer, StringComparison.Ordinal))
            return (start, string.Empty);
        var query = QueryHelpers.ParseQuery(location.Query).ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
        var binding = Cookies(start);
        var callback = QueryHelpers.AddQueryString(_pathBase + "/api/console/auth/callback", new Dictionary<string, string?>
        {
            ["code"] = Authority.Code(query, role), ["state"] = query["state"], ["iss"] = FakeAuthority.Issuer
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, callback);
        if (binding.Length > 0) request.Headers.Add("Cookie", binding);
        var response = await browser.SendAsync(request);
        return (response, Cookies(response));
    }

    internal static string Cookies(HttpResponseMessage response) =>
        string.Join("; ", response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.Select(value => value.Split(';')[0]).Where(value => !value.EndsWith('='))
            : []);

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        Authority.Dispose();
    }

    /// <summary>Stands in for a Portal's end-user JWT scheme: only "Bearer end-user" authenticates.</summary>
    private sealed class EndUserBearerHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(Request.Headers.Authorization.ToString() == "Bearer end-user"
                ? AuthenticateResult.Success(new AuthenticationTicket(
                    new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "student")], Scheme.Name)), Scheme.Name))
                : AuthenticateResult.NoResult());
    }
}
