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
/// UT for <c>IdentitySmsService.SendAsync</c> (P1). Verifies the success / failure /
/// exception paths and that the HTTP request is sent to <c>/api/auth/sms-code</c>
/// with the expected body and admin headers.
/// </summary>
public class IdentitySmsServiceTests
{
    private readonly Mock<HttpMessageHandler> _handlerMock = new();
    private readonly Mock<ILogger<IdentitySmsService>> _loggerMock = new();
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

    private IdentitySmsService CreateService() => new(CreateFactory(), Options.Create(_settings), _loggerMock.Object);

    private void SetupSendAsync(HttpResponseMessage response)
    {
        _handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(response);
    }

    [Fact]
    public async Task SendAsync_WithSuccessResponse_ReturnsSuccess()
    {
        // Arrange — Identity returns 200 + Success=true
        SetupSendAsync(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new IdentitySmsCodeResponse { Success = true, Message = "OK" })
        });

        // Act
        var result = await CreateService().SendAsync("13800138000", "user");

        // Assert
        result.Success.Should().BeTrue();
        result.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task SendAsync_WithFailureResponse_ReturnsFailure()
    {
        // Arrange — Identity returns 200 + Success=false
        SetupSendAsync(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new IdentitySmsCodeResponse { Success = false, Message = "rate limited" })
        });

        // Act
        var result = await CreateService().SendAsync("13800138000", "user");

        // Assert — failure is wrapped into IdentitySmsResult (no exception thrown)
        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNull();
    }

    [Fact]
    public async Task SendAsync_WithHttpRequestException_ReturnsFailure()
    {
        // Arrange — SendAsync throws HttpRequestException
        _handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Throws(new HttpRequestException("Connection refused"));

        // Act
        var result = await CreateService().SendAsync("13800138000", "user");

        // Assert — exception is caught and returned as failure
        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNull();
    }

    [Fact]
    public async Task SendAsync_VerifyRequestPathAndBody()
    {
        // Arrange — capture the outgoing request. Read the body inside the handler
        // because IdentitySmsService disposes the HttpRequestMessage (via `using`)
        // after SendAsync returns, which disposes its Content.
        string? capturedUri = null;
        IEnumerable<string>? capturedAppId = null;
        IEnumerable<string>? capturedAppSecret = null;
        string? capturedBody = null;

        _handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Returns(async (HttpRequestMessage req, CancellationToken ct) =>
            {
                capturedUri = req.RequestUri?.ToString();
                capturedAppId = req.Headers.Contains("X-Admin-AppId")
                    ? req.Headers.GetValues("X-Admin-AppId")
                    : null;
                capturedAppSecret = req.Headers.Contains("X-Admin-AppSecret")
                    ? req.Headers.GetValues("X-Admin-AppSecret")
                    : null;
                // Read the body now — the request will be disposed after SendAsync returns
                capturedBody = req.Content is null ? null : await req.Content.ReadAsStringAsync(ct);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new IdentitySmsCodeResponse { Success = true })
                };
            });

        // Act
        await CreateService().SendAsync("13800138000", "user");

        // Assert — request targets /api/auth/sms-code and carries the admin headers + body
        capturedUri.Should().NotBeNull();
        capturedUri!.Should().Contain("/api/auth/sms-code");
        capturedAppId.Should().Contain("test-app-id");
        capturedAppSecret.Should().Contain("test-app-secret");

        capturedBody.Should().NotBeNull();
        capturedBody!.Should().Contain("\"phone\":\"13800138000\"");
        capturedBody.Should().Contain("\"clientType\":\"user\"");
    }
}
