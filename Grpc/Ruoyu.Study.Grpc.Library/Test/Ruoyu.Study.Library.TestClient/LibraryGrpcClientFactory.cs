using Grpc.Core;
using Grpc.Net.Client;
using Ruoyu.Study.Library.Contract.Protos;
using System;
using System.Collections.Generic;
using System.Net.Http;

namespace Ruoyu.Study.Library.TestClient;

internal class LibraryGrpcClientFactory : ILibraryGrpcClientFactory
{
    private readonly object _lock = new();
    private readonly LibraryGrpcClientConfig _config;
    private readonly Dictionary<string, GrpcChannel> _channels = new();

    public LibraryGrpcClientFactory(LibraryGrpcClientConfig config)
    {
        _config = config;

        if (_config.UseHttp2UnencryptedSupport)
        {
            AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);
        }
    }

    public T Get<T>(string name) where T : ClientBase
    {
        var serviceConfig = GetServiceConfig(name);
        var channel = GetOrCreateChannel(serviceConfig);
        var callInvoker = channel.CreateCallInvoker();
        return (T)Activator.CreateInstance(typeof(T), callInvoker)!;
    }

    private GrpcChannel GetOrCreateChannel(GrpcServiceConfig config)
    {
        lock (_lock)
        {
            if (_channels.TryGetValue(config.ServiceUrl, out var existing))
                return existing;

            var channel = CreateChannel(config);
            _channels[config.ServiceUrl] = channel;
            return channel;
        }
    }

    private GrpcChannel CreateChannel(GrpcServiceConfig config)
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan,
            KeepAlivePingDelay = TimeSpan.FromSeconds(60),
            KeepAlivePingTimeout = TimeSpan.FromSeconds(30),
            EnableMultipleHttp2Connections = true,
        };

        var isHttps = new Uri(config.ServiceUrl).Scheme == Uri.UriSchemeHttps;

        if (_config.IgnoreCerts && isHttps)
        {
            handler.SslOptions.RemoteCertificateValidationCallback = (_, _, _, _) => true;
        }

        var channelOptions = new GrpcChannelOptions
        {
            HttpHandler = handler,
            Credentials = isHttps ? ChannelCredentials.SecureSsl : ChannelCredentials.Insecure,
            ThrowOperationCanceledOnCancellation = true,
            MaxReceiveMessageSize = 100 * 1024 * 1024,
            MaxSendMessageSize = 100 * 1024 * 1024,
        };

        return GrpcChannel.ForAddress(config.ServiceUrl, channelOptions);
    }

    private GrpcServiceConfig GetServiceConfig(string name)
    {
        var service = _config.Services.Find(s =>
            string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

        if (service == null)
            throw new InvalidOperationException($"gRPC service configuration with name [{name}] not found.");

        return service;
    }
}
