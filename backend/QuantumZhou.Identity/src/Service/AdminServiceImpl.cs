using System.Security.Cryptography;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Contract.Protos;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Database.Repositories;
using QuantumZhou.Identity.Domain;
using QuantumZhou.Identity.Domain.Services;
using QuantumZhou.Identity.Domain.Validators;

namespace QuantumZhou.Identity.Service;

public class AdminServiceImpl : AdminGrpcService.AdminGrpcServiceBase
{
    private readonly IdentityDbContext _dbContext;
    private readonly ILogger<AdminServiceImpl> _logger;
    private readonly IPasswordPolicy _passwordPolicy;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAccountRepository _accountRepository;
    private readonly IPasswordCredentialRepository _passwordCredentialRepository;
    private readonly IUserLoginRepository _userLoginRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly AuthMetrics _authMetrics;
    private readonly GatewayValidationService _gatewayValidator;

    public AdminServiceImpl(
        IdentityDbContext dbContext,
        ILogger<AdminServiceImpl> logger,
        IPasswordPolicy passwordPolicy,
        IPasswordHasher passwordHasher,
        IAccountRepository accountRepository,
        IPasswordCredentialRepository passwordCredentialRepository,
        IUserLoginRepository userLoginRepository,
        IUnitOfWork unitOfWork,
        AuthMetrics authMetrics,
        GatewayValidationService gatewayValidator)
    {
        _dbContext = dbContext;
        _logger = logger;
        _passwordPolicy = passwordPolicy;
        _passwordHasher = passwordHasher;
        _accountRepository = accountRepository;
        _passwordCredentialRepository = passwordCredentialRepository;
        _userLoginRepository = userLoginRepository;
        _unitOfWork = unitOfWork;
        _authMetrics = authMetrics;
        _gatewayValidator = gatewayValidator;
    }

