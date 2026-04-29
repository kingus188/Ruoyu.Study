using System.Net;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using QuantumZhou.Identity.Contract.Protos;
using Xunit;

namespace QuantumZhou.Identity.Tests.Integration;

public class GrpcConnectivityTests : IClassFixture<GrpcServerFixture>
{
    private readonly GrpcServerFixture _fixture;

    public GrpcConnectivityTests(GrpcServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GrpcChannel_CanConnectAndReceiveResponse()
    {
        var channel = _fixture.CreateChannel();
        var client = new AuthGrpcService.AuthGrpcServiceClient(channel);

        var request = new GetTokenRequest
        {
            GrantType = "password",
            AppId = "nonexistent",
            AppSecret = "nonexistent",
            Password = new PasswordCredential { Username = "test", Password = "test" }
        };

        var response = await client.GetTokenAsync(request);

        Assert.NotNull(response);
        Assert.False(response.Success);
    }

    [Fact]
    public async Task HealthCheckEndpoint_ReturnsHealthy()
    {
        using var http = _fixture.CreateHttpClient();
        var response = await http.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Equal("Healthy", content);
    }

    [Fact]
    public async Task JwksEndpoint_ReturnsValidJwks()
    {
        using var http = _fixture.CreateHttpClient();
        var response = await http.GetAsync("/.well-known/jwks");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("RSA", content);
        Assert.Contains("keys", content);
    }

}

public class GrpcServerFixture : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;
    private string? _previousMasterKey;

    public async Task InitializeAsync()
    {
        AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

        _previousMasterKey = Environment.GetEnvironmentVariable("RSA_MASTER_KEY");
        Environment.SetEnvironmentVariable("RSA_MASTER_KEY", "test-master-key-for-e2e-testing-only");

        var dbPath = Path.Combine(Path.GetTempPath(), $"identity_test_{Guid.NewGuid():N}.db");

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Database:Provider", "SQLite");
                builder.UseSetting("Database:AutoMigrate", "true");
                builder.UseSetting("ConnectionStrings:Default", $"Data Source={dbPath}");
                builder.UseSetting("RateLimiting:PermitLimitPerClient", "1000");
                builder.UseSetting("RateLimiting:WindowSeconds", "60");
            });

        _factory.CreateClient();
    }

    public HttpClient CreateHttpClient()
    {
        return _factory!.CreateClient();
    }

    public GrpcChannel CreateChannel()
    {
        var httpHandler = _factory!.Server.CreateHandler();
        var options = new GrpcChannelOptions
        {
            MaxReceiveMessageSize = 16 * 1024 * 1024,
            MaxSendMessageSize = 16 * 1024 * 1024,
            HttpHandler = httpHandler
        };

        return GrpcChannel.ForAddress("http://localhost", options);
    }

    public async Task DisposeAsync()
    {
        _factory?.Dispose();
        Environment.SetEnvironmentVariable("RSA_MASTER_KEY", _previousMasterKey);
    }
}
