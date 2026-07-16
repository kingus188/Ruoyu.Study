using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

/// <summary>
/// UT for <c>EnumOptionsController</c> (P0). Verifies the <c>IncludeClassifications</c>
/// switch controls whether the <c>classifications</c> group is returned, and that the
/// endpoint allows anonymous access.
/// </summary>
public class EnumOptionsControllerTests : TestBase
{
    public EnumOptionsControllerTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task WithUserPortalSettings_ReturnsAllEnums()
    {
        // Arrange — user_portal-style config: IncludeClassifications=true
        Factory.EnumOptions.IncludeClassifications = true;

        // Act
        var response = await Client.GetAsync("/api/enum-options");

        // Assert — 200 + 5 arrays including classifications
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();

        result.TryGetProperty("uploadStatuses", out _).Should().BeTrue();
        result.TryGetProperty("grades", out _).Should().BeTrue();
        result.TryGetProperty("subjects", out _).Should().BeTrue();
        result.TryGetProperty("classifications", out _).Should().BeTrue();
        result.TryGetProperty("reviewStatuses", out _).Should().BeTrue();

        result.GetProperty("uploadStatuses").GetArrayLength().Should().Be(5);
        result.GetProperty("grades").GetArrayLength().Should().Be(12);
        result.GetProperty("subjects").GetArrayLength().Should().Be(9);
        result.GetProperty("reviewStatuses").GetArrayLength().Should().Be(3);
    }

    [Fact]
    public async Task WithTeacherSettings_ReturnsNoClassifications()
    {
        // Arrange — teacher/assistant-style config: IncludeClassifications=false (default)
        Factory.EnumOptions.IncludeClassifications = false;

        // Act
        var response = await Client.GetAsync("/api/enum-options");

        // Assert — 200 + 4 arrays, no classifications
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();

        result.TryGetProperty("uploadStatuses", out _).Should().BeTrue();
        result.TryGetProperty("grades", out _).Should().BeTrue();
        result.TryGetProperty("subjects", out _).Should().BeTrue();
        result.TryGetProperty("reviewStatuses", out _).Should().BeTrue();
        result.TryGetProperty("classifications", out _).Should().BeFalse();
    }

    [Fact]
    public async Task AnonymousAccess_ReturnsOk()
    {
        // Act — no Authorization header
        var response = await Client.GetAsync("/api/enum-options");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
