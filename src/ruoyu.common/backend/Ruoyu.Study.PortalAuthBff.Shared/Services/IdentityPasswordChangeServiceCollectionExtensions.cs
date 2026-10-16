using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public static class IdentityPasswordChangeServiceCollectionExtensions
{
    public static IServiceCollection AddIdentityPasswordChange(this IServiceCollection services)
    {
        services.AddSingleton<IIdentityPasswordChangeClient, IdentityPasswordChangeClient>();
        services.AddHttpClient(IdentityPasswordChangeClient.HttpClientName, client =>
            client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false
            })
            .RemoveAllLoggers();
        return services;
    }
}
