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
        protectedGroup.MapPatch("/users/{userId:guid}/nickname", UpdateUserNicknameAsync);
        protectedGroup.MapPatch("/users/{userId:guid}/status", UpdateUserStatusAsync);

        protectedGroup.MapGet("/apps", GetAppsAsync);
        protectedGroup.MapPost("/apps", CreateAppAsync);
        protectedGroup.MapPut("/apps/{appId}/callback", UpdateCallbackAsync);
        protectedGroup.MapDelete("/apps/{appId}", DeleteAppAsync);
        protectedGroup.MapPost("/apps/{appId}/reset-secret", ResetAppSecretAsync);

        protectedGroup.MapPost("/tokens/revoke", RevokeRefreshTokenAsync);

        protectedGroup.MapGet("/users/{userId:guid}/login-history", GetUserLoginHistoryAsync);
        protectedGroup.MapGet("/audit-logs", GetAuditLogsAsync);
    }

    private static (Guid? ActorId, string? ActorName) GetAdminIdentity(ClaimsPrincipal user)
    {
        var idClaim = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var nameClaim = user.Identity?.Name;
        var actorId = Guid.TryParse(idClaim, out var id) ? id : (Guid?)null;
        return (actorId, nameClaim);
    }

    private static string? GetClientIp(HttpContext httpContext)
    {
        var forwarded = httpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrEmpty(forwarded))
            return forwarded.Split(',')[0].Trim();
        return httpContext.Connection.RemoteIpAddress?.ToString();
    }

    private static async Task<IResult> LoginAsync(
        AdminLoginRequest request,
        HttpContext httpContext,
        ValidatorFactory validatorFactory,
        IOptions<AdminWebOptions> adminWebOptions,
        IAuditService auditService)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.BadRequest(new AdminApiErrorResponse("Username and password cannot be empty."));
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
            await auditService.RecordLoginAsync(null, request.Username.Trim(), "admin_login", "login_failure",
                GetClientIp(httpContext), httpContext.Request.Headers.UserAgent, result.ErrorMessage);
            return Results.Json(new { message = result.ErrorMessage ?? "Login failed." }, statusCode: StatusCodes.Status401Unauthorized);
        }

        var username = result.DisplayName ?? request.Username.Trim();
        if (!IsAdminUsernameAllowed(username, adminWebOptions.Value))
        {
            await auditService.RecordLoginAsync(result.Account.Id, username, "admin_login", "login_failure",
                GetClientIp(httpContext), httpContext.Request.Headers.UserAgent, "admin_access_denied");
            return Results.Json(new { message = "This account is not authorized for admin access." }, statusCode: StatusCodes.Status403Forbidden);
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

        await auditService.RecordLoginAsync(result.Account.Id, username, "admin_login", "login_success",
            GetClientIp(httpContext), httpContext.Request.Headers.UserAgent);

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

    private static async Task<IResult> LogoutAsync(HttpContext httpContext, ClaimsPrincipal user, IAuditService auditService)
    {
        var (actorId, actorName) = GetAdminIdentity(user);
        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await auditService.RecordActionAsync("admin_logout", "Session", actorId?.ToString() ?? "unknown",
            actorId, actorName, "Admin logged out", GetClientIp(httpContext));
        return TypedResults.Ok(new AdminOperationResponse(true, "Logged out successfully."));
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
                account.Nickname,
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
            var displayName = !string.IsNullOrWhiteSpace(user.Nickname)
                ? user.Nickname
                : (!string.IsNullOrWhiteSpace(user.Username)
                    ? user.Username
                    : (!string.IsNullOrWhiteSpace(user.Phone) ? user.Phone : user.Id.ToString()[..8]));
            return new AdminUserListItemResponse(
                user.Id.ToString(),
                name,
                user.Phone ?? string.Empty,
                user.IsActive,
                user.Remark ?? string.Empty,
                user.Nickname,
                new DateTimeOffset(user.CreatedAt).ToUnixTimeSeconds(),
                displayName);
        })
            .ToList();

        return TypedResults.Ok(new AdminPagedResponse<AdminUserListItemResponse>(items, total, normalizedPage, normalizedPageSize));
    }

    private static async Task<Results<Ok<AdminCreateUserResponse>, BadRequest<AdminApiErrorResponse>>> CreateUserAsync(
        AdminCreateUserRequest request,
        ClaimsPrincipal user,
        HttpContext httpContext,
        IPasswordPolicy passwordPolicy,
        IPasswordHasher passwordHasher,
        IAccountRepository accountRepository,
        IPasswordCredentialRepository passwordCredentialRepository,
        IUnitOfWork unitOfWork,
        IAuditService auditService,
        ILoggerFactory loggerFactory)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse("Username and password cannot be empty."));
        }

        if (!passwordPolicy.Validate(request.Password, out var policyError))
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse(policyError));
        }

        if (await passwordCredentialRepository.ExistsByUsernameAsync(request.Username))
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse("Username already exists."));
        }

        var account = new AccountEntity
        {
            Id = Guid.NewGuid(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            Remark = request.Remark?.Trim(),
            Nickname = request.Nickname?.Trim()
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

        var (actorId, actorName) = GetAdminIdentity(user);
        await auditService.RecordActionAsync("account_created", "Account", account.Id.ToString(),
            actorId, actorName, $"Admin created user: {credential.Username}", GetClientIp(httpContext),
            after: new { account.Id, account.IsActive, account.Remark, Username = credential.Username });

        return TypedResults.Ok(new AdminCreateUserResponse(
            account.Id.ToString(),
            credential.Username,
            request.DisplayName?.Trim() ?? credential.Username,
            account.IsActive,
            account.Remark ?? string.Empty,
            account.Nickname,
            new DateTimeOffset(account.CreatedAt).ToUnixTimeSeconds()));
    }

    private static async Task<Results<Ok<AdminCreateUserResponse>, BadRequest<AdminApiErrorResponse>>> CreatePhoneUserAsync(
        AdminCreatePhoneUserRequest request,
        ClaimsPrincipal user,
        HttpContext httpContext,
        IAccountRepository accountRepository,
        IUserLoginRepository userLoginRepository,
        IUnitOfWork unitOfWork,
        IAuditService auditService,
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
            Remark = request.Remark?.Trim(),
            Nickname = request.Nickname?.Trim()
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

        var (actorId, actorName) = GetAdminIdentity(user);
        await auditService.RecordActionAsync("account_created", "Account", account.Id.ToString(),
            actorId, actorName, $"Admin created phone user: {phone}", GetClientIp(httpContext),
            after: new { account.Id, account.IsActive, Phone = phone });

        return TypedResults.Ok(new AdminCreateUserResponse(
            account.Id.ToString(),
            phone,
            request.DisplayName?.Trim() ?? phone,
            account.IsActive,
            account.Remark ?? string.Empty,
            account.Nickname,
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
            return TypedResults.NotFound(new AdminApiErrorResponse("User not found."));
        }

        account.Remark = request.Remark?.Trim();
        await accountRepository.UpdateAsync(account);
        await unitOfWork.SaveChangesAsync();

        return TypedResults.Ok(new AdminOperationResponse(true, "Remark updated."));
    }

    private static async Task<Results<Ok<AdminOperationResponse>, NotFound<AdminApiErrorResponse>>> UpdateUserNicknameAsync(
        Guid userId,
        AdminUpdateNicknameRequest request,
        IAccountRepository accountRepository,
        IUnitOfWork unitOfWork)
    {
        var account = await accountRepository.GetByIdAsync(userId);
        if (account == null)
        {
            return TypedResults.NotFound(new AdminApiErrorResponse("User not found."));
        }

        account.Nickname = string.IsNullOrWhiteSpace(request.Nickname) ? null : request.Nickname.Trim();
        await accountRepository.UpdateAsync(account);
        await unitOfWork.SaveChangesAsync();

        return TypedResults.Ok(new AdminOperationResponse(true, "Nickname updated."));
    }

    private static async Task<Results<Ok<AdminOperationResponse>, NotFound<AdminApiErrorResponse>>> UpdateUserStatusAsync(
        Guid userId,
        AdminUpdateStatusRequest request,
        ClaimsPrincipal user,
        HttpContext httpContext,
        IAccountRepository accountRepository,
        IUnitOfWork unitOfWork,
        IAuditService auditService)
    {
        var account = await accountRepository.GetByIdAsync(userId);
        if (account == null)
        {
            return TypedResults.NotFound(new AdminApiErrorResponse("User not found."));
        }

        var beforeStatus = account.IsActive;
        account.IsActive = request.IsActive;
        await accountRepository.UpdateAsync(account);
        await unitOfWork.SaveChangesAsync();

        var (actorId, actorName) = GetAdminIdentity(user);
        await auditService.RecordActionAsync(
            request.IsActive ? "account_enabled" : "account_disabled",
            "Account", account.Id.ToString(),
            actorId, actorName,
            request.IsActive ? $"Admin enabled user: {userId}" : $"Admin disabled user: {userId}",
            GetClientIp(httpContext),
            before: new { IsActive = beforeStatus },
            after: new { IsActive = request.IsActive });

        return TypedResults.Ok(new AdminOperationResponse(true, request.IsActive ? "User enabled." : "User disabled."));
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
            return TypedResults.BadRequest(new AdminApiErrorResponse("App name cannot be empty."));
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
            return TypedResults.NotFound(new AdminApiErrorResponse("App not found."));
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

        return TypedResults.Ok(new AdminOperationResponse(true, "Callback configuration updated."));
    }

    private static async Task<Results<Ok<AdminOperationResponse>, NotFound<AdminApiErrorResponse>>> DeleteAppAsync(
        string appId,
        ClaimsPrincipal user,
        HttpContext httpContext,
        IAppRegistrationRepository appRegistrationRepository,
        IUnitOfWork unitOfWork,
        IAuditService auditService)
    {
        var app = await appRegistrationRepository.GetByAppIdAsync(appId);
        if (app == null)
        {
            return TypedResults.NotFound(new AdminApiErrorResponse("App not found."));
        }

        await appRegistrationRepository.DeleteAsync(app);
        await unitOfWork.SaveChangesAsync();

        var (actorId, actorName) = GetAdminIdentity(user);
        await auditService.RecordActionAsync("app_deleted", "AppRegistration", appId,
            actorId, actorName, $"Admin deleted app: {app.AppName}", GetClientIp(httpContext));

        return TypedResults.Ok(new AdminOperationResponse(true, "App deleted."));
    }

    private static async Task<Results<Ok<AdminCreateAppResponse>, NotFound<AdminApiErrorResponse>>> ResetAppSecretAsync(
        string appId,
        ClaimsPrincipal user,
        HttpContext httpContext,
        IAppRegistrationRepository appRegistrationRepository,
        IUnitOfWork unitOfWork,
        IAuditService auditService)
    {
        var app = await appRegistrationRepository.GetByAppIdAsync(appId);
        if (app == null)
        {
            return TypedResults.NotFound(new AdminApiErrorResponse("App not found."));
        }

        var newAppSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        app.AppSecretHash = BCrypt.Net.BCrypt.HashPassword(newAppSecret);
        await unitOfWork.SaveChangesAsync();

        var (actorId, actorName) = GetAdminIdentity(user);
        await auditService.RecordActionAsync("app_secret_reset", "AppRegistration", appId,
            actorId, actorName, $"Admin reset app secret: {app.AppName}", GetClientIp(httpContext));

        return TypedResults.Ok(new AdminCreateAppResponse(
            app.AppId,
            newAppSecret,
            app.AppName,
            app.CallbackUrl ?? string.Empty,
            app.CallbackExpiresAt.HasValue ? new DateTimeOffset(app.CallbackExpiresAt.Value).ToUnixTimeSeconds() : null));
    }

    private static async Task<Results<Ok<AdminOperationResponse>, BadRequest<AdminApiErrorResponse>>> RevokeRefreshTokenAsync(
        AdminRevokeRefreshTokenRequest request,
        ClaimsPrincipal user,
        HttpContext httpContext,
        IRefreshTokenRepository refreshTokenRepository,
        IUnitOfWork unitOfWork,
        IAuditService auditService)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse("Refresh token cannot be empty."));
        }

        var refreshToken = await refreshTokenRepository.GetByTokenValueAsync(request.RefreshToken.Trim());
        if (refreshToken == null)
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse("Refresh token not found."));
        }

        refreshToken.IsRevoked = true;
        await unitOfWork.SaveChangesAsync();

        var (actorId, actorName) = GetAdminIdentity(user);
        await auditService.RecordActionAsync("refresh_token_revoked", "RefreshToken", refreshToken.AccountId.ToString(),
            actorId, actorName, "Admin revoked refresh token", GetClientIp(httpContext));

        return TypedResults.Ok(new AdminOperationResponse(true, "Refresh token revoked."));
    }

    private static async Task<Ok<AdminPagedResponse<AdminLoginHistoryItemResponse>>> GetUserLoginHistoryAsync(
        Guid userId,
        int? page,
        int? pageSize,
        ILoginHistoryRepository loginHistoryRepository)
    {
        var normalizedPage = page.GetValueOrDefault(1) < 1 ? 1 : page.GetValueOrDefault(1);
        var normalizedPageSize = Math.Min(Math.Max(pageSize.GetValueOrDefault(20), 1), 100);
        var skip = (normalizedPage - 1) * normalizedPageSize;

        var histories = await loginHistoryRepository.GetByAccountIdAsync(userId, normalizedPageSize, skip);

        var items = histories.Select(h => new AdminLoginHistoryItemResponse(
            h.AuthMethod,
            h.EventType,
            h.ClientIp ?? string.Empty,
            h.UserAgent ?? string.Empty,
            h.FailureReason,
            h.AppId,
            h.CreatedAt.ToUnixTimeSeconds())).ToList();

        return TypedResults.Ok(new AdminPagedResponse<AdminLoginHistoryItemResponse>(items, items.Count, normalizedPage, normalizedPageSize));
    }

    private static async Task<Ok<AdminPagedResponse<AdminAuditLogItemResponse>>> GetAuditLogsAsync(
        string? action,
        string? targetType,
        string? targetId,
        Guid? actorId,
        int? page,
        int? pageSize,
        IAuditLogRepository auditLogRepository)
    {
        var normalizedPage = page.GetValueOrDefault(1) < 1 ? 1 : page.GetValueOrDefault(1);
        var normalizedPageSize = Math.Min(Math.Max(pageSize.GetValueOrDefault(20), 1), 100);
        var skip = (normalizedPage - 1) * normalizedPageSize;

        var logs = await auditLogRepository.QueryAsync(action, targetType, targetId, actorId, normalizedPageSize, skip);

        var items = logs.Select(l => new AdminAuditLogItemResponse(
            l.Action,
            l.TargetType,
            l.TargetId,
            l.ActorId?.ToString(),
            l.ActorName,
            l.Description,
            l.ClientIp,
            l.CorrelationId,
            l.CreatedAt.ToUnixTimeSeconds())).ToList();

        return TypedResults.Ok(new AdminPagedResponse<AdminAuditLogItemResponse>(items, items.Count, normalizedPage, normalizedPageSize));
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
    string? Nickname,
    long CreatedAt,
    string DisplayName);

internal sealed record AdminCreateUserRequest(string Username, string Password, string? DisplayName, string? Remark, string? Nickname);

internal sealed record AdminCreatePhoneUserRequest(string Phone, string? DisplayName, string? Remark, string? Nickname);

internal sealed record AdminCreateUserResponse(
    string UserId,
    string Username,
    string DisplayName,
    bool IsActive,
    string Remark,
    string? Nickname,
    long CreatedAt);

internal sealed record AdminUpdateRemarkRequest(string? Remark);

internal sealed record AdminUpdateNicknameRequest(string? Nickname);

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

internal sealed record AdminLoginHistoryItemResponse(
    string AuthMethod,
    string EventType,
    string ClientIp,
    string UserAgent,
    string? FailureReason,
    string? AppId,
    long CreatedAt);

internal sealed record AdminAuditLogItemResponse(
    string Action,
    string TargetType,
    string TargetId,
    string? ActorId,
    string? ActorName,
    string? Description,
    string? ClientIp,
    string? CorrelationId,
    long CreatedAt);
