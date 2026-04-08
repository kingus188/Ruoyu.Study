using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using QuantumZhou.Identity.Contract.Protos;
using Ruoyu.Study.Auth.Database;
using Ruoyu.Study.Auth.Database.Entity;
using Ruoyu.Study.Auth.Domain;
using Ruoyu.Study.Auth.Validators;

namespace Ruoyu.Study.Auth.Service;

public class AuthServiceImpl : AuthGrpcService.AuthGrpcServiceBase
{
    private readonly RsaSecurityKey _rsaKey;
    private readonly JwtOptions _jwtOptions;
    private readonly RefreshTokenOptions _refreshTokenOptions;
    private readonly IdentityDbContext _dbContext;
    private readonly ClaimsResolver _claimsResolver;
    private readonly ValidatorFactory _validatorFactory;

    public AuthServiceImpl(
        RsaSecurityKey rsaKey,
        JwtOptions jwtOptions,
        RefreshTokenOptions refreshTokenOptions,
        IdentityDbContext dbContext,
        ClaimsResolver claimsResolver,
        ValidatorFactory validatorFactory)
    {
        _rsaKey = rsaKey;
        _jwtOptions = jwtOptions;
        _refreshTokenOptions = refreshTokenOptions;
        _dbContext = dbContext;
        _claimsResolver = claimsResolver;
        _validatorFactory = validatorFactory;
    }

    /// <summary>
    /// 统一的 Token 获取接口 (OAuth2 grant_type 模式)
    /// </summary>
    public override async Task<TokenResponse> GetToken(GetTokenRequest request, ServerCallContext context)
    {
        // 1. 验证网关 AppId/AppSecret
        if (!string.IsNullOrEmpty(request.AppId))
        {
            var appValidation = await ValidateGatewayAsync(request.AppId, request.AppSecret);
            if (!appValidation.IsSuccess)
            {
                return new TokenResponse
                {
                    Success = false,
                    Message = appValidation.ErrorMessage
                };
            }
        }

        // 2. 验证 grant_type
        if (!_validatorFactory.IsSupportedGrantType(request.GrantType))
        {
            return new TokenResponse
            {
                Success = false,
                Message = $"不支持的 grant_type: {request.GrantType}, 支持的类型: {string.Join(", ", _validatorFactory.GetSupportedGrantTypes())}"
            };
        }

        // 3. 获取对应的验证器并验证
        var validator = _validatorFactory.GetValidator(request.GrantType)!;
        var validationRequest = new ValidationRequest
        {
            GrantType = request.GrantType,
            Username = request.Username,
            Password = request.Password,
            Phone = request.Phone,
            Code = request.Code,
            WechatCode = request.WechatCode,
            RefreshToken = request.RefreshToken,
            Scope = request.Scope,
            ClientType = request.ClientType
        };

        var validationResult = await validator.ValidateAsync(validationRequest);
        if (!validationResult.IsSuccess)
        {
            return new TokenResponse
            {
                Success = false,
                Message = validationResult.ErrorMessage
            };
        }

        var user = validationResult.User!;

        // 4. 解析用户的所有 Claims (角色 + 权限)
        var claims = await _claimsResolver.ResolveAsync(user, request.Scope);

        // 5. 添加客户端类型和认证方式
        claims.Add(new Claim("client_type", request.ClientType ?? "Web"));
        claims.Add(new Claim("auth_method", validationResult.AuthMethod ?? request.GrantType));
        if (!string.IsNullOrEmpty(request.Scope))
        {
            claims.Add(new Claim("scope", request.Scope));
        }

        // 6. 生成 JWT 访问令牌
        var accessToken = GenerateJwtToken(claims, _jwtOptions.TokenExpirationHours);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(_jwtOptions.TokenExpirationHours).ToUnixTimeSeconds();

        // 7. 如果是密码或短信登录，生成刷新令牌
        string? refreshToken = null;
        if (request.GrantType == "password" || request.GrantType == "sms" || request.GrantType == "wechat_code")
        {
            refreshToken = await GenerateRefreshTokenAsync(user);
        }

        // 8. 如果是刷新令牌模式，吊销旧刷新令牌
        if (request.GrantType == "refresh_token" && !string.IsNullOrEmpty(request.RefreshToken))
        {
            await RevokeRefreshTokenInternalAsync(request.RefreshToken);
            // 生成新的刷新令牌
            refreshToken = await GenerateRefreshTokenAsync(user);
        }

        // 9. 获取用户的角色和权限列表
        var roles = claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
        var permissions = claims.Where(c => c.Type == "Permission").Select(c => c.Value).ToList();

        return new TokenResponse
        {
            Success = true,
            Message = "登录成功",
            AccessToken = accessToken,
            RefreshToken = refreshToken ?? string.Empty,
            ExpiresIn = _jwtOptions.TokenExpirationHours * 3600,
            ExpiresAt = expiresAt,
            UserInfo = new UserInfo
            {
                UserId = user.Id.ToString(),
                Username = user.Username,
                Phone = user.Phone ?? string.Empty,
                Email = user.Email ?? string.Empty,
                ClientType = request.ClientType ?? "Web",
                AuthMethod = validationResult.AuthMethod ?? request.GrantType,
                Roles = { roles },
                Permissions = { permissions }
            }
        };
    }

