using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;

namespace QuantumZhou.Identity.Domain;

public class ClaimsResolver
{
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<ClaimsResolver> _logger;

    public ClaimsResolver(IdentityDbContext dbContext, ILogger<ClaimsResolver> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<List<Claim>> ResolveAsync(UserEntity user, string? scope = null)
    {
        var claims = new List<Claim>
        {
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

        var roles = await LoadRolesAsync(user.Id);
        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var permissions = await LoadPermissionsAsync(user.Id, scope);
        foreach (var permission in permissions)
        {
            claims.Add(new Claim("Permission", permission));
        }

        var customClaims = await LoadCustomClaimsAsync(user.Id, scope);
        foreach (var claim in customClaims)
        {
            claims.Add(new Claim(claim.ClaimType, claim.ClaimValue));
        }

        _logger.LogDebug("Resolved {Count} claims for user {UserId}, scope={Scope}",
            claims.Count, user.Id, scope ?? "N/A");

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
        var permissions = await _dbContext.UserRoles
            .Where(ur => ur.UserId == userId)
            .Include(ur => ur.Role)
            .ThenInclude(r => r.RolePermissions)
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.Permission.Name)
            .ToListAsync();

        var customPermissions = await _dbContext.UserClaims
            .Where(uc => uc.UserId == userId && uc.ClaimType == "Permission")
            .Select(uc => uc.ClaimValue)
            .ToListAsync();

        permissions.AddRange(customPermissions);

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

        if (!string.IsNullOrEmpty(scope))
        {
            claims = claims.Where(uc => uc.ClaimType.StartsWith($"{scope}.") || !uc.ClaimType.Contains("."));
        }

        return await claims.ToListAsync();
    }
}
