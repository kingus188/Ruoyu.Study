using System.Net;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>Transport boundary for the existing SMS and token action clients.</summary>
public static class IdentitySmsActionsServiceCollectionExtensions
{
    public const string HttpClientName = "IdentitySmsActions";

    public static IServiceCollection AddIdentitySmsActions(this IServiceCollection services)
    {
        services.AddHttpClient(HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                AutomaticDecompression = DecompressionMethods.None,
                ActivityHeadersPropagator = null
            })
            .SetHandlerLifetime(TimeSpan.FromMinutes(5))
            .RemoveAllLoggers();
        return services;
    }
}
