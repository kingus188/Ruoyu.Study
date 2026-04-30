using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Database.Repositories;
using QuantumZhou.Identity.Domain;
using QuantumZhou.Identity.Domain.Services;
using QuantumZhou.Identity.Domain.Validators;

namespace QuantumZhou.Identity.Host;

internal static class AdminApi
{
    private const string AdminGroupPath = "/api/admin";

    public static void MapAdminApi(this WebApplication app)
    {
        var group = app.MapGroup(AdminGroupPath);

        group.MapPost("/session/login", LoginAsync).AllowAnonymous();
        group.MapGet("/session/me", GetCurrentSessionAsync).RequireAuthorization("AdminSession");
        group.MapPost("/session/logout", (Delegate)LogoutAsync).RequireAuthorization("AdminSession");

        var protectedGroup = group.MapGroup(string.Empty)
            .RequireAuthorization("AdminSession");

        protectedGroup.MapGet("/users", GetUsersAsync);
        protectedGroup.MapPost("/users", CreateUserAsync);
        protectedGroup.MapPost("/users/phone", CreatePhoneUserAsync);
        protectedGroup.MapPatch("/users/{userId:guid}/remark", UpdateUserRemarkAsync);
        protectedGroup.MapPatch("/users/{userId:guid}/status", UpdateUserStatusAsync);

        protectedGroup.MapGet("/apps", GetAppsAsync);
        protectedGroup.MapPost("/apps", CreateAppAsync);
        protectedGroup.MapPut("/apps/{appId}/callback", UpdateCallbackAsync);
        protectedGroup.MapDelete("/apps/{appId}", DeleteAppAsync);
        protectedGroup.MapPost("/apps/{appId}/reset-secret", ResetAppSecretAsync);

        protectedGroup.MapPost("/tokens/revoke", RevokeRefreshTokenAsync);
    }

