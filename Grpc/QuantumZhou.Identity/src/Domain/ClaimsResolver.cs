using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Auth.Database;
using Ruoyu.Study.Auth.Database.Entity;

namespace Ruoyu.Study.Auth.Domain;

/// <summary>
/// 权限解析服务 - 从数据库加载用户的所有 Claims
/// </summary>
public class ClaimsResolver
{
    private readonly IdentityDbContext _dbContext;

    public ClaimsResolver(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <summary>
    /// 解析用户的所有 Claims (角色 + 权限 + 自定义声明)
    /// </summary>
    /// <param name="user">用户实体</param>
    /// <param name="scope">作用域，用于过滤特定业务的权限</param>
    /// <returns>Claims 列表</returns>
    public async Task<List<Claim>> ResolveAsync(UserEntity user, string? scope = null)
    {
        var claims = new List<Claim>
        {
            // 基础身份声明
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };

        if (!string.IsNullOrEmpty(user.Email))
        {
            claims.Add(new Claim(ClaimTypes.Email, user.Email));
        }

        if (!string.IsNullOrEmpty(user.Phone))
        {
            claims.Add(new Claim("phone_number", user.Phone));
        }

        // 加载角色
        var roles = await LoadRolesAsync(user.Id);
        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        // 加载细粒度权限 (Permission claims)
        var permissions = await LoadPermissionsAsync(user.Id, scope);
        foreach (var permission in permissions)
        {
            claims.Add(new Claim("Permission", permission));
        }

        // 加载自定义 Claims
        var customClaims = await LoadCustomClaimsAsync(user.Id, scope);
        foreach (var claim in customClaims)
        {
            claims.Add(new Claim(claim.ClaimType, claim.ClaimValue));
        }

        return claims;
    }

    private async Task<List<string>> LoadRolesAsync(Guid userId)
    {
        return await _dbContext.UserRoles
            .Where(ur => ur.UserId == userId)
            .Include(ur => ur.Role)
            .Select(ur => ur.Role.Name)
            .ToListAsync();
    }

    private async Task<List<string>> LoadPermissionsAsync(Guid userId, string? scope)
    {
        // 简化实现：加载用户所有角色关联的权限
        var permissions = await _dbContext.UserRoles
            .Where(ur => ur.UserId == userId)
            .Include(ur => ur.Role)
            .ThenInclude(r => r.RolePermissions)
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.Permission.Name)
            .ToListAsync();

        // 也加载用户直接关联的自定义权限
        var customPermissions = await _dbContext.UserClaims
            .Where(uc => uc.UserId == userId && uc.ClaimType == "Permission")
            .Select(uc => uc.ClaimValue)
            .ToListAsync();

        permissions.AddRange(customPermissions);

        // 如果指定了 scope，过滤只返回该 scope 相关的权限
        // 权限命名规范: "scope:action" 如 "mistake:upload", "order:create"
        if (!string.IsNullOrEmpty(scope))
        {
            permissions = permissions
                .Where(p => p.StartsWith($"{scope}:") || !p.Contains(":"))
                .ToList();
        }

        return permissions.Distinct().ToList();
    }

    private async Task<List<UserClaimEntity>> LoadCustomClaimsAsync(Guid userId, string? scope)
    {
        var claims = _dbContext.UserClaims
            .Where(uc => uc.UserId == userId && uc.ClaimType != "Permission");

        // 如果指定了 scope，过滤只返回该 scope 相关的 claims
        if (!string.IsNullOrEmpty(scope))
        {
            // 自定义 claims 的 ClaimType 可以包含 scope 前缀
            claims = claims.Where(uc => uc.ClaimType.StartsWith($"{scope}.") || !uc.ClaimType.Contains("."));
        }

        return await claims.ToListAsync();
    }
}
