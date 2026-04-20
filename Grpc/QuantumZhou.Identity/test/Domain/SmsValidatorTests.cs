using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Domain.Validators;
using Xunit;

namespace QuantumZhou.Identity.Tests.Domain.Validators;

public class SmsValidatorTests
{
    private static IdentityDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new IdentityDbContext(options);
    }

    private static ILogger<SmsValidator> CreateLogger() => NullLogger<SmsValidator>.Instance;

    [Fact]
    public async Task ValidateAsync_WithValidSmsCode_ReturnsSuccess()
    {
        var context = CreateInMemoryContext();
        var accountId = Guid.NewGuid();
        var account = new AccountEntity
        {
            Id = accountId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        context.Accounts.Add(account);

        var userLogin = new UserLoginEntity
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            ProviderName = IdentityConstants.AuthMethodSms,
            ProviderUserId = "13800138000"
        };
        context.UserLogins.Add(userLogin);
        await context.SaveChangesAsync();

        var validator = new SmsValidator(context, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeSms,
            Phone = "13800138000",
            Code = "123456"
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(IdentityConstants.AuthMethodSms, result.AuthMethod);
        Assert.Equal(accountId, result.Account!.Id);
    }

    [Fact]
    public async Task ValidateAsync_WithWrongSmsCode_ReturnsFailure()
    {
        var context = CreateInMemoryContext();
        var validator = new SmsValidator(context, CreateLogger());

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
        var context = CreateInMemoryContext();
        var validator = new SmsValidator(context, CreateLogger());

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
        var context = CreateInMemoryContext();
        var validator = new SmsValidator(context, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeSms,
            Phone = "13800138000",
            Code = "123456"
        });

        Assert.False(result.IsSuccess);
        Assert.Equal("Phone number not registered", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithInactiveAccount_ReturnsFailure()
    {
        var context = CreateInMemoryContext();
        var accountId = Guid.NewGuid();
        var account = new AccountEntity
        {
            Id = accountId,
            IsActive = false,
            CreatedAt = DateTime.UtcNow
        };
        context.Accounts.Add(account);

        var userLogin = new UserLoginEntity
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            ProviderName = IdentityConstants.AuthMethodSms,
            ProviderUserId = "13800138000"
        };
        context.UserLogins.Add(userLogin);
        await context.SaveChangesAsync();

        var validator = new SmsValidator(context, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeSms,
            Phone = "13800138000",
            Code = "123456"
        });

        Assert.False(result.IsSuccess);
        Assert.Equal("Account is disabled", result.ErrorMessage);
    }

    [Fact]
    public void GrantType_ReturnsSms()
    {
        var context = CreateInMemoryContext();
        var validator = new SmsValidator(context, CreateLogger());

        Assert.Equal(IdentityConstants.GrantTypeSms, validator.GrantType);
    }
}
