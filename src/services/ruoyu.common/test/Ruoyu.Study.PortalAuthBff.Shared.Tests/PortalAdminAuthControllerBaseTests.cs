using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

/// <summary>
/// UT for <c>PortalAdminAuthControllerBase.ValidateAdminRequest</c> (P0). Tests run
/// through the <c>GET api/auth/check-test</c> endpoint exposed by
/// <see cref="TestPortalSsoController"/>, which calls <c>CheckRoleCore</c> →
/// <c>ValidateAdminRequest</c>. Verifies the 503 / 401 / pass-through paths.
/// </summary>
public class PortalAdminAuthControllerBaseTests : TestBase
{
    public PortalAdminAuthControllerBaseTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ValidateAdminRequest_WithoutConfig_Returns503()
    {
        // Arrange — a fresh factory where Admin:ApiKey is blanked out.
        // Use ConfigureAppConfiguration (not UseSetting) so the override wins over the
        // in-memory value assigned by Program.cs (builder.Configuration["Admin:ApiKey"] = ...).
        var client = Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Admin:ApiKey"] = ""
                });
            });
        }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // Act — no X-Admin-Key header
        var response = await client.GetAsync("/api/auth/check-test?userId=user-1");

        // Assert — 503 because Admin:ApiKey is unset
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task ValidateAdminRequest_WithMismatchedKey_Returns401()
    {
        // Arrange — default factory has Admin:ApiKey="test-admin-key"; send a wrong key
        Client.DefaultRequestHeaders.Add("X-Admin-Key", "wrong-key");

        // Act
        var response = await Client.GetAsync("/api/auth/check-test?userId=user-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ValidateAdminRequest_WithMatchedKey_ReturnsNull()
    {
        // Arrange — ValidateAdminRequest returns null, so CheckRoleCore continues
        // and returns 200 with { isTestRole: false } (no userId/phone in role store).
        AddAdminApiKey();

        // Act
        var response = await Client.GetAsync("/api/auth/check-test?userId=unknown-user");

        // Assert — 200, validates that ValidateAdminRequest returned null
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.GetProperty("isTestRole").GetBoolean().Should().BeFalse();
    }
}
