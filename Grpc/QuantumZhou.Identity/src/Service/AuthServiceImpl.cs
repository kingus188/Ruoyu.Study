using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using QuantumZhou.Identity.Contract.Protos;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Domain;
using QuantumZhou.Identity.Validators;

namespace QuantumZhou.Identity.Service;

public class AuthServiceImpl : AuthGrpcService.AuthGrpcServiceBase
{
    private readonly IKeyManager _keyManager;
    private readonly JwtOptions _jwtOptions;
    private readonly RefreshTokenOptions _refreshTokenOptions;
    private readonly IdentityDbContext _dbContext;
    private readonly ClaimsResolver _claimsResolver;
    private readonly ValidatorFactory _validatorFactory;
    private readonly ICallbackService? _callbackService;
    private readonly ILogger<AuthServiceImpl> _logger;

    public AuthServiceImpl(
        IKeyManager keyManager,
        JwtOptions jwtOptions,
        RefreshTokenOptions refreshTokenOptions,
        IdentityDbContext dbContext,
        ClaimsResolver claimsResolver,
        ValidatorFactory validatorFactory,
        ICallbackService? callbackService,
        ILogger<AuthServiceImpl> logger)
    {
        _keyManager = keyManager;
        _jwtOptions = jwtOptions;
        _refreshTokenOptions = refreshTokenOptions;
        _dbContext = dbContext;
        _claimsResolver = claimsResolver;
        _validatorFactory = validatorFactory;
        _callbackService = callbackService;
        _logger = logger;
    }

    public override async Task<TokenResponse> GetToken(GetTokenRequest request, ServerCallContext context)
    {
        AppRegistrationEntity? app = null;

        // 1. 验证网关 AppId/AppSecret
        if (!string.IsNullOrEmpty(request.AppId))
        {
            var appValidation = await ValidateGatewayAsync(request.AppId, request.AppSecret);
            if (!appValidation.IsSuccess)
            {
                _logger.LogWarning("网关验证失败: AppId={AppId}, Reason={Reason}", request.AppId, appValidation.ErrorMessage);
                return new TokenResponse { Success = false, Message = appValidation.ErrorMessage };
            }

            app = await _dbContext.AppRegistrations.FirstOrDefaultAsync(a => a.AppId == request.AppId);
        }

        // 2. 验证 grant_type
        if (!_validatorFactory.IsSupportedGrantType(request.GrantType))
        {
            _logger.LogWarning("不支持的 grant_type: {GrantType}", request.GrantType);
            return new TokenResponse
            {
                Success = false,
                Message = $"不支持的 grant_type: {request.GrantType}"
            };
        }

        // 3. 获取对应的验证器并验证
        var validator = _validatorFactory.GetValidator(request.GrantType)!;
        var validationResult = await validator.ValidateAsync(new ValidationRequest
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
        });

        if (!validationResult.IsSuccess)
        {
            _logger.LogWarning("身份验证失败: GrantType={GrantType}, Reason={Reason}", request.GrantType, validationResult.ErrorMessage);
            return new TokenResponse { Success = false, Message = validationResult.ErrorMessage };
        }

        var user = validationResult.User!;

        // 4. 解析基础 Claims
        var claims = await _claimsResolver.ResolveAsync(user, request.Scope);

        claims.Add(new Claim("client_type", request.ClientType ?? "Web"));
        claims.Add(new Claim("auth_method", validationResult.AuthMethod ?? request.GrantType));
        if (!string.IsNullOrEmpty(request.Scope))
        {
            claims.Add(new Claim("scope", request.Scope));
        }

        // 5. 调用业务系统回调获取扩展 Claims（缺陷1修复 - 降级处理）
        if (app?.CallbackUrl != null && _callbackService != null)
        {
            try
            {
                var externalClaims = await _callbackService.FetchExternalClaimsAsync(
                    app.CallbackUrl,
                    user.Id.ToString(),
                    request.Scope ?? string.Empty);

                if (externalClaims.Count > 0)
                {
                    _logger.LogInformation("从回调获取 {Count} 个扩展 Claims: AppId={AppId}", externalClaims.Count, app.AppId);
                    foreach (var claim in externalClaims)
                    {
                        claims.Add(claim);
                    }
                }
                else
                {
                    _logger.LogDebug("回调未返回扩展 Claims，继续使用基础 Claims: AppId={AppId}", app.AppId);
                }
            }
            catch (Exception ex)
            {
                // 回调失败时降级处理，不影响 token 生成
                _logger.LogWarning(ex, "回调请求异常，继续使用基础 Claims: AppId={AppId}, Url={Url}",
                    app.AppId, app.CallbackUrl);
            }
        }