    /// <summary>
    /// 注册业务系统回调 (用于动态注入权限)
    /// </summary>
    public override async Task<RegisterCallbackResponse> RegisterCallback(RegisterCallbackRequest request, ServerCallContext context)
    {
        if (string.IsNullOrEmpty(request.AppId) || string.IsNullOrEmpty(request.AppSecret))
        {
            return new RegisterCallbackResponse
            {
                Success = false,
                Message = "AppId 和 AppSecret 不能为空"
            };
        }

        var app = await _dbContext.AppRegistrations
            .FirstOrDefaultAsync(a => a.AppId == request.AppId);

        if (app == null)
        {
            return new RegisterCallbackResponse
            {
                Success = false,
                Message = "AppId 未注册"
            };
        }

        if (app.AppSecret != request.AppSecret)
        {
            return new RegisterCallbackResponse
            {
                Success = false,
                Message = "AppSecret 错误"
            };
        }

        // 更新回调地址和过期时间
        app.CallbackUrl = request.CallbackUrl;
        app.ExpiresAt = DateTime.UtcNow.AddSeconds(request.TtlSeconds > 0 ? request.TtlSeconds : 3600);
        await _dbContext.SaveChangesAsync();

        return new RegisterCallbackResponse
        {
            Success = true,
            Message = "注册成功",
            ExpiresAt = new DateTimeOffset(app.ExpiresAt.Value).ToUnixTimeSeconds()
        };
    }

    /// <summary>
    /// 吊销刷新令牌
    /// </summary>
    public override async Task<BoolResponse> RevokeRefreshToken(RevokeRefreshTokenRequest request, ServerCallContext context)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            return new BoolResponse { Success = false };
        }

        var success = await RevokeRefreshTokenInternalAsync(request.RefreshToken);
        return new BoolResponse { Success = success };
    }

    /// <summary>
    /// 验证网关身份
    /// </summary>
    private async Task<ValidationResult> ValidateGatewayAsync(string appId, string? appSecret)
    {
        if (string.IsNullOrEmpty(appSecret))
        {
            return ValidationResult.Failure("缺少 AppSecret");
        }

        var app = await _dbContext.AppRegistrations
            .FirstOrDefaultAsync(a => a.AppId == appId);

        if (app == null)
        {
            return ValidationResult.Failure("AppId 未注册");
        }

        if (!app.IsActive)
        {
            return ValidationResult.Failure("App 已禁用");
        }

        if (app.ExpiresAt.HasValue && app.ExpiresAt < DateTime.UtcNow)
        {
            return ValidationResult.Failure("App 注册已过期");
        }

        if (app.AppSecret != appSecret)
        {
            return ValidationResult.Failure("AppSecret 错误");
        }

        return ValidationResult.Success(null!, "Gateway");
    }

    /// <summary>
    /// 生成刷新令牌
    /// </summary>
    private async Task<string> GenerateRefreshTokenAsync(UserEntity user)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var refreshToken = new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = token,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(_refreshTokenOptions.RefreshTokenExpirationDays),
            IsRevoked = false
        };

        _dbContext.RefreshTokens.Add(refreshToken);
        await _dbContext.SaveChangesAsync();

        return token;
    }

    /// <summary>
    /// 吊销刷新令牌
    /// </summary>
    private async Task<bool> RevokeRefreshTokenInternalAsync(string token)
    {
        var refreshToken = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(r => r.Token == token);

        if (refreshToken == null)
        {
            return false;
        }

        refreshToken.IsRevoked = true;
        await _dbContext.SaveChangesAsync();
        return true;
    }

    /// <summary>
    /// 生成 JWT 令牌
    /// </summary>
    private string GenerateJwtToken(List<Claim> claims, int expirationHours)
    {
        var credentials = new SigningCredentials(_rsaKey, SecurityAlgorithms.RsaSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(expirationHours),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public class JwtOptions
{
    public string Issuer { get; set; } = "QuantumZhou.Identity";
    public string Audience { get; set; } = "QuantumZhou.microservices";
    public int TokenExpirationHours { get; set; } = 2;
}

public class RefreshTokenOptions
{
    public int RefreshTokenExpirationDays { get; set; } = 7;
}
