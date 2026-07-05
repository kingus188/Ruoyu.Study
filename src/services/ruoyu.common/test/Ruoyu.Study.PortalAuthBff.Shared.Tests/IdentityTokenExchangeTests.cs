using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

/// <summary>
/// UT for <c>IdentityTokenExchange.ExchangeAsync</c> (P1). Verifies the success /
/// non-200-throws paths and that the HTTP request targets <c>/api/auth/token</c>
/// with the correct grant-type body.
/// </summary>
public class IdentityTokenExchangeTests
{
    private readonly Mock<HttpMessageHandler> _handlerMock = new();
    private readonly Mock<ILogger<IdentityTokenExchange>> _loggerMock = new();
    private readonly IdentitySmsSettings _settings = new()
    {
        Authority = "http://identity-test",
        AppId = "test-app-id",
        AppSecret = "test-app-secret"
    };

    private IHttpClientFactory CreateFactory()
    {
        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(_handlerMock.Object, disposeHandler: false));
        return factoryMock.Object;
    }

    private IdentityTokenExchange CreateExchange() => new(CreateFactory(), Options.Create(_settings), _loggerMock.Object);

    private void SetupSendAsync(HttpResponseMessage response)
    {
        _handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(response);
    }

    [Fact]
    public async Task ExchangeAsync_WithSuccessResponse_ReturnsToken()
    {
        // Arrange
        SetupSendAsync(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new IdentityTokenResponse
            {
                Success = true,
                Message = "OK",
                AccessToken = "access-token-123",
                RefreshToken = "refresh-token-456",
                ExpiresIn = 3600,
                UserInfo = new IdentityUserInfo { UserId = "u1", Roles = ["user"] }
            })
        });

        // Act
        var result = await CreateExchange().ExchangeAsync(
            new IdentityTokenRequest("13800138000", SmsCode: "123456", RefreshToken: null, ClientType: "user"));

        // Assert
        result.Success.Should().BeTrue();
        result.AccessToken.Should().Be("access-token-123");
        result.RefreshToken.Should().Be("refresh-token-456");
        result.UserInfo!.UserId.Should().Be("u1");
    }

    [Fact]
    public async Task ExchangeAsync_WithNon200Response_ThrowsException()
    {
        // Arrange — Identity returns 500
        SetupSendAsync(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        // Act
        var act = async () => await CreateExchange().ExchangeAsync(
            new IdentityTokenRequest("13800138000", SmsCode: "123456", RefreshToken: null, ClientType: "user"));

        // Assert — non-2xx surfaces as HttpRequestException
        await act.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task ExchangeAsync_VerifyRequestPathAndBody()
    {
        // Arrange — capture the outgoing request. Read the body inside the callback
        // because IdentityTokenExchange disposes the HttpRequestMessage (via `using`)
        // after SendAsync returns, which disposes its Content.
        string? capturedUri = null;
        IEnumerable<string>? capturedAppId = null;
        string? capturedBody = null;

        _handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Callback<HttpRequestMessage, CancellationToken>((req, _) =>
            {
                capturedUri = req.RequestUri?.ToString();
                capturedAppId = req.Headers.Contains("X-Admin-AppId")
                    ? req.Headers.GetValues("X-Admin-AppId")
                    : null;
                // Read the body now — the request will be disposed after SendAsync returns
                capturedBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            })
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new IdentityTokenResponse { Success = true, AccessToken = "t" })
            });

        // Act — SMS grant
        await CreateExchange().ExchangeAsync(
            new IdentityTokenRequest("13800138000", SmsCode: "123456", RefreshToken: null, ClientType: "user"));

        // Assert — request targets /api/auth/token with the SMS grant body
        capturedUri.Should().NotBeNull();
        capturedUri!.Should().Contain("/api/auth/token");
        capturedAppId.Should().Contain("test-app-id");

        capturedBody.Should().NotBeNull();
        capturedBody!.Should().Contain("\"grantType\":\"sms\"");
        capturedBody.Should().Contain("\"phone\":\"13800138000\"");
        capturedBody.Should().Contain("\"code\":\"123456\"");
    }
}
