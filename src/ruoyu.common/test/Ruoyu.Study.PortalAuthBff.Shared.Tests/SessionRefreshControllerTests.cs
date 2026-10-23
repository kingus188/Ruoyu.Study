using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Moq;
using Moq.Protected;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

/// <summary>
/// UT for <see cref="Controllers.SessionRefreshController"/> (ADR-0020). The refresh
/// grant is mocked at the HTTP layer so the real <c>IdentityTokenExchange</c> runs.
/// </summary>
public class SessionRefreshControllerTests : TestBase
{
    public SessionRefreshControllerTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task Refresh_IsAnonymousAndSendsOnlyTheRefreshGrantWithThisPortalsApplication()
    {
        HttpRequestMessage? sent = null;
        string? body = null;
        Factory.MockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Returns<HttpRequestMessage, CancellationToken>(async (request, ct) =>
            {
                sent = request;
                body = await request.Content!.ReadAsStringAsync(ct);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new IdentityTokenResponse
                    {
                        Success = true, AccessToken = "renewed-access", RefreshToken = "renewed-refresh",
                        ExpiresIn = 7200, ExpiresAt = 1_900_000_000,
                        UserInfo = new IdentityUserInfo { UserId = "test-user-id", Roles = ["testrole"] }
                    })
                };
            });

        var response = await Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "stored-refresh", userId = "forged" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo(
            "success", "accessToken", "refreshToken", "expiresIn", "expiresAt");
        result.GetProperty("success").GetBoolean().Should().BeTrue();
        result.GetProperty("accessToken").GetString().Should().Be("renewed-access");
        result.GetProperty("refreshToken").GetString().Should().Be("renewed-refresh");
        result.GetProperty("expiresIn").GetInt64().Should().Be(7200);
        result.GetProperty("expiresAt").GetInt64().Should().Be(1_900_000_000);

        sent!.RequestUri!.AbsoluteUri.Should().Be("http://identity-test/api/auth/token");
        sent.Headers.GetValues("X-Admin-AppId").Should().Equal("test-app-id");
        sent.Headers.GetValues("X-Admin-AppSecret").Should().Equal("test-app-secret");
        sent.Headers.Authorization.Should().BeNull();
        var grant = JsonDocument.Parse(body!).RootElement;
        grant.EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo("grantType", "refreshToken");
        grant.GetProperty("grantType").GetString().Should().Be("refresh_token");
        grant.GetProperty("refreshToken").GetString().Should().Be("stored-refresh");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"refreshToken\":null}")]
    [InlineData("{\"refreshToken\":\"  \"}")]
    public async Task Refresh_WithoutRefreshToken_Returns400WithoutCallingIdentity(string json)
    {
        var response = await Client.PostAsync("/api/auth/refresh",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .Should().Be("REFRESH_TOKEN_REQUIRED");
        Factory.MockIdentityHttpHandler.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task Refresh_RejectsCrossSiteRequestsWithoutCallingIdentity()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh")
        { Content = JsonContent.Create(new { refreshToken = "stored-refresh" }) };
        request.Headers.Add("Sec-Fetch-Site", "cross-site");

        var response = await Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Factory.MockIdentityHttpHandler.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task Refresh_RejectedGrant_Returns401AndReleasesNoProviderText()
    {
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = false, Message = "invalid_grant-provider-text", AccessToken = "leaked-access"
        });

        var response = await Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "consumed-refresh" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("provider-text").And.NotContain("leaked-access");
        JsonDocument.Parse(text).RootElement.GetProperty("code").GetString().Should().Be("SESSION_EXPIRED");
    }

    [Theory]
    [InlineData(null, "renewed-refresh")]
    [InlineData("renewed-access", null)]
    [InlineData("renewed-access", " ")]
    public async Task Refresh_IncompleteSuccess_Returns502WithoutCredentials(string? access, string? refresh)
    {
        SetupIdentityHttpSuccess(new IdentityTokenResponse { Success = true, AccessToken = access, RefreshToken = refresh });

        var response = await Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "stored-refresh" });

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("renewed-access").And.NotContain("renewed-refresh");
        JsonDocument.Parse(text).RootElement.GetProperty("code").GetString().Should().Be("SESSION_REFRESH_UNAVAILABLE");
    }

    [Fact]
    public async Task Refresh_ProviderHttpFailure_Returns502()
    {
        SetupIdentityHttpFailure(HttpStatusCode.ServiceUnavailable);

        var response = await Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "stored-refresh" });

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .Should().Be("SESSION_REFRESH_UNAVAILABLE");
    }
}
