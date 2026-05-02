using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Repositories;

namespace QuantumZhou.Identity.Host;

internal static class ProfileApi
{
    private const string ProfileGroupPath = "/api/profile";

    public static void MapProfileApi(this WebApplication app)
    {
        var group = app.MapGroup(ProfileGroupPath)
            .RequireAuthorization("UserProfile");

        group.MapGet("/me", GetProfileAsync);
        group.MapPatch("/nickname", UpdateNicknameAsync);
    }

    private static async Task<Results<Ok<ProfileResponse>, UnauthorizedHttpResult>> GetProfileAsync(
        ClaimsPrincipal user,
        IAccountRepository accountRepository)
    {
        var accountId = GetAccountId(user);
        if (accountId == null)
        {
            return TypedResults.Unauthorized();
        }

        var account = await accountRepository.GetByIdAsync(accountId.Value);
        if (account == null)
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(new ProfileResponse(
            account.Id.ToString(),
            account.Nickname,
            account.IsActive,
            new DateTimeOffset(account.CreatedAt).ToUnixTimeSeconds()));
    }

    private static async Task<Results<Ok<AdminOperationResponse>, UnauthorizedHttpResult, BadRequest<AdminApiErrorResponse>>> UpdateNicknameAsync(
        UpdateProfileNicknameRequest request,
        ClaimsPrincipal user,
        IAccountRepository accountRepository,
        IUnitOfWork unitOfWork)
    {
        var accountId = GetAccountId(user);
        if (accountId == null)
        {
            return TypedResults.Unauthorized();
        }

        var account = await accountRepository.GetByIdAsync(accountId.Value);
        if (account == null)
        {
            return TypedResults.Unauthorized();
        }

        if (request.Nickname is not null && request.Nickname.Trim().Length > IdentityConstants.MaxNicknameLength)
        {
            return TypedResults.BadRequest(new AdminApiErrorResponse($"Nickname cannot exceed {IdentityConstants.MaxNicknameLength} characters."));
        }

        account.Nickname = string.IsNullOrWhiteSpace(request.Nickname) ? null : request.Nickname.Trim();
        await accountRepository.UpdateAsync(account);
        await unitOfWork.SaveChangesAsync();

        return TypedResults.Ok(new AdminOperationResponse(true, "Nickname updated."));
    }

    private static Guid? GetAccountId(ClaimsPrincipal user)
    {
        var idClaim = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(idClaim, out var id) ? id : null;
    }
}

internal sealed record ProfileResponse(
    string UserId,
    string? Nickname,
    bool IsActive,
    long CreatedAt);

internal sealed record UpdateProfileNicknameRequest(string? Nickname);
