using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Database.Repositories;
using QuantumZhou.Identity.Domain.Services.Sms;
using QuantumZhou.Identity.Domain.Validators;
using Xunit;

namespace QuantumZhou.Identity.Tests.Domain.Validators;

public class SmsValidatorTests
{
    private static ILogger<SmsValidator> CreateLogger() => NullLogger<SmsValidator>.Instance;

    [Fact]
    public async Task ValidateAsync_WithValidSmsCode_ReturnsSuccess()
    {
        var accountId = Guid.NewGuid();
        var account = new AccountEntity { Id = accountId, IsActive = true, CreatedAt = DateTime.UtcNow };

        var accountRepoMock = new Mock<IAccountRepository>();
        accountRepoMock.Setup(r => r.GetByLoginProviderAsync(IdentityConstants.AuthMethodSms, "13800138000")).ReturnsAsync(account);

        var otpMock = new Mock<IOtpService>();
        otpMock.Setup(o => o.VerifyAsync("13800138000", "valid_code")).ReturnsAsync(true);

        var validator = new SmsValidator(accountRepoMock.Object, otpMock.Object, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeSms,
            Phone = "13800138000",
            Code = "valid_code"
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(IdentityConstants.AuthMethodSms, result.AuthMethod);
        Assert.Equal(accountId, result.Account!.Id);
    }

    [Fact]
    public async Task ValidateAsync_WithWrongSmsCode_ReturnsFailure()
    {
        var otpMock = new Mock<IOtpService>();
        otpMock.Setup(o => o.VerifyAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(false);
        var accountRepoMock = new Mock<IAccountRepository>();

        var validator = new SmsValidator(accountRepoMock.Object, otpMock.Object, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeSms,
            Phone = "13800138000",
            Code = "wrong_code"
        });

        Assert.False(result.IsSuccess);
        Assert.Equal("Wrong or expired verification code", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyPhoneOrCode_ReturnsFailure()
    {
        var otpMock = new Mock<IOtpService>();
        var accountRepoMock = new Mock<IAccountRepository>();
        var validator = new SmsValidator(accountRepoMock.Object, otpMock.Object, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeSms,
            Phone = "",
            Code = "123456"
        });

        Assert.False(result.IsSuccess);
        Assert.Equal("Phone or code cannot be empty", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithUnregisteredPhone_ReturnsFailure()
    {
        var accountRepoMock = new Mock<IAccountRepository>();
        accountRepoMock.Setup(r => r.GetByLoginProviderAsync(IdentityConstants.AuthMethodSms, "13800138000")).ReturnsAsync((AccountEntity?)null);

        var otpMock = new Mock<IOtpService>();
        otpMock.Setup(o => o.VerifyAsync("13800138000", "valid_code")).ReturnsAsync(true);

        var validator = new SmsValidator(accountRepoMock.Object, otpMock.Object, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeSms,
            Phone = "13800138000",
            Code = "valid_code"
        });

        Assert.False(result.IsSuccess);
        Assert.Equal("Phone number not registered", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithInactiveAccount_ReturnsFailure()
    {
        var accountId = Guid.NewGuid();
        var account = new AccountEntity { Id = accountId, IsActive = false, CreatedAt = DateTime.UtcNow };

        var accountRepoMock = new Mock<IAccountRepository>();
        accountRepoMock.Setup(r => r.GetByLoginProviderAsync(IdentityConstants.AuthMethodSms, "13800138000")).ReturnsAsync(account);

        var otpMock = new Mock<IOtpService>();
        otpMock.Setup(o => o.VerifyAsync("13800138000", "valid_code")).ReturnsAsync(true);

        var validator = new SmsValidator(accountRepoMock.Object, otpMock.Object, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeSms,
            Phone = "13800138000",
            Code = "valid_code"
        });

        Assert.False(result.IsSuccess);
        Assert.Equal("Account is disabled", result.ErrorMessage);
    }

    [Fact]
    public void GrantType_ReturnsSms()
    {
        var otpMock = new Mock<IOtpService>();
        var accountRepoMock = new Mock<IAccountRepository>();
        var validator = new SmsValidator(accountRepoMock.Object, otpMock.Object, CreateLogger());

        Assert.Equal(IdentityConstants.GrantTypeSms, validator.GrantType);
    }
}
