using System.Security.Cryptography;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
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

        group.AddEndpointFilter(async (efiContext, next) =>
        {
            var httpContext = efiContext.HttpContext;
            var appId = httpContext.Request.Headers["X-Admin-AppId"].FirstOrDefault();
            var appSecret = httpContext.Request.Headers["X-Admin-AppSecret"].FirstOrDefault();

            if (string.IsNullOrEmpty(appId) || string.IsNullOrEmpty(appSecret))
            {
                return Results.Json(new { message = "X-Admin-AppId and X-Admin-AppSecret headers are required." }, statusCode: 401);
            }

            var validationService = httpContext.RequestServices.GetRequiredService<GatewayValidationService>();
            var result = await validationService.ValidateAsync(appId, appSecret);

            if (!result.IsSuccess)
            {
                return Results.Json(new { message = $"Admin authentication failed: {result.ErrorMessage}" }, statusCode: 401);
            }

            return await next(efiContext);
        });

        group.MapGet("/users", GetUsersAsync);
        group.MapPost("/users", CreateUserAsync);
        group.MapPost("/users/phone", CreatePhoneUserAsync);
        group.MapPatch("/users/{userId:guid}/remark", UpdateUserRemarkAsync);
        group.MapPatch("/users/{userId:guid}/status", UpdateUserStatusAsync);

        group.MapGet("/apps", GetAppsAsync);
        group.MapPost("/apps", CreateAppAsync);
        group.MapPut("/apps/{appId}/callback", UpdateCallbackAsync);
        group.MapDelete("/apps/{appId}", DeleteAppAsync);
        group.MapPost("/apps/{appId}/reset-secret", ResetAppSecretAsync);

        group.MapPost("/tokens/revoke", RevokeRefreshTokenAsync);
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

        var query = dbContext.Accounts
            .AsNoTracking()
            .Where(account =>
                (string.IsNullOrWhiteSpace(username) ||
                 dbContext.PasswordCredentials.Any(credential =>
                     credential.AccountId == account.Id &&
                     EF.Functions.Like(credential.Username, $"%{username}%"))) &&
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

        var items = users.Select(user => new AdminUserListItemResponse(
            user.Id.ToString(),
            user.Username ?? user.Phone ?? string.Empty,
            user.Phone ?? string.Empty,
            user.IsActive,
            user.Remark ?? string.Empty,
            new DateTimeOffset(user.CreatedAt).ToUnixTimeSeconds(),
            user.Username ?? user.Phone ?? string.Empty))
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
