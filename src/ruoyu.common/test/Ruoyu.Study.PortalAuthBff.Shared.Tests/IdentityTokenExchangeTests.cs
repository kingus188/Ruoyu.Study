using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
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

    public static IEnumerable<object[]> GrantRequests()
    {
        foreach (var clientType in new[] { "user", "teacher", "assistant" })
        {
            yield return [IdentityTokenRequest.ForPassword("account-name", "password-marker", clientType),
                "{\"grantType\":\"password\",\"username\":\"account-name\",\"password\":\"password-marker\"}"];
            yield return [IdentityTokenRequest.ForSms("13800138000", "code-marker", clientType),
                "{\"grantType\":\"sms\",\"phone\":\"13800138000\",\"code\":\"code-marker\"}"];
            yield return [IdentityTokenRequest.ForRefreshToken("refresh-marker", clientType),
                "{\"grantType\":\"refresh_token\",\"refreshToken\":\"refresh-marker\"}"];
        }
        yield return [new IdentityTokenRequest("13800138000", "code-marker", null, "user"),
            "{\"grantType\":\"sms\",\"phone\":\"13800138000\",\"code\":\"code-marker\"}"];
        yield return [new IdentityTokenRequest(string.Empty, null, "refresh-marker", "teacher"),
            "{\"grantType\":\"refresh_token\",\"refreshToken\":\"refresh-marker\"}"];
        yield return [IdentityTokenRequest.ForPassword(" account ", " password-marker ", "user"),
            "{\"grantType\":\"password\",\"username\":\" account \",\"password\":\" password-marker \"}"];
    }

    [Theory]
    [MemberData(nameof(GrantRequests))]
    public async Task ExchangeAsync_EachGrant_SendsOnlyRequiredFieldsAndAppCredentials(
        IdentityTokenRequest request, string expectedBody)
    {
        string? body = null;
        _handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Returns<HttpRequestMessage, CancellationToken>(async (httpRequest, ct) =>
            {
                httpRequest.Method.Should().Be(HttpMethod.Post);
                httpRequest.RequestUri!.AbsoluteUri.Should().Be("http://identity-test/api/auth/token");
                httpRequest.Headers.GetValues("X-Admin-AppId").Should().Equal(_settings.AppId);
                httpRequest.Headers.GetValues("X-Admin-AppSecret").Should().Equal(_settings.AppSecret);
                httpRequest.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
                body = await httpRequest.Content.ReadAsStringAsync(ct);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"success\":true,\"accessToken\":\"token\",\"userInfo\":{\"userId\":\"u1\",\"roles\":[\"teacher\"]}}")
                };
            });

        var result = await CreateExchange().ExchangeAsync(request);

        using var actual = JsonDocument.Parse(body!);
        using var expected = JsonDocument.Parse(expectedBody);
        actual.RootElement.EnumerateObject().Select(p => (p.Name, p.Value.GetString()))
            .Should().BeEquivalentTo(expected.RootElement.EnumerateObject().Select(p => (p.Name, p.Value.GetString())));
        result.AccessToken.Should().Be("token");
        result.UserInfo!.UserId.Should().Be("u1");
        result.UserInfo.Roles.Should().Equal("teacher");
        VerifySendCount(Times.Once());
    }

    public static IEnumerable<object[]> InvalidRequests()
    {
        yield return [IdentityTokenRequest.ForPassword("", "password-marker", "user")];
        yield return [IdentityTokenRequest.ForPassword("account", " ", "user")];
        yield return [IdentityTokenRequest.ForPassword("account", "password-marker", "user") with { SmsCode = "code-marker" }];
        yield return [IdentityTokenRequest.ForPassword("account", "password-marker", "user") with { Phone = "13800138000" }];
        yield return [IdentityTokenRequest.ForPassword("account", "password-marker", "user") with { RefreshToken = "refresh-marker" }];
        yield return [IdentityTokenRequest.ForSms(" ", "code-marker", "user")];
        yield return [IdentityTokenRequest.ForSms("13800138000", "", "user")];
        yield return [IdentityTokenRequest.ForSms("13800138000", "code-marker", "user") with { Password = "password-marker" }];
        yield return [IdentityTokenRequest.ForRefreshToken("", "user")];
        yield return [IdentityTokenRequest.ForRefreshToken(" ", "user")];
        yield return [IdentityTokenRequest.ForRefreshToken("refresh-marker", "user") with { Username = "account" }];
        yield return [new IdentityTokenRequest("13800138000", "code-marker", "refresh-marker", "user")];
        yield return [new IdentityTokenRequest("13800138000", " ", "refresh-marker", "user")];
        yield return [new IdentityTokenRequest("", null, null, "user")];
        yield return [IdentityTokenRequest.ForSms("13800138000", "code-marker", "user") with { Grant = (IdentityTokenGrant)99 }];
    }

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task ExchangeAsync_InvalidOrMixedCredentials_RejectsBeforeSending(IdentityTokenRequest request)
    {
        var act = () => CreateExchange().ExchangeAsync(request);
        var failure = await act.Should().ThrowAsync<ArgumentException>();
        AssertSecretsAbsent(failure.Which.ToString());
        VerifySendCount(Times.Never());
    }

    [Theory]
    [MemberData(nameof(GrantRequests))]
    public async Task ExchangeAsync_BusinessFailure_RemainsFailure(IdentityTokenRequest request, string _)
    {
        SetupSendAsync(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":false,\"message\":\"Invalid credentials\"}")
        });
        var response = await CreateExchange().ExchangeAsync(request);
        response.Success.Should().BeFalse();
        response.Message.Should().Be("Invalid credentials");
        response.AccessToken.Should().BeNull();
        VerifySendCount(Times.Once());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("null")]
    [InlineData("password-marker is not JSON")]
    [InlineData("{\"success\":\"password-marker\"}")]
    public async Task ExchangeAsync_EmptyOrMalformedResponse_ThrowsSanitizedHttpError(string body)
    {
        SetupSendAsync(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        var act = () => CreateExchange().ExchangeAsync(IdentityTokenRequest.ForPassword("account", "password-marker", "user"));
        var failure = await act.Should().ThrowAsync<HttpRequestException>();
        failure.Which.InnerException.Should().BeNull();
        AssertSecretsAbsent(failure.Which.ToString());
        AssertLogsContainNoSecrets();
        VerifySendCount(Times.Once());
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ExchangeAsync_NonSuccessStatus_DoesNotReadSecretsOrRetry(HttpStatusCode status)
    {
        SetupSendAsync(new HttpResponseMessage(status)
        {
            Content = new StringContent("password-marker code-marker refresh-marker test-app-secret")
        });
        var act = () => CreateExchange().ExchangeAsync(IdentityTokenRequest.ForPassword("account", "password-marker", "teacher"));
        var failure = await act.Should().ThrowAsync<HttpRequestException>();
        AssertSecretsAbsent(failure.Which.ToString());
        AssertLogsContainNoSecrets();
        VerifySendCount(Times.Once());
    }

    [Fact]
    public async Task ExchangeAsync_TransportFailure_SanitizesExceptionAndDoesNotRetry()
    {
        _handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("password-marker code-marker refresh-marker test-app-secret"));
        var act = () => CreateExchange().ExchangeAsync(IdentityTokenRequest.ForPassword("account", "password-marker", "user"));
        var failure = await act.Should().ThrowAsync<HttpRequestException>();
        failure.Which.InnerException.Should().BeNull();
        AssertSecretsAbsent(failure.Which.ToString());
        AssertLogsContainNoSecrets();
        VerifySendCount(Times.Once());
    }

    [Theory]
    [MemberData(nameof(GrantRequests))]
    public async Task ExchangeAsync_CancelDuringHttp_PropagatesCancellation(IdentityTokenRequest request, string _)
    {
        using var cancellation = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Returns<HttpRequestMessage, CancellationToken>(async (_, ct) =>
            {
                ct.CanBeCanceled.Should().BeTrue();
                started.SetResult();
                await Task.Delay(Timeout.Infinite, ct);
                return new HttpResponseMessage(HttpStatusCode.OK);
            });

        var exchange = CreateExchange().ExchangeAsync(request, cancellation.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();
        var act = async () => await exchange;
        await act.Should().ThrowAsync<OperationCanceledException>();
        _loggerMock.Invocations.Should().BeEmpty();
        VerifySendCount(Times.Once());
    }

    [Theory]
    [MemberData(nameof(GrantRequests))]
    public void RequestToString_DoesNotExposeCredentials(IdentityTokenRequest request, string _)
    {
        AssertSecretsAbsent(request.ToString());
    }

    private void VerifySendCount(Times times) => _handlerMock.Protected()
        .Verify("SendAsync", times, ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());

    private void AssertLogsContainNoSecrets()
    {
        foreach (var invocation in _loggerMock.Invocations)
            AssertSecretsAbsent(string.Join(" ", invocation.Arguments.Select(argument => argument?.ToString())));
    }

    private static void AssertSecretsAbsent(string value)
    {
        foreach (var secret in new[] { "password-marker", "code-marker", "refresh-marker", "test-app-secret" })
            value.Should().NotContain(secret);
    }
}
