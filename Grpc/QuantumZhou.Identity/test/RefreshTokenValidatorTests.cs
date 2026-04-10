using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Domain.Validators;
using Xunit;

namespace QuantumZhou.Identity.Tests;

public class RefreshTokenValidatorTests
{
    private static IdentityDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new IdentityDbContext(options);
    }

    private static ILogger<RefreshTokenValidator> CreateLogger() => NullLogger<RefreshTokenValidator>.Instance;

    [Fact]
    public async Task ValidateAsync_WithValidToken_ReturnsSuccess()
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

        var refreshToken = new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            TokenValue = "valid_refresh_token",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            IsRevoked = false
        };
        context.RefreshTokens.Add(refreshToken);
        await context.SaveChangesAsync();

        var validator = new RefreshTokenValidator(context, CreateLogger());

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "refresh_token",
            RefreshToken = "valid_refresh_token"
        });

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("RefreshToken", result.AuthMethod);
        Assert.NotNull(result.Account);
        Assert.Equal(account.Id, result.Account.Id);
    }

    [Fact]
    public async Task ValidateAsync_WithInvalidToken_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var validator = new RefreshTokenValidator(context, CreateLogger());

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "refresh_token",
            RefreshToken = "invalid_token"
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("Invalid refresh token", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithRevokedToken_ReturnsFailure()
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

        var refreshToken = new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            TokenValue = "revoked_token",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            IsRevoked = true
        };
        context.RefreshTokens.Add(refreshToken);
        await context.SaveChangesAsync();

        var validator = new RefreshTokenValidator(context, CreateLogger());

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "refresh_token",
            RefreshToken = "revoked_token"
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("Refresh token has been revoked", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithExpiredToken_ReturnsFailure()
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

        var refreshToken = new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            TokenValue = "expired_token",
            ExpiresAt = DateTime.UtcNow.AddDays(-1), // Expired
            CreatedAt = DateTime.UtcNow.AddDays(-8),
            IsRevoked = false
        };
        context.RefreshTokens.Add(refreshToken);
        await context.SaveChangesAsync();

        var validator = new RefreshTokenValidator(context, CreateLogger());

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "refresh_token",
            RefreshToken = "expired_token"
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("Refresh token has expired", result.ErrorMessage);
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

        var refreshToken = new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            TokenValue = "valid_token",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            IsRevoked = false
        };
        context.RefreshTokens.Add(refreshToken);
        await context.SaveChangesAsync();

        var validator = new RefreshTokenValidator(context, CreateLogger());

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "refresh_token",
            RefreshToken = "valid_token"
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("Account is disabled", result.ErrorMessage);
    }
}