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

    // ===== SSO (6 scenarios) =====

    [Fact]
    public async Task Sso_WithDisallowedOrigin_ReturnsForbid()
    {
        // Arrange — Origin header is set to a non-allow-listed value
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "rt-abc")
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/sso")
        {
            Content = content
        };
        request.Headers.Add("Origin", "http://evil.example");

        // Act
        var response = await Client.SendAsync(request);

        // Assert — Forbid → 403
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Sso_WithMissingRefreshToken_ReturnsBadRequest()
    {
        // Arrange — POST with no refreshToken form field
        var content = new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>());

        // Act
        var response = await Client.PostAsync("/api/auth/sso", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Sso_WithNonRoleJwt_ReturnsNoPermissionHtml()
    {
        // Arrange — Identity returns a token for a user WITHOUT the "testrole" role
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            AccessToken = "access-token",
            RefreshToken = "refresh-token",
            UserInfo = new IdentityUserInfo { UserId = "u1", Roles = ["user"] }
        });

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "rt-abc")
        });

        // Act
        var response = await Client.PostAsync("/api/auth/sso", content);

        // Assert — HTML response with sso=no_permission
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("sso=no_permission");
        body.Should().NotContain("localStorage.setItem('testAuthToken'");
    }

    [Fact]
    public async Task Sso_WithExchangeFailure_ReturnsFailedHtml()
    {
        // Arrange — Identity returns Success=false (business-level failure)
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = false,
            Message = "invalid refresh token"
        });

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "rt-abc")
        });

        // Act
        var response = await Client.PostAsync("/api/auth/sso", content);

        // Assert — HTML response with sso=failed
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("sso=failed");
    }

    [Fact]
    public async Task Sso_WithExchangeHttpException_ReturnsErrorHtml()
    {
        // Arrange — Identity HTTP call throws HttpRequestException
        SetupIdentityHttpException(new HttpRequestException("connection refused"));

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "rt-abc")
        });

        // Act
        var response = await Client.PostAsync("/api/auth/sso", content);

        // Assert — HTML response with sso=error
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("sso=error");
    }

    [Fact]
    public async Task Sso_WithValidRefreshToken_ReturnsSuccessHtml()
    {
        // Arrange — Identity returns a token for a user WITH the "testrole" role
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            AccessToken = "access-token-xyz",
            RefreshToken = "refresh-token-xyz",
            UserInfo = new IdentityUserInfo
            {
                UserId = "u1",
                Username = "tester",
                Roles = ["testrole"]
            }
        });

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "rt-abc")
        });

        // Act
        var response = await Client.PostAsync("/api/auth/sso", content);

        // Assert — HTML response populates localStorage and redirects.
        // The script stores the JSON payload in `d` and reads its fields, so we check
        // both the payload JSON (proves the tokens round-tripped) and the localStorage
        // call shape (proves the script wiring is correct).
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("localStorage.setItem('testAuthToken',d.accessToken)");
        body.Should().Contain("localStorage.setItem('testRefreshToken',d.refreshToken)");
        body.Should().Contain("\"accessToken\":\"access-token-xyz\"");
        body.Should().Contain("\"refreshToken\":\"refresh-token-xyz\"");
        body.Should().Contain("\"isTestRole\":true");
        body.Should().Contain("window.location.href=d.redirectUrl");
    }

    [Fact]
    public async Task Sso_WithNoPathPrefix_ReturnsRootRedirectUrl()
    {
        // Arrange — request has NO prefix info (no form redirectUrl, no X-Forwarded-Prefix
        // header). ResolveFrontendBasePath should return "/" so the browser redirects to
        // the portal's root page.
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            AccessToken = "access-token",
            RefreshToken = "refresh-token",
            UserInfo = new IdentityUserInfo { UserId = "u1", Roles = ["testrole"] }
        });

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "rt-abc")
        });

        // Act
        var response = await Client.PostAsync("/api/auth/sso", content);

        // Assert — redirectUrl in the JSON payload should be "/"
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"redirectUrl\":\"/\"");
    }

    [Fact]
    public async Task Sso_WithPathPrefix_ReturnsPrefixedRedirectUrl()
    {
        // Arrange — simulates a deployment where the reverse proxy sets X-Forwarded-Prefix
        // (legacy / fallback path). ResolveFrontendBasePath reads the header and returns
        // "/teacher/" so the browser redirects to the portal's sub-path page.
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            AccessToken = "access-token",
            RefreshToken = "refresh-token",
            UserInfo = new IdentityUserInfo { UserId = "u1", Roles = ["testrole"] }
        });

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "rt-abc")
        });

        // Act — send request with X-Forwarded-Prefix header (as nginx would)
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/sso")
        {
            Content = content
        };
        request.Headers.Add("X-Forwarded-Prefix", "/teacher");
        var response = await Client.SendAsync(request);

        // Assert — redirectUrl should be "/teacher/" (preserves the prefix, adds trailing slash)
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"redirectUrl\":\"/teacher/\"");
    }

    [Fact]
    public async Task Sso_WithRedirectUrlFormField_ReturnsRedirectUrlFromForm()
    {
        // Arrange — the frontend passes redirectUrl as a hidden form field (the primary
        // production path, NOT relying on any reverse-proxy header). ResolveFrontendBasePath
        // reads the form field and returns "/teacher/".
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            AccessToken = "access-token",
            RefreshToken = "refresh-token",
            UserInfo = new IdentityUserInfo { UserId = "u1", Roles = ["testrole"] }
        });

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "rt-abc"),
            new KeyValuePair<string, string>("redirectUrl", "/teacher/")
        });

        // Act
        var response = await Client.PostAsync("/api/auth/sso", content);

        // Assert — redirectUrl should be "/teacher/" (from form field, no header needed)
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"redirectUrl\":\"/teacher/\"");
    }

    [Fact]
    public async Task Sso_WithRedirectUrlFormField_TakesPrecedenceOverHeader()
    {
        // Arrange — both form field and X-Forwarded-Prefix header are present but disagree.
        // The form field must win (it's the explicit, frontend-supplied value).
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            AccessToken = "access-token",
            RefreshToken = "refresh-token",
            UserInfo = new IdentityUserInfo { UserId = "u1", Roles = ["testrole"] }
        });

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "rt-abc"),
            new KeyValuePair<string, string>("redirectUrl", "/teacher/")
        });

        // Act — send request with CONFLICTING X-Forwarded-Prefix header
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/sso")
        {
            Content = content
        };
        request.Headers.Add("X-Forwarded-Prefix", "/assistant");
        var response = await Client.SendAsync(request);

        // Assert — redirectUrl should be "/teacher/" (from form field, NOT "/assistant/" from header)
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"redirectUrl\":\"/teacher/\"");
        body.Should().NotContain("\"redirectUrl\":\"/assistant/\"");
    }

    [Fact]
    public async Task Sso_WithRedirectUrlFormField_NormalizesTrailingSlash()
    {
        // Arrange — frontend passes redirectUrl WITHOUT trailing slash (e.g. "/teacher").
        // NormalizeBasePath should add the trailing slash → "/teacher/".
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            AccessToken = "access-token",
            RefreshToken = "refresh-token",
            UserInfo = new IdentityUserInfo { UserId = "u1", Roles = ["testrole"] }
        });

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "rt-abc"),
            new KeyValuePair<string, string>("redirectUrl", "/teacher")
        });

        // Act
        var response = await Client.PostAsync("/api/auth/sso", content);

        // Assert — redirectUrl should be normalized to "/teacher/" (with trailing slash)
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"redirectUrl\":\"/teacher/\"");
    }

    // ===== Callback (3 scenarios) =====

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