        // 6. 生成 JWT
        var rsaKey = _keyManager.GetCurrentKey();
        var accessToken = GenerateJwtToken(claims, rsaKey, _jwtOptions.TokenExpirationHours);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(_jwtOptions.TokenExpirationHours).ToUnixTimeSeconds();

        // 7. 生成刷新令牌
        string? refreshToken = null;
        if (request.GrantType is "password" or "sms" or "wechat_code")
        {
            refreshToken = await GenerateRefreshTokenAsync(user);
        }

        if (request.GrantType == "refresh_token" && !string.IsNullOrEmpty(request.RefreshToken))
        {
            await RevokeRefreshTokenInternalAsync(request.RefreshToken);
            refreshToken = await GenerateRefreshTokenAsync(user);
        }

        var roles = claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
        var permissions = claims.Where(c => c.Type == "Permission").Select(c => c.Value).ToList();

        _logger.LogInformation(
            "Token issued: UserId={UserId}, GrantType={GrantType}, AppId={AppId}",
            user.Id, request.GrantType, request.AppId ?? "N/A");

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

    public override async Task<RegisterCallbackResponse> RegisterCallback(RegisterCallbackRequest request, ServerCallContext context)
    {
        if (string.IsNullOrEmpty(request.AppId) || string.IsNullOrEmpty(request.AppSecret))
        {
            return new RegisterCallbackResponse { Success = false, Message = "AppId 和 AppSecret 不能为空" };
        }

        var app = await _dbContext.AppRegistrations.FirstOrDefaultAsync(a => a.AppId == request.AppId);
        if (app == null)
        {
            return new RegisterCallbackResponse { Success = false, Message = "AppId 未注册" };
        }

        if (!FixedTimeEquals(app.AppSecret, request.AppSecret))
        {
            _logger.LogWarning("Callback注册失败: AppId={AppId}, Reason=AppSecret错误", request.AppId);
            return new RegisterCallbackResponse { Success = false, Message = "AppSecret 错误" };
        }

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

    public override async Task<BoolResponse> RevokeRefreshToken(RevokeRefreshTokenRequest request, ServerCallContext context)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            return new BoolResponse { Success = false };
        }

        var success = await RevokeRefreshTokenInternalAsync(request.RefreshToken);
        return new BoolResponse { Success = success };
    }

    private async Task<ValidationResult> ValidateGatewayAsync(string appId, string? appSecret)
    {
        if (string.IsNullOrEmpty(appSecret))
        {
            return ValidationResult.Failure("缺少 AppSecret");
        }

        var app = await _dbContext.AppRegistrations.FirstOrDefaultAsync(a => a.AppId == appId);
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

        if (!FixedTimeEquals(app.AppSecret, appSecret))
        {
            return ValidationResult.Failure("AppSecret 错误");
        }

        return ValidationResult.Success(null!, "Gateway");
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a == null || b == null)
            return false;
        var bytesA = Encoding.UTF8.GetBytes(a);
        var bytesB = Encoding.UTF8.GetBytes(b);
        return CryptographicOperations.FixedTimeEquals(bytesA, bytesB);
    }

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

    private async Task<bool> RevokeRefreshTokenInternalAsync(string token)
    {
        var refreshToken = await _dbContext.RefreshTokens.FirstOrDefaultAsync(r => r.Token == token);
        if (refreshToken == null) return false;

        refreshToken.IsRevoked = true;
        await _dbContext.SaveChangesAsync();
        return true;
    }

    private string GenerateJwtToken(List<Claim> claims, RsaSecurityKey key, int expirationHours)
    {
        var credentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256);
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
