using System.Net;
using System.Net.Sockets;
using Ruoyu.Study.Common.Oss;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

/// <summary>
/// Gate tests against upstream Minio client regressions (issue IKJFJI):
/// connectivity and existence probes must report failure when the S3 endpoint
/// refuses connections instead of swallowing transport errors as success.
/// </summary>
public class S3OssServiceConnectivityTests
{
    /// <summary>
    /// Returns a loopback endpoint guaranteed to refuse connections: an
    /// ephemeral port (port 0) is bound, captured, then the listener is closed.
    /// No docker dependency; resolves and fails in milliseconds.
    /// </summary>
    private static string GetRefusedEndpoint()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return $"127.0.0.1:{port}";
    }

    private static S3OssService CreateServiceOnRefusedEndpoint()
    {
        return new S3OssService(new OssOptions
        {
            InternalEndpoint = GetRefusedEndpoint(),
            InternalSecure = false,
            AccessKey = "test-access-key",
            SecretKey = "test-secret-key",
            BucketName = "ruoyu-study"
        });
    }

    [Fact]
    public async Task CheckConnectivityAsync_ReturnsFalse_WhenEndpointRefusesConnections()
    {
        var service = CreateServiceOnRefusedEndpoint();

        var result = await service.CheckConnectivityAsync();

        Assert.False(result);
    }

    [Fact]
    public async Task ObjectExistsAsync_ReturnsFalse_WhenEndpointRefusesConnections()
    {
        var service = CreateServiceOnRefusedEndpoint();

        var result = await service.ObjectExistsAsync("uploads/a.jpg");

        Assert.False(result);
    }
}