    private static async Task<IResult> LoginAsync(
        AdminLoginRequest request,
        HttpContext httpContext,
        ValidatorFactory validatorFactory,
        IOptions<AdminWebOptions> adminWebOptions)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.BadRequest(new AdminApiErrorResponse("用户名和密码不能为空。"));
        }

        var validator = validatorFactory.GetValidator(IdentityConstants.GrantTypePassword);
        var result = await validator.ValidateAsync(new ValidationRequest
        {
            GrantType = IdentityConstants.GrantTypePassword,
            Username = request.Username.Trim(),
            Password = request.Password
        });

        if (!result.IsSuccess || result.Account == null)
        {
            return Results.Json(new { message = result.ErrorMessage ?? "登录失败。" }, statusCode: StatusCodes.Status401Unauthorized);
        }

        var username = result.DisplayName ?? request.Username.Trim();
        if (!IsAdminUsernameAllowed(username, adminWebOptions.Value))
        {
            return Results.Json(new { message = "当前账号未被授予管理后台访问权限。" }, statusCode: StatusCodes.Status403Forbidden);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, result.Account.Id.ToString()),
            new(ClaimTypes.Name, username),
            new("admin_access", "true")
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = request.RememberMe,
                AllowRefresh = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(request.RememberMe ? 7 * 24 : 12)
            });

        return Results.Ok(new AdminSessionResponse(
            result.Account.Id.ToString(),
            username,
            true,
            AdminUsernamesConfigured: adminWebOptions.Value.AdminUsernames.Length > 0));
    }

    private static Ok<AdminSessionResponse> GetCurrentSessionAsync(
        ClaimsPrincipal user,
        IOptions<AdminWebOptions> adminWebOptions)
    {
        var accountId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var username = user.Identity?.Name ?? string.Empty;
        return TypedResults.Ok(new AdminSessionResponse(
            accountId,
            username,
            true,
            adminWebOptions.Value.AdminUsernames.Length > 0));
    }

    private static async Task<IResult> LogoutAsync(HttpContext httpContext)
    {
        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return TypedResults.Ok(new AdminOperationResponse(true, "已退出登录。"));
    }

    private static bool IsAdminUsernameAllowed(string username, AdminWebOptions options)
    {
        if (options.AdminUsernames.Length == 0)
        {
            return true;
        }

        return options.AdminUsernames.Any(item =>
            string.Equals(item?.Trim(), username, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<Ok<AdminPagedResponse<AdminUserListItemResponse>>> GetUsersAsync(
        string? username,
        string? phone,
        int? page,
        int? pageSize,
        IdentityDbContext dbContext)
    {
        var normalizedPage = page.GetValueOrDefault(1) < 1 ? 1 : page.GetValueOrDefault(1);
        var normalizedPageSize = pageSize.GetValueOrDefault(20);
        if (normalizedPageSize < 1)
        {
            normalizedPageSize = 20;
        }

        normalizedPageSize = Math.Min(normalizedPageSize, 100);

        var searchTerm = username?.Trim();

        var query = dbContext.Accounts
            .AsNoTracking()
            .Where(account =>
                (string.IsNullOrWhiteSpace(searchTerm) ||
                 dbContext.PasswordCredentials.Any(credential =>
                     credential.AccountId == account.Id &&
                     EF.Functions.Like(credential.Username, $"%{searchTerm}%")) ||
                 EF.Functions.Like(account.Remark, $"%{searchTerm}%")) &&
                (string.IsNullOrWhiteSpace(phone) ||
                 dbContext.UserLogins.Any(login =>
                     login.AccountId == account.Id &&
                     login.ProviderName == IdentityConstants.AuthMethodSms &&
                     EF.Functions.Like(login.ProviderUserId, $"%{phone}%"))));

        var total = await query.CountAsync();

        var users = await query
            .OrderByDescending(account => account.CreatedAt)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(account => new
            {
                account.Id,
                account.IsActive,
                account.Remark,
                account.CreatedAt,
                Username = dbContext.PasswordCredentials
                    .Where(credential => credential.AccountId == account.Id)
                    .Select(credential => credential.Username)
                    .FirstOrDefault(),
                Phone = dbContext.UserLogins
                    .Where(login => login.AccountId == account.Id && login.ProviderName == IdentityConstants.AuthMethodSms)
                    .Select(login => login.ProviderUserId)
                    .FirstOrDefault()
            })
            .ToListAsync();

        var items = users.Select(user =>
        {
            var name = user.Username ?? user.Phone ?? string.Empty;
            var displayName = !string.IsNullOrWhiteSpace(user.Username)
                ? user.Username
                : (!string.IsNullOrWhiteSpace(user.Phone) ? user.Phone : user.Id.ToString()[..8]);
            return new AdminUserListItemResponse(
                user.Id.ToString(),
                name,
                user.Phone ?? string.Empty,
                user.IsActive,
                user.Remark ?? string.Empty,
                new DateTimeOffset(user.CreatedAt).ToUnixTimeSeconds(),
                displayName);
        })
            .ToList();

        return TypedResults.Ok(new AdminPagedResponse<AdminUserListItemResponse>(items, total, normalizedPage, normalizedPageSize));
    }

    private static async Task<Results<Ok<AdminCreateUserResponse>, BadRequest<AdminApiErrorResponse>>> CreateUserAsync(
        AdminCreateUserRequest request,
        IPasswordPolicy passwordPolicy,
        IPasswordHasher passwordHasher,
        IAccountRepository accountRepository,
        IPasswordCredentialRepository passwordCredentialRepository,
        IUnitOfWork unitOfWork,
        ILoggerFactory loggerFactory)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse("用户名和密码不能为空。"));
        }

        if (!passwordPolicy.Validate(request.Password, out var policyError))
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse(policyError));
        }

        if (await passwordCredentialRepository.ExistsByUsernameAsync(request.Username))
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse("用户名已存在。"));
        }

        var account = new AccountEntity
        {
            Id = Guid.NewGuid(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            Remark = request.Remark?.Trim()
        };
        await accountRepository.AddAsync(account);

        var credential = new PasswordCredentialEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            Username = request.Username.Trim(),
            PasswordHash = passwordHasher.HashPassword(request.Password),
            CreatedAt = DateTime.UtcNow
        };
        await passwordCredentialRepository.AddAsync(credential);
        await unitOfWork.SaveChangesAsync();

        loggerFactory.CreateLogger("AdminApi").LogInformation(
            "User created from Admin API: UserId={UserId}, Username={Username}",
            account.Id,
            credential.Username);

        return TypedResults.Ok(new AdminCreateUserResponse(
            account.Id.ToString(),
            credential.Username,
            request.DisplayName?.Trim() ?? credential.Username,
            account.IsActive,
            account.Remark ?? string.Empty,
            new DateTimeOffset(account.CreatedAt).ToUnixTimeSeconds()));
    }

    private static async Task<Results<Ok<AdminCreateUserResponse>, BadRequest<AdminApiErrorResponse>>> CreatePhoneUserAsync(
        AdminCreatePhoneUserRequest request,
        IAccountRepository accountRepository,
        IUserLoginRepository userLoginRepository,
        IUnitOfWork unitOfWork,
        ILoggerFactory loggerFactory)
    {
        if (string.IsNullOrWhiteSpace(request.Phone))
            return TypedResults.BadRequest(new AdminApiErrorResponse("Phone number is required."));

        var phone = request.Phone.Trim();
        var existingLogin = await userLoginRepository.GetBySmsPhoneAsync(phone);
        if (existingLogin != null)
            return TypedResults.BadRequest(new AdminApiErrorResponse("Phone number already registered."));

        var account = new AccountEntity
        {
            Id = Guid.NewGuid(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            Remark = request.Remark?.Trim()
        };
        await accountRepository.AddAsync(account);

        var userLogin = new UserLoginEntity
        {
            Id = Guid.NewGuid(),
            AccountId = account.Id,
            ProviderName = IdentityConstants.AuthMethodSms,
            ProviderUserId = phone
        };
        await userLoginRepository.AddAsync(userLogin);
        await unitOfWork.SaveChangesAsync();

        loggerFactory.CreateLogger("AdminApi").LogInformation(
            "Phone user created from Admin API: AccountId={AccountId}, Phone={Phone}",
            account.Id,
            phone);

        return TypedResults.Ok(new AdminCreateUserResponse(
            account.Id.ToString(),
            phone,
            request.DisplayName?.Trim() ?? phone,
            account.IsActive,
            account.Remark ?? string.Empty,
            new DateTimeOffset(account.CreatedAt).ToUnixTimeSeconds()));
    }

    private static async Task<Results<Ok<AdminOperationResponse>, NotFound<AdminApiErrorResponse>>> UpdateUserRemarkAsync(
        Guid userId,
        AdminUpdateRemarkRequest request,
        IAccountRepository accountRepository,
        IUnitOfWork unitOfWork)
    {
        var account = await accountRepository.GetByIdAsync(userId);
        if (account == null)
        {
            return TypedResults.NotFound(new AdminApiErrorResponse("用户不存在。"));
        }

        account.Remark = request.Remark?.Trim();
        await accountRepository.UpdateAsync(account);
        await unitOfWork.SaveChangesAsync();

        return TypedResults.Ok(new AdminOperationResponse(true, "备注已更新。"));
    }

    private static async Task<Results<Ok<AdminOperationResponse>, NotFound<AdminApiErrorResponse>>> UpdateUserStatusAsync(
        Guid userId,
        AdminUpdateStatusRequest request,
        IAccountRepository accountRepository,
        IUnitOfWork unitOfWork)
    {
        var account = await accountRepository.GetByIdAsync(userId);
        if (account == null)
        {
            return TypedResults.NotFound(new AdminApiErrorResponse("用户不存在。"));
        }

        account.IsActive = request.IsActive;
        await accountRepository.UpdateAsync(account);
        await unitOfWork.SaveChangesAsync();

        return TypedResults.Ok(new AdminOperationResponse(true, request.IsActive ? "用户已启用。" : "用户已禁用。"));
    }

    private static async Task<Ok<IReadOnlyList<AdminAppListItemResponse>>> GetAppsAsync(IdentityDbContext dbContext)
    {
        var apps = await dbContext.AppRegistrations
            .AsNoTracking()
            .OrderByDescending(app => app.CreatedAt)
            .Select(app => new
            {
                app.AppId,
                app.AppName,
                app.CallbackUrl,
                app.CallbackExpiresAt,
                app.IsActive,
                app.CreatedAt
            })
            .ToListAsync();

        var items = apps.Select(app => new AdminAppListItemResponse(
            app.AppId,
            app.AppName,
            app.CallbackUrl ?? string.Empty,
            app.CallbackExpiresAt.HasValue ? new DateTimeOffset(app.CallbackExpiresAt.Value).ToUnixTimeSeconds() : null,
            app.IsActive,
            new DateTimeOffset(app.CreatedAt).ToUnixTimeSeconds()))
            .ToList();

        return TypedResults.Ok((IReadOnlyList<AdminAppListItemResponse>)items);
    }

    private static async Task<Results<Ok<AdminCreateAppResponse>, BadRequest<AdminApiErrorResponse>>> CreateAppAsync(
        AdminCreateAppRequest request,
        IAppRegistrationRepository appRegistrationRepository,
        IUnitOfWork unitOfWork)
    {
        if (string.IsNullOrWhiteSpace(request.AppName))
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse("应用名称不能为空。"));
        }

        var newAppId = Guid.NewGuid().ToString("N");
        var newAppSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        var app = new AppRegistrationEntity
        {
            Id = Guid.NewGuid(),
            AppId = newAppId,
            AppSecretHash = BCrypt.Net.BCrypt.HashPassword(newAppSecret),
            AppName = request.AppName.Trim(),
            CallbackUrl = string.IsNullOrWhiteSpace(request.CallbackUrl) ? null : request.CallbackUrl.Trim(),
            CallbackExpiresAt = string.IsNullOrWhiteSpace(request.CallbackUrl)
                ? null
                : DateTime.UtcNow.AddSeconds(request.TtlSeconds > 0 ? request.TtlSeconds : IdentityConstants.DefaultCallbackTtlSeconds),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await appRegistrationRepository.AddAsync(app);
        await unitOfWork.SaveChangesAsync();

        return TypedResults.Ok(new AdminCreateAppResponse(
            app.AppId,
            newAppSecret,
            app.AppName,
            app.CallbackUrl ?? string.Empty,
            app.CallbackExpiresAt.HasValue ? new DateTimeOffset(app.CallbackExpiresAt.Value).ToUnixTimeSeconds() : null));
    }

    private static async Task<Results<Ok<AdminOperationResponse>, NotFound<AdminApiErrorResponse>>> UpdateCallbackAsync(
        string appId,
        AdminUpdateCallbackRequest request,
        IAppRegistrationRepository appRegistrationRepository,
        IUnitOfWork unitOfWork)
    {
        var app = await appRegistrationRepository.GetByAppIdAsync(appId);
        if (app == null)
        {
            return TypedResults.NotFound(new AdminApiErrorResponse("应用不存在。"));
        }

        if (string.IsNullOrWhiteSpace(request.CallbackUrl))
        {
            app.CallbackUrl = null;
            app.CallbackExpiresAt = null;
        }
        else
        {
            app.CallbackUrl = request.CallbackUrl.Trim();
            app.CallbackExpiresAt = DateTime.UtcNow.AddSeconds(request.TtlSeconds > 0 ? request.TtlSeconds : IdentityConstants.DefaultCallbackTtlSeconds);
        }

        app.IsActive = request.IsActive;
        await unitOfWork.SaveChangesAsync();

        return TypedResults.Ok(new AdminOperationResponse(true, "回调配置已更新。"));
    }

    private static async Task<Results<Ok<AdminOperationResponse>, NotFound<AdminApiErrorResponse>>> DeleteAppAsync(
        string appId,
        IAppRegistrationRepository appRegistrationRepository,
        IUnitOfWork unitOfWork)
    {
        var app = await appRegistrationRepository.GetByAppIdAsync(appId);
        if (app == null)
        {
            return TypedResults.NotFound(new AdminApiErrorResponse("应用不存在。"));
        }

        await appRegistrationRepository.DeleteAsync(app);
        await unitOfWork.SaveChangesAsync();

        return TypedResults.Ok(new AdminOperationResponse(true, "应用已删除。"));
    }

    private static async Task<Results<Ok<AdminCreateAppResponse>, NotFound<AdminApiErrorResponse>>> ResetAppSecretAsync(
        string appId,
        IAppRegistrationRepository appRegistrationRepository,
        IUnitOfWork unitOfWork)
    {
        var app = await appRegistrationRepository.GetByAppIdAsync(appId);
        if (app == null)
        {
            return TypedResults.NotFound(new AdminApiErrorResponse("应用不存在。"));
        }

        var newAppSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        app.AppSecretHash = BCrypt.Net.BCrypt.HashPassword(newAppSecret);
        await unitOfWork.SaveChangesAsync();

        return TypedResults.Ok(new AdminCreateAppResponse(
            app.AppId,
            newAppSecret,
            app.AppName,
            app.CallbackUrl ?? string.Empty,
            app.CallbackExpiresAt.HasValue ? new DateTimeOffset(app.CallbackExpiresAt.Value).ToUnixTimeSeconds() : null));
    }

    private static async Task<Results<Ok<AdminOperationResponse>, BadRequest<AdminApiErrorResponse>>> RevokeRefreshTokenAsync(
        AdminRevokeRefreshTokenRequest request,
        IRefreshTokenRepository refreshTokenRepository,
        IUnitOfWork unitOfWork)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse("刷新令牌不能为空。"));
        }

        var refreshToken = await refreshTokenRepository.GetByTokenValueAsync(request.RefreshToken.Trim());
        if (refreshToken == null)
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse("刷新令牌不存在。"));
        }

        refreshToken.IsRevoked = true;
        await unitOfWork.SaveChangesAsync();

        return TypedResults.Ok(new AdminOperationResponse(true, "刷新令牌已吊销。"));
    }
}

