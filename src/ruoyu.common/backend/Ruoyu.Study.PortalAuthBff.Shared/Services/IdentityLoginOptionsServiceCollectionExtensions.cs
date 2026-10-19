using System.Net;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public static class IdentityLoginOptionsServiceCollectionExtensions
{
    public static IServiceCollection AddIdentityLoginOptions(this IServiceCollection services)
    {
        services.AddSingleton<IIdentityLoginOptionsClient, IdentityLoginOptionsClient>();
        services.AddHttpClient(IdentityLoginOptionsClient.HttpClientName, client =>
            client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                AutomaticDecompression = DecompressionMethods.None,
                ActivityHeadersPropagator = null
            })
            .RemoveAllLoggers();
        return services;
    }
}
