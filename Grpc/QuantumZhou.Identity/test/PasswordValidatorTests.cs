using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Domain.Validators;
using Xunit;

namespace QuantumZhou.Identity.Tests;

public class PasswordValidatorTests
{
    private static string GetTestPasswordHash() => PasswordHasher.HashPassword("password");

    private static IdentityDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new IdentityDbContext(options);
    }

    private static ILogger<PasswordValidator> CreateLogger() => NullLogger<PasswordValidator>.Instance;

    [Fact]
    public async Task ValidateAsync_WithValidCredentials_ReturnsSuccess()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var account = new AccountEntity
        {
            Id = Guid.NewGuid(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        context.Accounts.Add(account);

        var credential = new PasswordCredentialEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            Username = "testuser",
            PasswordHash = GetTestPasswordHash(),
            CreatedAt = DateTime.UtcNow
        };
        context.PasswordCredentials.Add(credential);
        await context.SaveChangesAsync();

        var validator = new PasswordValidator(context, CreateLogger());

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "password",
            Username = "testuser",
            Password = "password"
        });

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(IdentityConstants.AuthMethodPassword, result.AuthMethod);
        Assert.NotNull(result.Account);
        Assert.Equal(account.Id, result.Account.Id);
    }

    [Fact]
    public async Task ValidateAsync_WithInvalidPassword_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var account = new AccountEntity
        {
            Id = Guid.NewGuid(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        context.Accounts.Add(account);

        var credential = new PasswordCredentialEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            Username = "testuser",
            PasswordHash = GetTestPasswordHash(),
            CreatedAt = DateTime.UtcNow
        };
        context.PasswordCredentials.Add(credential);
        await context.SaveChangesAsync();

        var validator = new PasswordValidator(context, CreateLogger());

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "password",
            Username = "testuser",
            Password = "wrongpassword"
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("Wrong username or password", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithNonexistentUser_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var validator = new PasswordValidator(context, CreateLogger());

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "password",
            Username = "nonexistent",
            Password = "password"
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("Wrong username or password", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyCredentials_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var validator = new PasswordValidator(context, CreateLogger());

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "password",
            Username = "",
            Password = ""
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("Username or password cannot be empty", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithInactiveAccount_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var account = new AccountEntity
        {
            Id = Guid.NewGuid(),
            IsActive = false, // Inactive
            CreatedAt = DateTime.UtcNow
        };
        context.Accounts.Add(account);

        var credential = new PasswordCredentialEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            Username = "inactiveuser",
            PasswordHash = GetTestPasswordHash(),
            CreatedAt = DateTime.UtcNow
        };
        context.PasswordCredentials.Add(credential);
        await context.SaveChangesAsync();

        var validator = new PasswordValidator(context, CreateLogger());

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "password",
            Username = "inactiveuser",
            Password = "password"
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("Account is disabled", result.ErrorMessage);
    }
}