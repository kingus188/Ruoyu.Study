using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.Library.Contract.Protos;
using System;

namespace Ruoyu.Study.Library.TestClient;

public static class SetupLibraryGrpcClients
{
    public static IServiceCollection SetupGrpcClients(this IServiceCollection services, IConfiguration configuration)
    {
        var config = configuration.GetSection(LibraryGrpcClientOptions.SectionName).Get<LibraryGrpcClientConfig>();
        if (config == null)
            throw new InvalidOperationException($"gRPC client configuration section [{LibraryGrpcClientOptions.SectionName}] not found.");

        services.AddSingleton<ILibraryGrpcClientFactory>(new LibraryGrpcClientFactory(config));
        return services;
    }
}
