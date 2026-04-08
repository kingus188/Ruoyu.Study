using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Validators;
using Xunit;

namespace QuantumZhou.Identity.Tests.Validators;

public class PasswordValidatorTests
{
    private static string ComputePasswordHash(string password)
    {
        using var sha256 = SHA256.Create();
        var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(hashedBytes);
    }

    private static string GetTestPasswordHash() => ComputePasswordHash("password");

    private IdentityDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new IdentityDbContext(options);
    }

    [Fact]
    public async Task ValidateAsync_WithValidCredentials_ReturnsSuccess()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Username = "testuser",
            PasswordHash = GetTestPasswordHash(),
            IsActive = true
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var validator = new PasswordValidator(context);

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "password",
            Username = "testuser",
            Password = "password"
        });

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Password", result.AuthMethod);
        Assert.NotNull(result.User);
        Assert.Equal("testuser", result.User.Username);
    }

    [Fact]
    public async Task ValidateAsync_WithInvalidPassword_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Username = "testuser",
            PasswordHash = GetTestPasswordHash(),
            IsActive = true
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var validator = new PasswordValidator(context);

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "password",
            Username = "testuser",
            Password = "wrongpassword"
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("用户名或密码错误", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithNonexistentUser_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var validator = new PasswordValidator(context);

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "password",
            Username = "nonexistent",
            Password = "password"
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("用户不存在", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyCredentials_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var validator = new PasswordValidator(context);

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "password",
            Username = "",
            Password = ""
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("用户名或密码不能为空", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateAsync_WithInactiveUser_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Username = "inactiveuser",
            PasswordHash = GetTestPasswordHash(),
            IsActive = false
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var validator = new PasswordValidator(context);

        // Act
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = "password",
            Username = "inactiveuser",
            Password = "password"
        });

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("用户不存在", result.ErrorMessage);
    }
}
