using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ruoyu.Study.AdminConsole;

public static class AdminConsoleServiceCollectionExtensions
{
    /// <summary>
    /// Registers a Portal's administration console (ADR-0030): SignaCore hosted login through
    /// ASP.NET Core OpenID Connect with a server-side session, a pre-sign-in gate that
    /// admits only the SignaCore administrator role, and the <see cref="AdminConsoleDefaults.PolicyName"/>
    /// policy for console controllers.
    /// </summary>
    /// <remarks>
    /// The Portal's default authentication scheme (its end-user Bearer scheme) is left alone:
    /// end-user routes never read the console session, and the console policy never reads a
    /// Bearer token — a console request carrying an <c>Authorization</c> header is anonymous.
    /// With the <c>AdminConsole</c> section left blank the Portal still starts and the
    /// console reports that sign-in is unavailable.
    /// </remarks>
    public static IServiceCollection AddAdminConsole(
        this IServiceCollection services, IConfiguration configuration, AdminConsolePortal portal)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(portal);
        if (portal.PathBase.Length > 0 && (!portal.PathBase.StartsWith('/') || portal.PathBase.EndsWith('/')))
            throw new ArgumentException("AdminConsolePortal.PathBase must be empty or start with '/' and not end with '/', for example /teacher.", nameof(portal));

        var section = configuration.GetSection(AdminConsoleDefaults.SectionName);
        services.AddOptions<AdminConsoleOptions>().Bind(section);
        var settings = section.Get<AdminConsoleOptions>() ?? new AdminConsoleOptions();
        var oidc = AdminConsoleOidcConfiguration.Create(settings, configuration["IdentityService:Authority"], portal);
        var secureCookies = oidc?.RedirectUri.Scheme != "http" ? CookieSecurePolicy.Always : CookieSecurePolicy.None;

        services.AddSingleton(portal);
        services.AddSingleton<AdminConsoleNetworkGate>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<AdminConsoleAccessToken>();
        services.AddScoped<AdminConsoleIdentityDirectory>();
        services.AddSingleton<ITicketStore, AdminConsoleTicketStore>();
        services.AddSingleton<AdminConsoleLogoutStore>();
        services.AddAntiforgery(options =>
        {
            options.Cookie.Name = portal.AntiforgeryCookieName;
            options.Cookie.SecurePolicy = secureCookies;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.HeaderName = AdminConsoleDefaults.CsrfHeader;
            options.SuppressReadingTokenFromFormBody = true;
        });

        var authentication = services.AddAuthentication()
            .AddCookie(AdminConsoleDefaults.SessionScheme, options =>
            {
                options.Cookie.Name = portal.SessionCookieName;
                options.Cookie.Path = "/";
                options.Cookie.SecurePolicy = secureCookies;
                options.LoginPath = PathString.Empty;
                options.LogoutPath = PathString.Empty;
                options.SlidingExpiration = false;
            })
            .AddPolicyScheme(AdminConsoleDefaults.AuthenticationScheme, null, options =>
            {
                options.ForwardDefaultSelector = context => context.Request.Headers.ContainsKey("Authorization")
                    ? AdminConsoleDefaults.PresentationScheme
                    : AdminConsoleDefaults.SessionScheme;
                options.ForwardChallenge = AdminConsoleDefaults.PresentationScheme;
                options.ForwardForbid = AdminConsoleDefaults.PresentationScheme;
            })
            .AddScheme<AuthenticationSchemeOptions, AdminConsolePresentationHandler>(AdminConsoleDefaults.PresentationScheme, null);

        services.AddOptions<CookieAuthenticationOptions>(AdminConsoleDefaults.SessionScheme)
            .Configure<ITicketStore, TimeProvider>((options, store, clock) =>
            {
                options.SessionStore = store;
                options.TimeProvider = clock;
            });

        if (oidc is not null)
        {
            services.AddSingleton(oidc);
            services.AddScoped<AdminConsoleOidcEvents>();
            authentication.AddOpenIdConnect(AdminConsoleDefaults.OidcScheme, options => oidc.Configure(options, portal));
        }

        services.AddAuthorization(options => options.AddPolicy(AdminConsoleDefaults.PolicyName, policy => policy
            .AddAuthenticationSchemes(AdminConsoleDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()));

        // A console request whose body cannot be bound answers in the console envelope, not
        // with the framework's ProblemDetails; other routes keep the Portal's own behavior.
        services.PostConfigure<ApiBehaviorOptions>(options =>
        {
            var portalFactory = options.InvalidModelStateResponseFactory;
            options.InvalidModelStateResponseFactory = context =>
                context.HttpContext.Request.Path.StartsWithSegments(portal.ApiPrefix, StringComparison.OrdinalIgnoreCase)
                    ? AdminConsoleResults.Invalid("提交的内容格式不正确，请刷新后重试")
                    : portalFactory(context);
        });

        // Hosting diagnostics and OIDC events can include protocol values in URLs. Portal
        // Serilog configurations also filter these categories.
        services.AddLogging(logging =>
        {
            logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None);
            logging.AddFilter("Microsoft.AspNetCore.Authentication.OpenIdConnect", LogLevel.None);
        });
        return services;
    }
}