    public override async Task<CreateUserResponse> CreatePasswordUser(CreatePasswordUserRequest request, ServerCallContext context)
    {
        var gatewayValidation = await _gatewayValidator.ValidateAsync(request.AppId, request.AppSecret);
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
            Username = request.Username,
            DisplayName = request.DisplayName ?? request.Username
        };
    }

    public override async Task<GetUserResponse> GetUserByUsername(GetUserByUsernameRequest request, ServerCallContext context)
    {
        var gatewayValidation = await _gatewayValidator.ValidateAsync(request.AppId, request.AppSecret);
        if (!gatewayValidation.IsSuccess)
        {
            return new GetUserResponse { Success = false, Message = gatewayValidation.ErrorMessage };
        }

        if (string.IsNullOrEmpty(request.Username))
        {
            return new GetUserResponse { Success = false, Message = "Username is required" };
        }

        var credential = await _passwordCredentialRepository.GetByUsernameAsync(request.Username);
        if (credential == null)
        {
            return new GetUserResponse { Success = false, Message = "User not found" };
        }

        var account = await _accountRepository.GetByIdAsync(credential.AccountId);
        if (account == null)
        {
            return new GetUserResponse { Success = false, Message = "Account not found" };
        }

        return new GetUserResponse
        {
            Success = true,
            Message = "User found",
            User = new UserDetailInfo
            {
                UserId = account.Id.ToString(),
                Username = credential.Username,
                IsActive = account.IsActive,
                Remark = account.Remark ?? string.Empty,
                CreatedAt = new DateTimeOffset(account.CreatedAt).ToUnixTimeSeconds(),
                DisplayName = credential.Username
            }
        };
    }

    public override async Task<GetUserResponse> GetUserByPhone(GetUserByPhoneRequest request, ServerCallContext context)
    {
        var gatewayValidation = await _gatewayValidator.ValidateAsync(request.AppId, request.AppSecret);
        if (!gatewayValidation.IsSuccess)
        {
            return new GetUserResponse { Success = false, Message = gatewayValidation.ErrorMessage };
        }

        if (string.IsNullOrEmpty(request.Phone))
        {
            return new GetUserResponse { Success = false, Message = "Phone is required" };
        }

        var userLogin = await _userLoginRepository.GetBySmsPhoneAsync(request.Phone);
        if (userLogin == null)
        {
            return new GetUserResponse { Success = false, Message = "User not found by phone" };
        }

        var account = await _accountRepository.GetByIdAsync(userLogin.AccountId);
        if (account == null)
        {
            return new GetUserResponse { Success = false, Message = "Account not found" };
        }

        var credential = await _passwordCredentialRepository.GetByAccountIdAsync(account.Id);

        return new GetUserResponse
        {
            Success = true,
            Message = "User found",
            User = new UserDetailInfo
            {
                UserId = account.Id.ToString(),
                Username = credential?.Username ?? request.Phone,
                IsActive = account.IsActive,
                Remark = account.Remark ?? string.Empty,
                CreatedAt = new DateTimeOffset(account.CreatedAt).ToUnixTimeSeconds(),
                DisplayName = credential?.Username ?? request.Phone
            }
        };
    }

    public override async Task<AdminBoolResponse> UpdateUserRemark(UpdateUserRemarkRequest request, ServerCallContext context)
    {
        var gatewayValidation = await _gatewayValidator.ValidateAsync(request.AppId, request.AppSecret);
        if (!gatewayValidation.IsSuccess)
        {
            return new AdminBoolResponse { Success = false, Message = gatewayValidation.ErrorMessage };
        }

        if (string.IsNullOrEmpty(request.UserId) || !Guid.TryParse(request.UserId, out var userId))
        {
            return new AdminBoolResponse { Success = false, Message = "Invalid user ID" };
        }

        var account = await _accountRepository.GetByIdAsync(userId);
        if (account == null)
        {
            return new AdminBoolResponse { Success = false, Message = "Account not found" };
        }

        account.Remark = request.Remark;
        await _accountRepository.UpdateAsync(account);
        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation("User remark updated: UserId={UserId}, Remark={Remark}", userId, request.Remark);

        return new AdminBoolResponse { Success = true, Message = "Remark updated successfully" };
    }

    public override async Task<AdminBoolResponse> SetUserActiveStatus(SetUserActiveStatusRequest request, ServerCallContext context)
    {
        var gatewayValidation = await _gatewayValidator.ValidateAsync(request.AppId, request.AppSecret);
        if (!gatewayValidation.IsSuccess)
        {
            return new AdminBoolResponse { Success = false, Message = gatewayValidation.ErrorMessage };
        }

        if (string.IsNullOrEmpty(request.UserId) || !Guid.TryParse(request.UserId, out var userId))
        {
            return new AdminBoolResponse { Success = false, Message = "Invalid user ID" };
        }

        var account = await _accountRepository.GetByIdAsync(userId);
        if (account == null)
        {
            return new AdminBoolResponse { Success = false, Message = "Account not found" };
        }

        account.IsActive = request.IsActive;
        await _accountRepository.UpdateAsync(account);
        await _unitOfWork.SaveChangesAsync();

        _logger.LogInformation("User status updated: UserId={UserId}, IsActive={IsActive}", userId, request.IsActive);

        return new AdminBoolResponse { Success = true, Message = $"User {(request.IsActive ? "enabled" : "disabled")} successfully" };
    }

    public override async Task<CreateAppRegistrationResponse> CreateAppRegistration(CreateAppRegistrationRequest request, ServerCallContext context)
    {
        var gatewayValidation = await _gatewayValidator.ValidateAsync(request.AppId, request.AppSecret);
        if (!gatewayValidation.IsSuccess)
        {
            return new CreateAppRegistrationResponse { Success = false, Message = gatewayValidation.ErrorMessage };
        }

        if (string.IsNullOrWhiteSpace(request.AppName))
        {
            return new CreateAppRegistrationResponse { Success = false, Message = "AppName is required" };
        }

        var newAppId = Guid.NewGuid().ToString("N");
        var newAppSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        var appRegistration = new AppRegistrationEntity
        {
            Id = Guid.NewGuid(),
            AppId = newAppId,
            AppSecretHash = BCrypt.Net.BCrypt.HashPassword(newAppSecret),
            AppName = request.AppName,
            CallbackUrl = request.CallbackUrl,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _dbContext.AppRegistrations.AddAsync(appRegistration);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("New app registration created: AppId={AppId}, AppName={AppName}", newAppId, request.AppName);

        return new CreateAppRegistrationResponse
        {
            Success = true,
            Message = "App registration created successfully. Save the AppSecret securely - it will not be shown again.",
            NewAppId = newAppId,
            NewAppSecret = newAppSecret
        };
    }
}
