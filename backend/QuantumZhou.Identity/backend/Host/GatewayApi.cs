using Microsoft.EntityFrameworkCore;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Domain;
using QuantumZhou.Identity.Domain.Services;

namespace QuantumZhou.Identity.Host;

internal static class GatewayApi
{
    private const string GatewayGroupPath = "/api/gateway";
    private const string AppIdHeader = "X-Admin-AppId";
    private const string AppSecretHeader = "X-Admin-AppSecret";

    public static void MapGatewayApi(this WebApplication app)
    {
        var group = app.MapGroup(GatewayGroupPath);
        group.MapGet("/users/search", SearchUsersAsync);
        group.MapPost("/users/batch", GetUsersByIdsAsync);
    }

    private static async Task<IResult> SearchUsersAsync(
        HttpContext httpContext,
        string? username,
        string? phone,
        int? page,
        int? pageSize,
        IdentityDbContext dbContext,
        GatewayValidationService gatewayValidationService)
    {
        var authError = await ValidateGatewayRequestAsync(httpContext, gatewayValidationService);
        if (authError != null)
        {
            return authError;
        }

        var normalizedPage = page.GetValueOrDefault(1) < 1 ? 1 : page.GetValueOrDefault(1);
        var normalizedPageSize = pageSize.GetValueOrDefault(20);
        if (normalizedPageSize < 1)
        {
            normalizedPageSize = 20;
        }

        normalizedPageSize = Math.Min(normalizedPageSize, 100);

        var searchTerm = username?.Trim();
        var phoneTerm = phone?.Trim();

        var query = dbContext.Accounts
            .AsNoTracking()
            .Where(account =>
                (string.IsNullOrWhiteSpace(searchTerm) ||
                 dbContext.PasswordCredentials.Any(credential =>
                     credential.AccountId == account.Id &&
                     EF.Functions.Like(credential.Username, $"%{searchTerm}%")) ||
                 EF.Functions.Like(account.Remark ?? string.Empty, $"%{searchTerm}%")) &&
                (string.IsNullOrWhiteSpace(phoneTerm) ||
                 dbContext.UserLogins.Any(login =>
                     login.AccountId == account.Id &&
                     login.ProviderName == IdentityConstants.AuthMethodSms &&
                     EF.Functions.Like(login.ProviderUserId, $"%{phoneTerm}%"))));

        var total = await query.CountAsync();
        var users = await ProjectUsersAsync(query, dbContext, normalizedPage, normalizedPageSize);

        return TypedResults.Ok(new AdminPagedResponse<AdminUserListItemResponse>(
            users,
            total,
            normalizedPage,
            normalizedPageSize));
    }

    private static async Task<IResult> GetUsersByIdsAsync(
        HttpContext httpContext,
        IdentityDbContext dbContext,
        GatewayValidationService gatewayValidationService,
        List<string>? userIds)
    {
        var authError = await ValidateGatewayRequestAsync(httpContext, gatewayValidationService);
        if (authError != null)
        {
            return authError;
        }

        if (userIds == null || userIds.Count == 0)
        {
            return TypedResults.Ok(new List<AdminUserListItemResponse>());
        }

        var orderedUserIds = userIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var parsedUserIds = orderedUserIds
            .Select(id => Guid.TryParse(id, out var parsedId) ? parsedId : (Guid?)null)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .ToList();

        if (parsedUserIds.Count == 0)
        {
            return TypedResults.Ok(new List<AdminUserListItemResponse>());
        }

        var query = dbContext.Accounts
            .AsNoTracking()
            .Where(account => parsedUserIds.Contains(account.Id));

        var users = await ProjectUsersAsync(query, dbContext, page: 1, pageSize: parsedUserIds.Count);
        var userMap = users.ToDictionary(item => item.UserId, StringComparer.OrdinalIgnoreCase);

        var orderedUsers = orderedUserIds
            .Where(userMap.ContainsKey)
            .Select(id => userMap[id])
            .ToList();

        return TypedResults.Ok(orderedUsers);
    }

    private static async Task<List<AdminUserListItemResponse>> ProjectUsersAsync(
        IQueryable<AccountEntity> query,
        IdentityDbContext dbContext,
        int page,
        int pageSize)
    {
        var users = await query
            .OrderByDescending(account => account.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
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

        return users
            .Select(user =>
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
    }

    private static async Task<IResult?> ValidateGatewayRequestAsync(
        HttpContext httpContext,
        GatewayValidationService gatewayValidationService)
    {
        var appId = httpContext.Request.Headers[AppIdHeader].FirstOrDefault();
        var appSecret = httpContext.Request.Headers[AppSecretHeader].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSecret))
        {
            return Results.Json(
                new AdminApiErrorResponse("Missing gateway credentials."),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var validation = await gatewayValidationService.ValidateAsync(appId, appSecret);
        if (!validation.IsSuccess)
        {
            return Results.Json(
                new AdminApiErrorResponse(validation.ErrorMessage ?? "Gateway authentication failed."),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        return null;
    }
}
