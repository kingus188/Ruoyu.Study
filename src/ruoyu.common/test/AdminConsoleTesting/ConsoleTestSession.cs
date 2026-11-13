using System.Security.Claims;
using System.Net;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.AdminConsole;

namespace Ruoyu.Study.AdminConsole.Testing;

/// <summary>
/// Lets a Portal's controller tests act as a signed-in console administrator without running
/// SignaCore hosted login, which Ruoyu.Study.AdminConsole.Shared.Tests covers end to end. A
/// request carrying <see cref="Header"/> is authenticated by a test scheme; every other request
/// keeps the real console scheme, so anonymous and Bearer behavior stay as in production.
/// </summary>
internal static class ConsoleTestSession
{
    public const string AccessToken = "admin-access-token-canary";
    public const string Header = "X-Test-Console-Admin";
    private const string SchemeName = "ConsoleTestAdmin";

    public static IServiceCollection AddConsoleTestSession(this IServiceCollection services)
    {
        services.AddConsoleTestNetwork();
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, Handler>(SchemeName, null);
        services.PostConfigure<PolicySchemeOptions>(AdminConsoleDefaults.AuthenticationScheme, options =>
        {
            var real = options.ForwardDefaultSelector!;
            options.ForwardDefaultSelector = context => context.Request.Headers.ContainsKey(Header) ? SchemeName : real(context);
        });
        return services;
    }

    public static IServiceCollection AddConsoleTestNetwork(this IServiceCollection services)
    {
        services.PostConfigure<AdminConsoleOptions>(options => options.AllowedNetworks = ["192.168.0.0/16"]);
        services.AddSingleton<IStartupFilter, TestNetwork>();
        return services;
    }

    private sealed class TestNetwork : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, continuation) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse("192.168.50.10");
                return continuation(context);
            });
            next(app);
        };
    }

    public static HttpRequestMessage AsAdmin(this HttpRequestMessage request)
    {
        request.Headers.Add(Header, "admin");
        return request;
    }

    private sealed class Handler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity([new Claim("sub", "console-admin"), new Claim("name", "测试管理员")], SchemeName);
            var properties = new AuthenticationProperties();
            var portal = Context.RequestServices.GetRequiredService<AdminConsolePortal>();
            if (Request.Cookies.ContainsKey(portal.SessionCookieName))
                properties.StoreTokens([new AuthenticationToken { Name = "access_token", Value = AccessToken }]);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), properties, SchemeName)));
        }
    }
}