internal sealed record AdminApiErrorResponse(string Message);

internal sealed record AdminLoginRequest(string Username, string Password, bool RememberMe);

internal sealed record AdminSessionResponse(
    string AccountId,
    string Username,
    bool IsAuthenticated,
    bool AdminUsernamesConfigured);

internal sealed record AdminPagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

internal sealed record AdminUserListItemResponse(
    string UserId,
    string Username,
    string Phone,
    bool IsActive,
    string Remark,
    long CreatedAt,
    string DisplayName);

internal sealed record AdminCreateUserRequest(string Username, string Password, string? DisplayName, string? Remark);

internal sealed record AdminCreatePhoneUserRequest(string Phone, string? DisplayName, string? Remark);

internal sealed record AdminCreateUserResponse(
    string UserId,
    string Username,
    string DisplayName,
    bool IsActive,
    string Remark,
    long CreatedAt);

internal sealed record AdminUpdateRemarkRequest(string? Remark);

internal sealed record AdminUpdateStatusRequest(bool IsActive);

internal sealed record AdminAppListItemResponse(
    string AppId,
    string AppName,
    string CallbackUrl,
    long? CallbackExpiresAt,
    bool IsActive,
    long CreatedAt);

internal sealed record AdminCreateAppRequest(string AppName, string? CallbackUrl, int TtlSeconds);

internal sealed record AdminCreateAppResponse(
    string AppId,
    string AppSecret,
    string AppName,
    string CallbackUrl,
    long? CallbackExpiresAt);

internal sealed record AdminUpdateCallbackRequest(string? CallbackUrl, int TtlSeconds, bool IsActive);

internal sealed record AdminRevokeRefreshTokenRequest(string RefreshToken);

internal sealed record AdminOperationResponse(bool Success, string Message);
