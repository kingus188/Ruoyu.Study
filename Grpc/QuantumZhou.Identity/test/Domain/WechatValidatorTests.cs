using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Domain.Validators;
using Xunit;

namespace QuantumZhou.Identity.Tests.Domain.Validators;

public class WechatValidatorTests
{
    private static IdentityDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new IdentityDbContext(options);
    }

    private static ILogger<WechatValidator> CreateLogger() => NullLogger<WechatValidator>.Instance;

    [Fact]
    public async Task ValidateAsync_WithValidWechatCode_ReturnsSuccess()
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
            ProviderName = IdentityConstants.AuthMethodWechat,
            ProviderUserId = "wechat_openid_test_code"
        };
        context.UserLogins.Add(userLogin);
        await context.SaveChangesAsync();

        var validator = new WechatValidator(context, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeWechat,
            WechatCode = "test_code"
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(IdentityConstants.AuthMethodWechat, result.AuthMethod);
        Assert.Equal(accountId, result.Account!.Id);
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyWechatCode_ReturnsFailure()
    {
        var context = CreateInMemoryContext();
        var validator = new WechatValidator(context, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeWechat,
            WechatCode = ""
        });

        Assert.False(result.IsSuccess);
        Assert.Equal("WeChat code cannot be empty", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithUnboundWechat_ReturnsFailure()
    {
        var context = CreateInMemoryContext();
        var validator = new WechatValidator(context, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeWechat,
            WechatCode = "unbound_code"
        });

        Assert.False(result.IsSuccess);
        Assert.Equal("WeChat is not bound to any account", result.ErrorMessage);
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
            ProviderName = IdentityConstants.AuthMethodWechat,
            ProviderUserId = "wechat_openid_test_code"
        };
        context.UserLogins.Add(userLogin);
        await context.SaveChangesAsync();

        var validator = new WechatValidator(context, CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypeWechat,
            WechatCode = "test_code"
        });

        Assert.False(result.IsSuccess);
        Assert.Equal("Account is disabled", result.ErrorMessage);
    }

    [Fact]
    public void GrantType_ReturnsWechatCode()
    {
        var context = CreateInMemoryContext();
        var validator = new WechatValidator(context, CreateLogger());

        Assert.Equal(IdentityConstants.GrantTypeWechat, validator.GrantType);
    }
}
