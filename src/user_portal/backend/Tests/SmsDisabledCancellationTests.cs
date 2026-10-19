using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WebApi.Controllers;
using WebApi.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

namespace WebApi.Tests;

public sealed class SmsDisabledCancellationTests
{
    [Theory]
    [InlineData("before")]
    [InlineData("result")]
    [InlineData("failure")]
    public async Task CancelledAuthenticationNeverLooksUpOrWritesBusinessStateAsync(string phase)
    {
        using var cancellation = new CancellationTokenSource();
        var sms = new Mock<IIdentitySmsService>(MockBehavior.Strict);
        var exchange = new Mock<IIdentityTokenExchange>(MockBehavior.Strict);
        var students = new Mock<IStudentInfoFetcher>(MockBehavior.Strict);
        var roles = new Mock<IRoleStore>(MockBehavior.Strict);

        if (phase == "before") cancellation.Cancel();
        exchange.Setup(x => x.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), cancellation.Token))
            .Returns<IdentityTokenRequest, CancellationToken>((_, _) =>
            {
                cancellation.Cancel();
                if (phase == "failure") throw new HttpRequestException("private-error-canary");
                return Task.FromResult(new IdentityTokenResponse { Success = false, Reason = IdentitySmsFailureReason.Disabled });
            });
        var controller = new AuthController(students.Object, sms.Object, exchange.Object, Mock.Of<IHttpClientFactory>(), Mock.Of<Microsoft.Extensions.Configuration.IConfiguration>(), NullLogger<AuthController>.Instance);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => controller.SmsLogin(new SmsLoginRequest { Phone = "13800138000", Code = "otp" }, cancellation.Token));
        exchange.Verify(x => x.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), cancellation.Token), phase == "before" ? Times.Never() : Times.Once());
        sms.VerifyNoOtherCalls(); students.VerifyNoOtherCalls(); roles.VerifyNoOtherCalls();

    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendPassesCancellationAndChecksBeforeProjectingAsync(bool cancelledBefore)
    {
        using var cancellation = new CancellationTokenSource();
        var sms = new Mock<IIdentitySmsService>(MockBehavior.Strict);
        var exchange = new Mock<IIdentityTokenExchange>(MockBehavior.Strict);
        var students = new Mock<IStudentInfoFetcher>(MockBehavior.Strict);
        var roles = new Mock<IRoleStore>(MockBehavior.Strict);

        if (cancelledBefore) cancellation.Cancel();
        sms.Setup(x => x.SendAsync("13800138000", "user", cancellation.Token)).Returns(() =>
        { cancellation.Cancel(); return Task.FromResult(new IdentitySmsResult(false, Reason: IdentitySmsFailureReason.Disabled)); });
        var controller = new AuthController(students.Object, sms.Object, exchange.Object, Mock.Of<IHttpClientFactory>(), Mock.Of<Microsoft.Extensions.Configuration.IConfiguration>(), NullLogger<AuthController>.Instance);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => controller.SendSmsCode(new SmsSendCodeRequest { Phone = "13800138000" }, cancellation.Token));
        sms.Verify(x => x.SendAsync("13800138000", "user", cancellation.Token), cancelledBefore ? Times.Never() : Times.Once());
        exchange.VerifyNoOtherCalls(); students.VerifyNoOtherCalls(); roles.VerifyNoOtherCalls();

    }

    [Fact]
    public async Task TrustedDisabledResultStopsBeforeAnyBusinessReadAsync()
    {
        var sms = new Mock<IIdentitySmsService>(MockBehavior.Strict);
        var exchange = new Mock<IIdentityTokenExchange>(MockBehavior.Strict);
        var students = new Mock<IStudentInfoFetcher>(MockBehavior.Strict);
        var roles = new Mock<IRoleStore>(MockBehavior.Strict);

        exchange.Setup(x => x.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IdentityTokenResponse { Success = false, Reason = IdentitySmsFailureReason.Disabled, AccessToken = "private-token-canary" });
        var controller = new AuthController(students.Object, sms.Object, exchange.Object, Mock.Of<IHttpClientFactory>(), Mock.Of<Microsoft.Extensions.Configuration.IConfiguration>(), NullLogger<AuthController>.Instance);
        var response = await controller.SmsLogin(new SmsLoginRequest { Phone = "13800138000", Code = "otp" }, default);
        var result = Assert.IsType<Microsoft.AspNetCore.Mvc.ObjectResult>(response);
        result.StatusCode.Should().Be(403);
        sms.VerifyNoOtherCalls(); students.VerifyNoOtherCalls(); roles.VerifyNoOtherCalls();

    }
}
