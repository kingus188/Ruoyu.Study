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
using QuantumZhou.Identity.Domain.Validators;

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

        // 1. Validate gateway AppId/AppSecret
        if (!string.IsNullOrEmpty(request.AppId))
        {
            var appValidation = await ValidateGatewayAsync(request.AppId, request.AppSecret);
            if (!appValidation.IsSuccess)
            {
                _logger.LogWarning("Gateway validation failed: AppId={AppId}, Reason={Reason}", request.AppId, appValidation.ErrorMessage);
                return new TokenResponse { Success = false, Message = appValidation.ErrorMessage };
            }

            app = await _dbContext.AppRegistrations.FirstOrDefaultAsync(a => a.AppId == request.AppId);
        }

        // 2. Validate grant_type
        if (!_validatorFactory.IsSupportedGrantType(request.GrantType))
        {
            _logger.LogWarning("Unsupported grant_type: {GrantType}", request.GrantType);
            return new TokenResponse
            {
                Success = false,
                Message = $"Unsupported grant_type: {request.GrantType}"
            };
        }

        // 3. Get validator and authenticate
        var validator = _validatorFactory.GetValidator(request.GrantType)!;

        // Extract credentials from oneof
        string? username = null, password = null, phone = null, code = null, wechatCode = null, refreshToken = null;
        switch (request.CredentialCase)
        {
            case GetTokenRequest.CredentialOneofCase.Password:
                username = request.Password.Username;
                password = request.Password.Password;
                break;
            case GetTokenRequest.CredentialOneofCase.Sms:
                phone = request.Sms.Phone;
                code = request.Sms.Code;
                break;
            case GetTokenRequest.CredentialOneofCase.Wechat:
                wechatCode = request.Wechat.Code;
                break;
            case GetTokenRequest.CredentialOneofCase.RefreshToken:
                refreshToken = request.RefreshToken.RefreshToken;
                break;
        }

        var validationResult = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = request.GrantType,
            Username = username,
            Password = password,
            Phone = phone,
            Code = code,
            WechatCode = wechatCode,
            RefreshToken = refreshToken
        });

        if (!validationResult.IsSuccess)
        {
            _logger.LogWarning("Authentication failed: GrantType={GrantType}, Reason={Reason}", request.GrantType, validationResult.ErrorMessage);
            return new TokenResponse { Success = false, Message = validationResult.ErrorMessage };
        }

        var account = validationResult.Account!;

        string? displayName = validationResult.DisplayName;
        if (string.IsNullOrEmpty(displayName) && request.GrantType == IdentityConstants.GrantTypeWechat)
        {
            displayName = $"WeChat_{account.Id.ToString()[..8]}";
        }

        // 5. Resolve basic claims (permissions come from callback, not database)
        var claims = _claimsResolver.ResolveBasicClaims(account, displayName);

        claims.Add(new Claim(IdentityConstants.ClaimAuthMethod, validationResult.AuthMethod ?? request.GrantType));

        // 6. Fetch external claims from business service callback (with graceful degradation)
        if (app?.CallbackUrl != null && _callbackService != null)
        {
            try
            {
                var externalClaims = await _callbackService.FetchExternalClaimsAsync(
                    app.CallbackUrl,
                    account.Id.ToString());

                if (externalClaims.Count > 0)
                {
                    _logger.LogInformation("Fetched {Count} external claims from callback: AppId={AppId}", externalClaims.Count, app.AppId);
                    foreach (var claim in externalClaims)
                    {
                        claims.Add(claim);
                    }
                }
                else
                {
                    _logger.LogDebug("Callback returned no external claims, continuing with basic claims: AppId={AppId}", app.AppId);
                }
            }
            catch (Exception ex)
            {
                // Graceful degradation: continue with basic claims if callback fails
                _logger.LogWarning(ex, "Callback request failed, continuing with basic claims: AppId={AppId}, Url={Url}",
                    app.AppId, app.CallbackUrl);
            }
        }

        // 7. Generate JWT
        var rsaKey = _keyManager.GetCurrentKey();
        var accessToken = GenerateJwtToken(claims, rsaKey, _jwtOptions.TokenExpirationHours);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(_jwtOptions.TokenExpirationHours).ToUnixTimeSeconds();

        // 8. Generate refresh token
        string? newRefreshToken = null;
        if (request.GrantType is IdentityConstants.GrantTypePassword or IdentityConstants.GrantTypeSms or IdentityConstants.GrantTypeWechat)
        {
            newRefreshToken = await GenerateRefreshTokenAsync(account);
        }

        if (request.GrantType == IdentityConstants.GrantTypeRefreshToken && !string.IsNullOrEmpty(refreshToken))
        {
            await RevokeRefreshTokenInternalAsync(refreshToken);
            newRefreshToken = await GenerateRefreshTokenAsync(account);
        }

        var roles = claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
        var permissions = claims.Where(c => c.Type == IdentityConstants.ClaimPermission).Select(c => c.Value).ToList();

        _logger.LogInformation(
            "Token issued: AccountId={AccountId}, GrantType={GrantType}, AppId={AppId}",
            account.Id, request.GrantType, request.AppId ?? "N/A");

        return new TokenResponse
        {
            Success = true,
            Message = "Login successful",
            AccessToken = accessToken,
            RefreshToken = newRefreshToken ?? string.Empty,
            ExpiresIn = _jwtOptions.TokenExpirationHours * 3600,
            ExpiresAt = expiresAt,
            UserInfo = new UserInfo
            {
                UserId = account.Id.ToString(),
                Username = displayName ?? string.Empty,
                Phone = string.Empty,
                Email = string.Empty,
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
            return new RegisterCallbackResponse { Success = false, Message = "AppId and AppSecret are required" };
        }

        var app = await _dbContext.AppRegistrations.FirstOrDefaultAsync(a => a.AppId == request.AppId);
        if (app == null)
        {
            return new RegisterCallbackResponse { Success = false, Message = "AppId not registered" };
        }

        if (!FixedTimeEquals(app.AppSecret, request.AppSecret))
        {
            _logger.LogWarning("Callback registration failed: AppId={AppId}, Reason=AppSecret mismatch", request.AppId);
            return new RegisterCallbackResponse { Success = false, Message = "AppSecret mismatch" };
        }

        app.CallbackUrl = request.CallbackUrl;
        app.CallbackExpiresAt = DateTime.UtcNow.AddSeconds(request.TtlSeconds > 0 ? request.TtlSeconds : IdentityConstants.DefaultCallbackTtlSeconds);
        await _dbContext.SaveChangesAsync();

        return new RegisterCallbackResponse
        {
            Success = true,
            Message = "Registered successfully",
            ExpiresAt = new DateTimeOffset(app.CallbackExpiresAt.Value).ToUnixTimeSeconds()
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
            return ValidationResult.Failure("AppSecret is required");
        }

        var app = await _dbContext.AppRegistrations.FirstOrDefaultAsync(a => a.AppId == appId);
        if (app == null)
        {
            return ValidationResult.Failure("AppId not registered");
        }

        if (!app.IsActive)
        {
            return ValidationResult.Failure("App is disabled");
        }

        if (app.CallbackExpiresAt.HasValue && app.CallbackExpiresAt < DateTime.UtcNow)
        {
            return ValidationResult.Failure("App registration has expired");
        }

        if (!string.IsNullOrEmpty(app.AppSecretHash))
        {
            if (!BCrypt.Net.BCrypt.Verify(appSecret, app.AppSecretHash))
            {
                return ValidationResult.Failure("AppSecret mismatch");
            }
        }
        else
        {
            if (!FixedTimeEquals(app.AppSecret, appSecret))
            {
                return ValidationResult.Failure("AppSecret mismatch");
            }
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

    private async Task<string> GenerateRefreshTokenAsync(AccountEntity account)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var refreshToken = new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            TokenValue = token,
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
        var refreshToken = await _dbContext.RefreshTokens.FirstOrDefaultAsync(r => r.TokenValue == token);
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
            expires: DateTimeOffset.UtcNow.AddHours(expirationHours).UtcDateTime,
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public class JwtOptions
{
    public string Issuer { get; set; } = "QuantumZhou.Identity";
    public string Audience { get; set; } = "QuantumZhou.microservices";
    public int TokenExpirationHours { get; set; } = 2;

    public void Validate()
    {
        if (TokenExpirationHours <= 0)
        {
            throw new InvalidOperationException("TokenExpirationHours must be a positive number");
        }
        if (string.IsNullOrEmpty(Issuer))
        {
            throw new InvalidOperationException("Jwt Issuer cannot be empty");
        }
        if (string.IsNullOrEmpty(Audience))
        {
            throw new InvalidOperationException("Jwt Audience cannot be empty");
        }
    }
}

public class RefreshTokenOptions
{
    public int RefreshTokenExpirationDays { get; set; } = 7;

    public void Validate()
    {
        if (RefreshTokenExpirationDays <= 0)
        {
            throw new InvalidOperationException("RefreshTokenExpirationDays must be a positive number");
        }
    }
}