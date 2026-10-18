using AssistantWebApi.Database;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net;
using System.Net.Http.Json;
using Xunit;
using Microsoft.EntityFrameworkCore.Infrastructure;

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
        // PostgreSQL env vars are set so Program.cs startup validation passes; the
        // DbContext is then overridden with EF Core InMemory in ConfigureTestServices
        // to avoid requiring a real PostgreSQL instance.
        Environment.SetEnvironmentVariable("PostgreSql__Host", "localhost");
        Environment.SetEnvironmentVariable("PostgreSql__Port", "5432");
        Environment.SetEnvironmentVariable("PostgreSql__Username", "postgres");
        Environment.SetEnvironmentVariable("PostgreSql__Password", "postgres");
        Environment.SetEnvironmentVariable("Database__Name", "ruoyu_test_assistant");

        _client = factory
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                var databaseName = $"assistant_smoke_{Guid.NewGuid():N}";
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<DbContextOptions<AssistantDbContext>>();
                    services.RemoveAll<IDbContextOptionsConfiguration<AssistantDbContext>>();
                    services.AddDbContext<AssistantDbContext>(o => o.UseInMemoryDatabase(databaseName));
                });
            })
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
