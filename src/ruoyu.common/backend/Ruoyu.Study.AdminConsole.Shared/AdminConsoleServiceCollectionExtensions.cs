using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SignaCore.Client.AspNetCore;

namespace Ruoyu.Study.AdminConsole;

public static class AdminConsoleServiceCollectionExtensions
{
    /// <summary>
    /// Registers a Portal's administration console (ADR-0030): SignaCore hosted login through
    /// <c>SignaCore.Client.AspNetCore</c> with a server-side session, a pre-sign-in gate that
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
        var authority = Blank(settings.Authority) ?? Blank(configuration["IdentityService:Authority"]);

        services.AddSingleton(portal);
        services.AddSingleton<AdminConsoleNetworkGate>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<AdminConsoleAccessToken>();
        services.AddScoped<AdminConsoleIdentityDirectory>();
        services.AddSignaCoreHostedLogin(options =>
        {
            // Without a console application the Portal still starts; start answers unavailable.
            options.AllowUnconfiguredStartup = true;
            options.Authority = authority;
            options.ClientId = Blank(settings.ClientId);
            options.ClientSecret = Blank(settings.ClientSecret);
            options.RedirectUri = Blank(settings.RedirectUri);
            options.PostLogoutRedirectUri = Blank(settings.PostLogoutRedirectUri);
            options.PostLogoutReturnPath = portal.LandingPath;
            options.Scope = "openid profile";
            options.SessionCookieName = portal.SessionCookieName;
            // A completed sign-in may only land on the console page.
            options.ReturnUrlValidator = returnUrl =>
                string.Equals(returnUrl, portal.LandingPath, StringComparison.Ordinal) ? returnUrl : null;
            options.ResponseWriter = new AdminConsoleResponseWriter(portal);
        });
        services.AddOptions<SignaCoreHostedLoginOptions>()
            .PostConfigure<IOptionsMonitor<AdminConsoleOptions>>((options, consoleOptions) =>
                options.PreSignInAuthorizationDecision = new AdminConsoleRoleGate(consoleOptions));

        // Every Portal on one origin would otherwise share the package's antiforgery cookie name;
        // each console names its own. Secure, SameSite and the path stay the package's profile,
        // which follows the redirect URI's scheme.
        services.PostConfigure<AntiforgeryOptions>(options =>
        {
            options.Cookie.Name = portal.AntiforgeryCookieName;
            options.HeaderName = SignaCoreHostedLoginDefaults.AntiforgeryHeaderName;
        });

        services.AddAuthentication()
            .AddPolicyScheme(AdminConsoleDefaults.AuthenticationScheme, null, options =>
            {
                options.ForwardDefaultSelector = context => context.Request.Headers.ContainsKey("Authorization")
                    ? AdminConsoleDefaults.PresentationScheme
                    : SignaCoreHostedLoginDefaults.SessionAuthenticationScheme;
                options.ForwardChallenge = AdminConsoleDefaults.PresentationScheme;
                options.ForwardForbid = AdminConsoleDefaults.PresentationScheme;
            })
            .AddScheme<AuthenticationSchemeOptions, AdminConsolePresentationHandler>(AdminConsoleDefaults.PresentationScheme, null);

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

        // Hosting diagnostics would log the callback's raw query string (code and state). This
        // filter covers Microsoft.Extensions.Logging hosts; a Serilog host needs its own
        // override for the same category (User Portal sets it in appsettings.json).
        services.AddLogging(logging => logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None));
        return services;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
