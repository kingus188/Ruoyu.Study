using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

/// <summary>
/// UT for <see cref="Controllers.PortalSsoControllerBase"/> (P1). Exercises the
/// Sso/Callback/CheckRoleCore flows through the <c>TestPortalSsoController</c> test
/// subclass (routes under <c>api/auth/*</c>). The token-exchange path is mocked at the
/// HTTP layer via <see cref="CustomWebApplicationFactory.MockIdentityHttpHandler"/>
/// (since <c>IdentityTokenExchange</c> uses the named "IdentityService" HttpClient),
/// and the role store is mocked via <see cref="CustomWebApplicationFactory.MockRoleStore"/>.
/// </summary>
public class PortalSsoControllerBaseTests : TestBase
{
    public PortalSsoControllerBaseTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task Sso_RequiresAuthenticatedJsonRequest()
    {
        var response = await Client.PostAsJsonAsync("/api/auth/sso", new { refreshToken = "synthetic" });
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        SetupAuthenticatedClient();
        response = await Client.PostAsync("/api/auth/sso", new FormUrlEncodedContent(
            new[] { new KeyValuePair<string, string>("refreshToken", "synthetic") }));
        response.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
        response = await Client.PostAsJsonAsync("/api/auth/sso", new { refreshToken = " " });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Sso_RejectsCrossSiteRequests()
    {
        SetupAuthenticatedClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/sso")
        { Content = JsonContent.Create(new { refreshToken = "synthetic" }) };
        request.Headers.Add("Sec-Fetch-Site", "cross-site");
        (await Client.SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("test-user-id", true, true, 200)]
    [InlineData("other-account", true, true, 401)]
    [InlineData("test-user-id", false, true, 403)]
    [InlineData("test-user-id", true, false, 403)]
    public async Task Sso_RechecksAccountRoleAndMembership(string account, bool role, bool member, int status)
    {
        SetupAuthenticatedClient();
        Factory.MockRoleStore.Setup(x => x.IsRoleByUserIdAsync(account, It.IsAny<CancellationToken>()))
            .ReturnsAsync(member);
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true, AccessToken = "target-access", RefreshToken = "target-refresh",
            UserInfo = new IdentityUserInfo { UserId = account, Roles = role ? ["testrole"] : [] }
        });
        var response = await Client.PostAsJsonAsync("/api/auth/sso", new { refreshToken = "source-refresh" });
        ((int)response.StatusCode).Should().Be(status);
        var body = await response.Content.ReadAsStringAsync();
        if (status == 200)
        {
            body.Should().Contain("target-access").And.Contain("target-refresh").And.NotContain("<script>");
            response.Headers.CacheControl!.NoStore.Should().BeTrue();
        }
        else body.Should().NotContain("target-access").And.NotContain("target-refresh");
    }

    [Fact]
    public async Task Sso_InvalidGrantReleasesNoCredentials()
    {
        SetupAuthenticatedClient();
        SetupIdentityHttpSuccess(new IdentityTokenResponse { Success = false, Message = "untrusted-provider-text" });
        var response = await Client.PostAsJsonAsync("/api/auth/sso", new { refreshToken = "synthetic" });
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("untrusted-provider-text");
    }

    [Fact]
    public async Task Callback_WithEmptyUserId_ReturnsEmptyRoles()
    {
        // Arrange
        var content = JsonContent.Create(new { user_id = "" });

        // Act
        var response = await Client.PostAsync("/api/auth/callback", content);

        // Assert — 200 with empty roles array
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.GetProperty("roles").GetArrayLength().Should().Be(0);

        // RoleStore should NOT have been consulted
        Factory.MockRoleStore.Verify(
            x => x.IsRoleByUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Callback_WithMatchingUserId_ReturnsRole()
    {
        // Arrange — RoleStore says this user has the role
        Factory.MockRoleStore
            .Setup(x => x.IsRoleByUserIdAsync("user-with-role", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var content = JsonContent.Create(new { user_id = "user-with-role" });

        // Act
        var response = await Client.PostAsync("/api/auth/callback", content);

        // Assert — 200 with roles=["testrole"]
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var roles = result.GetProperty("roles").Deserialize<List<string>>();
        roles.Should().ContainSingle().Which.Should().Be("testrole");
    }

    [Fact]
    public async Task Callback_WithNonMatchingUserId_ReturnsEmptyRoles()
    {
        // Arrange — RoleStore says this user does NOT have the role
        Factory.MockRoleStore
            .Setup(x => x.IsRoleByUserIdAsync("user-without-role", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var content = JsonContent.Create(new { user_id = "user-without-role" });

        // Act
        var response = await Client.PostAsync("/api/auth/callback", content);

        // Assert — 200 with empty roles array
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.GetProperty("roles").GetArrayLength().Should().Be(0);
    }

    // ===== CheckRoleCore (4 scenarios) =====

    [Fact]
    public async Task CheckRole_WithUserIdMatch_ReturnsTrue()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockRoleStore
            .Setup(x => x.IsRoleByUserIdAsync("user-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var response = await Client.GetAsync("/api/auth/check-test?userId=user-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.GetProperty("isTestRole").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task CheckRole_WithPhoneMatch_ReturnsTrue()
    {
        // Arrange — userId lookup returns false, phone lookup returns true
        SetupAuthenticatedClient();
        Factory.MockRoleStore
            .Setup(x => x.IsRoleByUserIdAsync("user-2", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        Factory.MockRoleStore
            .Setup(x => x.IsRoleByPhoneAsync("13800138000", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var response = await Client.GetAsync("/api/auth/check-test?userId=user-2&phone=13800138000");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.GetProperty("isTestRole").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task CheckRole_WithNoMatch_ReturnsFalse()
    {
        // Arrange — neither userId nor phone matches
        SetupAuthenticatedClient();
        Factory.MockRoleStore
            .Setup(x => x.IsRoleByUserIdAsync("unknown", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        Factory.MockRoleStore
            .Setup(x => x.IsRoleByPhoneAsync("19900000000", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var response = await Client.GetAsync("/api/auth/check-test?userId=unknown&phone=19900000000");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.GetProperty("isTestRole").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task CheckRole_UsesRoleFieldNameInResponse()
    {
        // Arrange — the TestPortalSsoController uses RoleFieldName="isTestRole"
        // (instead of "isTeacher" / "isAssistant"). Verify the response key matches.
        SetupAuthenticatedClient();

        // Act
        var response = await Client.GetAsync("/api/auth/check-test?userId=nobody");

        // Assert — response carries the dynamic key "isTestRole", not "isTeacher"
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.TryGetProperty("isTestRole", out _).Should().BeTrue();
        result.TryGetProperty("isTeacher", out _).Should().BeFalse();
        result.TryGetProperty("isAssistant", out _).Should().BeFalse();
    }
}
