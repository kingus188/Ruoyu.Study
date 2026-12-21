using Ruoyu.Study.PortalAuthBff.Shared.Sessions;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace Ruoyu.Study.PortalAuthBff.Shared.Controllers;

/// <summary>
/// Abstract base for portal controllers that expose the SSO/Callback/CheckRole auth
/// endpoints (teacher_portal). Subclasses provide four abstract
/// properties (<see cref="Role"/>/<see cref="LocalStoragePrefix"/>/<see cref="DefaultOrigin"/>/
/// <see cref="RoleFieldName"/>) and a thin <c>[HttpGet]</c>-attributed wrapper that
/// delegates to <see cref="CheckRoleCore"/> for the check endpoint.
/// </summary>
/// <remarks>
/// Routing note: the <c>[HttpPost]</c> attributes on <see cref="Sso"/> and
/// <see cref="Callback"/> use RELATIVE templates ("sso"/"callback"); the subclass's
/// class-level <c>[Route("api/auth")]</c> supplies the "api/auth" prefix, mirroring
/// the pre-extraction layout. <see cref="CheckRoleCore"/> is <c>protected</c> and has
/// no route attribute — each subclass declares its own <c>[HttpGet("check-xxx")]</c>
/// method that calls it.
/// </remarks>
public abstract class PortalSsoControllerBase : ControllerBase
{
    protected abstract string Role { get; }              // "teacher"
    protected abstract string RoleFieldName { get; }       // "isTeacher"

    protected IIdentityTokenExchange TokenExchange { get; }
    protected IRoleStore RoleStore { get; }
    protected ILogger Logger { get; }

    protected PortalSsoControllerBase(
        IIdentityTokenExchange tokenExchange,
        IRoleStore roleStore,
        ILogger logger)
    {
        TokenExchange = tokenExchange;
        RoleStore = roleStore;
        Logger = logger;
    }

    /// <summary>Authenticated JSON exchange; permissions are checked before any credentials return.</summary>
    [HttpPost("sso")]
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Sso([FromBody] SsoRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken) && !Request.Headers.ContainsKey("X-Portal-Session"))
            return BadRequest(new { success = false, message = "Missing refresh token" });
        if (Request.Headers["Sec-Fetch-Site"] == "cross-site")
            return Forbid();
        try
        {
            var response = await PortalSessions.SwitchAsync(HttpContext,
                TokenExchange, request.RefreshToken, Role, cancellationToken);
            if (response == null) return Unauthorized();
            if (response.UserInfo!.Roles?.Contains(Role, StringComparer.OrdinalIgnoreCase) != true
                || !await RoleStore.IsRoleByUserIdAsync(response.UserInfo.UserId, cancellationToken))
                return Forbid();
            return await CompleteSsoAsync(response, cancellationToken);
        }
        catch (HttpRequestException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Logger.LogError("Identity Portal switch request failed.");
            return StatusCode(502);
        }
    }

    protected virtual Task<IActionResult> CompleteSsoAsync(
        IdentityTokenResponse response, CancellationToken cancellationToken) =>
        Task.FromResult<IActionResult>(Ok(new { success = true, response.AccessToken, response.RefreshToken, response.UserInfo }));

    /// <summary>
    /// Identity callback: returns the portal role list for a known user_id so Identity
    /// can embed it in subsequent JWTs.
    /// </summary>
    [HttpPost("callback")]
    [AllowAnonymous]
    public async Task<IActionResult> Callback([FromBody] CallbackRequest request)
    {
        Logger.LogInformation("Identity callback received for user_id: {UserId}", request.UserId);

        if (string.IsNullOrWhiteSpace(request.UserId))
        {
            return Ok(new CallbackResponse());
        }

        var isRole = await RoleStore.IsRoleByUserIdAsync(request.UserId);
        if (!isRole)
        {
            return Ok(new CallbackResponse());
        }

        return Ok(new CallbackResponse { Roles = [Role] });
    }

    /// <summary>
    /// Shared logic for <c>GET api/auth/check-{role}</c>. Checks the role store by
    /// <c>userId</c> first, falling back to <c>phone</c>. Requires a valid JWT
    /// (enforced by <c>[Authorize]</c> on the caller / portal FallbackPolicy).
    /// Returns a 200 with a JSON object whose single property is <see cref="RoleFieldName"/>
    /// (built via <see cref="Dictionary{TKey, TValue}"/> so the key can vary per portal).
    /// </summary>
    protected async Task<IActionResult> CheckRoleCore() =>
        Ok(new Dictionary<string, object> { [RoleFieldName] = await CheckRequestedRoleAsync() });

    protected async Task<bool> CheckRequestedRoleAsync()
    {
        var userId = HttpContext.Request.Query["userId"].ToString();
        var phone = HttpContext.Request.Query["phone"].ToString();

        // Password sign-in can provide a bearer identity without a phone in the exchange response.
        var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(phone) && userId == callerId)
            phone = User.FindFirstValue("phone") ?? User.FindFirstValue("phone_number") ?? string.Empty;

        var isRole = false;
        if (!string.IsNullOrWhiteSpace(userId))
        {
            isRole = await RoleStore.IsRoleByUserIdAsync(userId);
        }
        if (!isRole && !string.IsNullOrWhiteSpace(phone))
        {
            isRole = await RoleStore.IsRoleByPhoneAsync(phone);
        }

        return isRole;
    }

}
