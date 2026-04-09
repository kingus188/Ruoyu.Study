using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Domain;
using Xunit;

namespace QuantumZhou.Identity.Tests.Domain;

public class ClaimsResolverTests
{
    private IdentityDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new IdentityDbContext(options);
    }

    private static ILogger<ClaimsResolver> CreateLogger() => NullLogger<ClaimsResolver>.Instance;

    [Fact]
    public async Task ResolveAsync_ReturnsBasicClaims()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Username = "testuser",
            Email = "test@example.com",
            Phone = "1234567890",
            PasswordHash = "hash",
            IsActive = true
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var resolver = new ClaimsResolver(context, CreateLogger());

        // Act
        var claims = await resolver.ResolveAsync(user);

        // Assert
        Assert.Contains(claims, c => c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier" && c.Value == user.Id.ToString());
        Assert.Contains(claims, c => c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name" && c.Value == "testuser");
        Assert.Contains(claims, c => c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress" && c.Value == "test@example.com");
        Assert.Contains(claims, c => c.Type == "phone_number" && c.Value == "1234567890");
    }

    [Fact]
    public async Task ResolveAsync_WithRoles_ReturnsRoleClaims()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Username = "testuser",
            PasswordHash = "hash",
            IsActive = true
        };
        var role = new RoleEntity { Id = Guid.NewGuid(), Name = "Admin" };
        var userRole = new UserRoleEntity { Id = Guid.NewGuid(), UserId = user.Id, RoleId = role.Id };

        context.Users.Add(user);
        context.Roles.Add(role);
        context.UserRoles.Add(userRole);
        await context.SaveChangesAsync();

        var resolver = new ClaimsResolver(context, CreateLogger());

        // Act
        var claims = await resolver.ResolveAsync(user);

        // Assert
        Assert.Contains(claims, c => c.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role" && c.Value == "Admin");
    }

    [Fact]
    public async Task ResolveAsync_WithPermissions_ReturnsPermissionClaims()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Username = "testuser",
            PasswordHash = "hash",
            IsActive = true
        };
        var role = new RoleEntity { Id = Guid.NewGuid(), Name = "User" };
        var permission = new PermissionEntity { Id = Guid.NewGuid(), Name = "mistake:upload" };
        var rolePermission = new RolePermissionEntity { Id = Guid.NewGuid(), RoleId = role.Id, PermissionId = permission.Id };
        var userRole = new UserRoleEntity { Id = Guid.NewGuid(), UserId = user.Id, RoleId = role.Id };

        context.Users.Add(user);
        context.Roles.Add(role);
        context.Permissions.Add(permission);
        context.RolePermissions.Add(rolePermission);
        context.UserRoles.Add(userRole);
        await context.SaveChangesAsync();

        var resolver = new ClaimsResolver(context, CreateLogger());

        // Act
        var claims = await resolver.ResolveAsync(user);

        // Assert
        Assert.Contains(claims, c => c.Type == "Permission" && c.Value == "mistake:upload");
    }

    [Fact]
    public async Task ResolveAsync_WithCustomClaims_ReturnsCustomClaims()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Username = "testuser",
            PasswordHash = "hash",
            IsActive = true
        };
        var customClaim = new UserClaimEntity
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            ClaimType = "student_id",
            ClaimValue = "S12345"
        };

        context.Users.Add(user);
        context.UserClaims.Add(customClaim);
        await context.SaveChangesAsync();

        var resolver = new ClaimsResolver(context, CreateLogger());

        // Act
        var claims = await resolver.ResolveAsync(user);

        // Assert
        Assert.Contains(claims, c => c.Type == "student_id" && c.Value == "S12345");
    }
}