using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Database.Repositories;
using QuantumZhou.Identity.Domain.Services;
using QuantumZhou.Identity.Domain.Validators;
using Xunit;

namespace QuantumZhou.Identity.Tests;

public class PasswordValidatorTests
{
    private static IPasswordHasher CreatePasswordHasher() => new BCryptPasswordHasher(new PasswordHasherOptions());

    private static ILogger<PasswordValidator> CreateLogger() => NullLogger<PasswordValidator>.Instance;

    [Fact]
    public async Task ValidateAsync_WithValidCredentials_ReturnsSuccess()
    {
        var account = new AccountEntity { Id = Guid.NewGuid(), IsActive = true, CreatedAt = DateTime.UtcNow };
        var credential = new PasswordCredentialEntity { Id = Guid.NewGuid(), AccountId = account.Id, Username = "testuser", PasswordHash = CreatePasswordHasher().HashPassword("password"), CreatedAt = DateTime.UtcNow };

        var passwordRepoMock = new Mock<IPasswordCredentialRepository>();
        passwordRepoMock.Setup(r => r.GetByUsernameAsync("testuser")).ReturnsAsync(credential);
        var accountRepoMock = new Mock<IAccountRepository>();
        accountRepoMock.Setup(r => r.GetByIdAsync(account.Id)).ReturnsAsync(account);

        var validator = new PasswordValidator(passwordRepoMock.Object, accountRepoMock.Object, CreatePasswordHasher(), CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest { GrantType = "password", Username = "testuser", Password = "password" });

        Assert.True(result.IsSuccess);
        Assert.Equal(IdentityConstants.AuthMethodPassword, result.AuthMethod);
        Assert.NotNull(result.Account);
        Assert.Equal(account.Id, result.Account.Id);
    }

    [Fact]
    public async Task ValidateAsync_WithInvalidPassword_ReturnsFailure()
    {
        var account = new AccountEntity { Id = Guid.NewGuid(), IsActive = true, CreatedAt = DateTime.UtcNow };
        var credential = new PasswordCredentialEntity { Id = Guid.NewGuid(), AccountId = account.Id, Username = "testuser", PasswordHash = CreatePasswordHasher().HashPassword("password"), CreatedAt = DateTime.UtcNow };

        var passwordRepoMock = new Mock<IPasswordCredentialRepository>();
        passwordRepoMock.Setup(r => r.GetByUsernameAsync("testuser")).ReturnsAsync(credential);
        var accountRepoMock = new Mock<IAccountRepository>();
        accountRepoMock.Setup(r => r.GetByIdAsync(account.Id)).ReturnsAsync(account);

        var validator = new PasswordValidator(passwordRepoMock.Object, accountRepoMock.Object, CreatePasswordHasher(), CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest { GrantType = "password", Username = "testuser", Password = "wrongpassword" });

        Assert.False(result.IsSuccess);
        Assert.Equal("Wrong username or password", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithNonexistentUser_ReturnsFailure()
    {
        var passwordRepoMock = new Mock<IPasswordCredentialRepository>();
        passwordRepoMock.Setup(r => r.GetByUsernameAsync(It.IsAny<string>())).ReturnsAsync((PasswordCredentialEntity?)null);
        var accountRepoMock = new Mock<IAccountRepository>();

        var validator = new PasswordValidator(passwordRepoMock.Object, accountRepoMock.Object, CreatePasswordHasher(), CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest { GrantType = "password", Username = "nonexistent", Password = "password" });

        Assert.False(result.IsSuccess);
        Assert.Equal("Wrong username or password", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyCredentials_ReturnsFailure()
    {
        var passwordRepoMock = new Mock<IPasswordCredentialRepository>();
        var accountRepoMock = new Mock<IAccountRepository>();
        var validator = new PasswordValidator(passwordRepoMock.Object, accountRepoMock.Object, CreatePasswordHasher(), CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest { GrantType = "password", Username = "", Password = "" });

        Assert.False(result.IsSuccess);
        Assert.Equal("Username or password cannot be empty", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithInactiveAccount_ReturnsFailure()
    {
        var account = new AccountEntity { Id = Guid.NewGuid(), IsActive = false, CreatedAt = DateTime.UtcNow };
        var credential = new PasswordCredentialEntity { Id = Guid.NewGuid(), AccountId = account.Id, Username = "inactiveuser", PasswordHash = CreatePasswordHasher().HashPassword("password"), CreatedAt = DateTime.UtcNow };

        var passwordRepoMock = new Mock<IPasswordCredentialRepository>();
        passwordRepoMock.Setup(r => r.GetByUsernameAsync("inactiveuser")).ReturnsAsync(credential);
        var accountRepoMock = new Mock<IAccountRepository>();
        accountRepoMock.Setup(r => r.GetByIdAsync(account.Id)).ReturnsAsync(account);

        var validator = new PasswordValidator(passwordRepoMock.Object, accountRepoMock.Object, CreatePasswordHasher(), CreateLogger());

        var result = await validator.ValidateAsync(new ValidationRequest { GrantType = "password", Username = "inactiveuser", Password = "password" });

        Assert.False(result.IsSuccess);
        Assert.Equal("Account is disabled", result.ErrorMessage);
    }
}
