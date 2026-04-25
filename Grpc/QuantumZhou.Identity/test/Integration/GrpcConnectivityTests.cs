using System.Net;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using QuantumZhou.Identity.Contract.Protos;
using QuantumZhou.Identity.Domain;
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
    public async Task AdminGrpcService_CanConnectAndReceiveResponse()
    {
        var channel = _fixture.CreateChannel();
        var client = new AdminGrpcService.AdminGrpcServiceClient(channel);

        var request = new GetUserByUsernameRequest
        {
            AppId = "nonexistent",
            AppSecret = "nonexistent",
            Username = "__test_connection__"
        };

        var response = await client.GetUserByUsernameAsync(request);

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

    [Fact]
    public async Task FullAdminWorkflow_CreateUser_GetUser_UpdateRemark_Login()
    {
        var (appId, appSecret) = _fixture.AdminCredentials;
        var channel = _fixture.CreateChannel();
        var adminClient = new AdminGrpcService.AdminGrpcServiceClient(channel);
        var authClient = new AuthGrpcService.AuthGrpcServiceClient(channel);

        var username = $"e2e_user_{Guid.NewGuid():N}";
        var password = "E2eTest123!@#";

        var createResponse = await adminClient.CreatePasswordUserAsync(new CreatePasswordUserRequest
        {
            AppId = appId,
            AppSecret = appSecret,
            Username = username,
            Password = password,
            DisplayName = "E2E Test User",
            Remark = "Created by E2E test"
        });

        Assert.True(createResponse.Success, $"Create user failed: {createResponse.Message}");
        Assert.NotEmpty(createResponse.UserId);
        Assert.Equal(username, createResponse.Username);

        var getResponse = await adminClient.GetUserByUsernameAsync(new GetUserByUsernameRequest
        {
            AppId = appId,
            AppSecret = appSecret,
            Username = username
        });

        Assert.True(getResponse.Success, $"Get user failed: {getResponse.Message}");
        Assert.Equal(username, getResponse.User.Username);
        Assert.Equal("Created by E2E test", getResponse.User.Remark);

        var updateResponse = await adminClient.UpdateUserRemarkAsync(new UpdateUserRemarkRequest
        {
            AppId = appId,
            AppSecret = appSecret,
            UserId = createResponse.UserId,
            Remark = "Updated by E2E test"
        });

        Assert.True(updateResponse.Success, $"Update remark failed: {updateResponse.Message}");

        var loginResponse = await authClient.GetTokenAsync(new GetTokenRequest
        {
            GrantType = "password",
            AppId = appId,
            AppSecret = appSecret,
            Password = new PasswordCredential { Username = username, Password = password }
        });

        Assert.True(loginResponse.Success, $"Login failed: {loginResponse.Message}");
        Assert.NotEmpty(loginResponse.AccessToken);
        Assert.NotEmpty(loginResponse.RefreshToken);
    }
}

public class GrpcServerFixture : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;
    public (string AppId, string AppSecret) AdminCredentials { get; private set; }

    public async Task InitializeAsync()
    {
        AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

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

        AdminCredentials = await GetAdminCredentialsAsync();
    }

    private async Task<(string AppId, string AppSecret)> GetAdminCredentialsAsync()
    {
        using var scope = _factory!.Services.CreateScope();
        var adminOptions = scope.ServiceProvider.GetRequiredService<AdminAppOptions>();
        return (adminOptions.AppId, adminOptions.AppSecret);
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
        Environment.SetEnvironmentVariable("RSA_MASTER_KEY", null);
    }
}
