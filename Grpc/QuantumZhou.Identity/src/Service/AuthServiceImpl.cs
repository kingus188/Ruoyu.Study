using System.Security.Claims;
using System.Security.Cryptography;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using QuantumZhou.Identity.Contract.Protos;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Database.Repositories;
using QuantumZhou.Identity.Domain;
using QuantumZhou.Identity.Domain.Services;
using QuantumZhou.Identity.Domain.Validators;

namespace QuantumZhou.Identity.Service;

public class AuthServiceImpl : AuthGrpcService.AuthGrpcServiceBase
{
    private readonly IKeyManager _keyManager;
    private readonly ITokenService _tokenService;
    private readonly JwtOptions _jwtOptions;
    private readonly RefreshTokenOptions _refreshTokenOptions;
    private readonly IdentityDbContext _dbContext;
    private readonly ClaimsResolver _claimsResolver;
    private readonly ValidatorFactory _validatorFactory;
    private readonly ICallbackService? _callbackService;
    private readonly AuthMetrics _authMetrics;
    private readonly ILogger<AuthServiceImpl> _logger;
    private readonly IPasswordPolicy _passwordPolicy;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAccountRepository _accountRepository;
    private readonly IPasswordCredentialRepository _passwordCredentialRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AuthServiceImpl(
        IKeyManager keyManager,
        ITokenService tokenService,
        JwtOptions jwtOptions,
        RefreshTokenOptions refreshTokenOptions,
        IdentityDbContext dbContext,
        ClaimsResolver claimsResolver,
        ValidatorFactory validatorFactory,
        ICallbackService? callbackService,
        AuthMetrics authMetrics,
        ILogger<AuthServiceImpl> logger,
        IPasswordPolicy passwordPolicy,
        IPasswordHasher passwordHasher,
        IAccountRepository accountRepository,
        IPasswordCredentialRepository passwordCredentialRepository,
        IUnitOfWork unitOfWork)
    {
        _keyManager = keyManager;
        _tokenService = tokenService;
        _jwtOptions = jwtOptions;
        _refreshTokenOptions = refreshTokenOptions;
        _dbContext = dbContext;
        _claimsResolver = claimsResolver;
        _validatorFactory = validatorFactory;
        _callbackService = callbackService;
        _authMetrics = authMetrics;
        _logger = logger;
        _passwordPolicy = passwordPolicy;
        _passwordHasher = passwordHasher;
        _accountRepository = accountRepository;
        _passwordCredentialRepository = passwordCredentialRepository;
        _unitOfWork = unitOfWork;
    }

    public override async Task<TokenResponse> GetToken(GetTokenRequest request, ServerCallContext context)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        AppRegistrationEntity? app = null;

        // 1. Validate gateway AppId/AppSecret
        if (!string.IsNullOrEmpty(request.AppId))
        {
            var appValidation = await ValidateGatewayAsync(request.AppId, request.AppSecret);
            if (!appValidation.IsSuccess)
            {
                stopwatch.Stop();
                _authMetrics.RecordLoginFailure(request.GrantType, "gateway_validation_failed");
                _authMetrics.RecordLoginDuration(stopwatch.Elapsed.TotalMilliseconds, request.GrantType);
                _logger.LogWarning("Gateway validation failed: AppId={AppId}, Reason={Reason}", request.AppId, appValidation.ErrorMessage);
                return new TokenResponse { Success = false, Message = appValidation.ErrorMessage };
            }

            app = await _dbContext.AppRegistrations.FirstOrDefaultAsync(a => a.AppId == request.AppId);
        }

        // 2. Validate grant_type
        if (!_validatorFactory.IsSupportedGrantType(request.GrantType))
        {
            stopwatch.Stop();
            _authMetrics.RecordLoginFailure(request.GrantType, "unsupported_grant_type");
            _authMetrics.RecordLoginDuration(stopwatch.Elapsed.TotalMilliseconds, request.GrantType);
            _logger.LogWarning("Unsupported grant_type: {GrantType}", request.GrantType);
            return new TokenResponse
            {
                Success = false,
                Message = $"Unsupported grant_type: {request.GrantType}"
            };
        }

        // 3. Get validator and authenticate
        var validator = _validatorFactory.GetValidator(request.GrantType);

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
            stopwatch.Stop();
            _authMetrics.RecordLoginFailure(request.GrantType, validationResult.ErrorMessage ?? "authentication_failed");
            _authMetrics.RecordLoginDuration(stopwatch.Elapsed.TotalMilliseconds, request.GrantType);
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
        var accessToken = _tokenService.GenerateJwtToken(claims, rsaKey, _jwtOptions.TokenExpirationHours);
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

        stopwatch.Stop();
        _authMetrics.RecordLoginSuccess(request.GrantType);
        _authMetrics.RecordLoginDuration(stopwatch.Elapsed.TotalMilliseconds, request.GrantType);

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

        if (!BCrypt.Net.BCrypt.Verify(request.AppSecret, app.AppSecretHash))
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

        if (!BCrypt.Net.BCrypt.Verify(appSecret, app.AppSecretHash))
        {
            return ValidationResult.Failure("AppSecret mismatch");
        }

        return ValidationResult.Success(new AccountEntity { Id = Guid.Empty }, "Gateway");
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

    public override async Task<CreateUserResponse> CreatePasswordUser(CreatePasswordUserRequest request, ServerCallContext context)
    {
        var gatewayValidation = await ValidateGatewayAsync(request.AppId, request.AppSecret);
        if (!gatewayValidation.IsSuccess)
        {
            return new CreateUserResponse { Success = false, Message = gatewayValidation.ErrorMessage };
        }

        if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
        {
            return new CreateUserResponse { Success = false, Message = "Username and password are required" };
        }

        if (!_passwordPolicy.Validate(request.Password, out var policyError))
        {
            return new CreateUserResponse { Success = false, Message = policyError };
        }

        if (await _passwordCredentialRepository.ExistsByUsernameAsync(request.Username))
        {
            return new CreateUserResponse { Success = false, Message = "Username already exists" };
        }

        var account = new AccountEntity
        {
            Id = Guid.NewGuid(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            Remark = request.Remark
        };
        await _accountRepository.AddAsync(account);

        var credential = new PasswordCredentialEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            Username = request.Username,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            CreatedAt = DateTime.UtcNow
        };
        await _passwordCredentialRepository.AddAsync(credential);

        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation("New password user created: UserId={UserId}, Username={Username}, CreatedBy={AppId}",
            account.Id, request.Username, request.AppId);

        _authMetrics.RecordAccountCreation("admin_create");

        return new CreateUserResponse
        {
            Success = true,
            Message = "User created successfully",
            UserId = account.Id.ToString(),
            Username = request.Username
        };
    }

}