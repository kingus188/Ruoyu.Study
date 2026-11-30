using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.Student.Service;

public static class MistakeIntegrationAuthorization
{
    public const string Scheme = "MistakeService";
    public static IServiceCollection AddMistakeIntegrationAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(MistakeIntegrationTrust.Read(configuration));
        services.AddAuthentication(Scheme)
            .AddScheme<AuthenticationSchemeOptions, MistakeServiceAuthenticationHandler>(Scheme, _ => { });
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = null;
            foreach (var scope in new[] { "uploads.scan", "uploads.return", "uploads.remove", "accounts.read", "uploads.snapshot", "uploads.handoff", "originals.hold" })
                options.AddPolicy(Policy(scope), policy => policy.AddAuthenticationSchemes(Scheme)
                    .RequireAuthenticatedUser().RequireAssertion(context => context.User.FindAll("scope")
                        .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                        .Contains(scope, StringComparer.Ordinal)));
        });
        return services;
    }

    public static RouteHandlerBuilder RequireMistakeScope(this RouteHandlerBuilder endpoint,
        IServiceProvider services, string scope, bool always = false)
    {
        if (always || services.GetService<MistakeIntegrationTrust>()?.RequireAuthentication == true)
            endpoint.RequireAuthorization(Policy(scope));
        return endpoint;
    }

    private static string Policy(string scope) => "MistakeService:" + scope;
}
