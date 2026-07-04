using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace AssistantWebApi.Tests;

public class SmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public SmokeTests(WebApplicationFactory<Program> factory)
    {
        // WebApplicationFactory defaults to "Development" which loads appsettings.json
        // (empty AppId/AppSecret) and fails Program.cs startup validation. Switch to
        // "Testing" so appsettings.Testing.json (with test AppId/AppSecret) is loaded.
        //
        // The connection string override uses an environment variable (higher priority
        // than appsettings) because Program.cs captures the connection string into a
        // local variable at line 66 before ConfigureAppConfiguration overrides apply.
        var dbPath = Path.Combine(Path.GetTempPath(), $"assistant_smoke_{Guid.NewGuid():N}.db");
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", $"Data Source={dbPath}");

        _client = factory
            .WithWebHostBuilder(builder => builder.UseEnvironment("Testing"))
            .CreateClient();
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthy()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
        Assert.NotNull(body);
        Assert.Equal("healthy", body!.Status);
    }

    [Fact]
    public async Task RootEndpoint_ReturnsRunningMessage()
    {
        var response = await _client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Assistant Portal WebApi is running", body);
    }

    private sealed class HealthResponse
    {
        public string Status { get; set; } = string.Empty;
        public DateTimeOffset Timestamp { get; set; }
    }
}
