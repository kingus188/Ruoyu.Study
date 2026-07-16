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
/// endpoints (teacher_portal and assistant_portal). Subclasses provide four abstract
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
/// method that calls it (the teacher/assistant check routes differ).
/// </remarks>
public abstract class PortalSsoControllerBase : PortalAdminAuthControllerBase
{
    protected abstract string Role { get; }              // "teacher" / "assistant"
    protected abstract string LocalStoragePrefix { get; } // "teacher" / "assistant"
    protected abstract string DefaultOrigin { get; }      // "http://localhost:5173" / "http://localhost:5176"
    protected abstract string RoleFieldName { get; }       // "isTeacher" / "isAssistant"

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

    /// <summary>
    /// SSO entry point. Reads <c>refreshToken</c> from form data (the Identity-redirect
    /// contract), exchanges it for an access token, verifies the JWT carries <see cref="Role"/>,
    /// and returns an HTML page that populates the portal's localStorage and redirects.
    /// </summary>
    [HttpPost("sso")]
    [AllowAnonymous]
    public async Task<IActionResult> Sso(CancellationToken cancellationToken)
    {
        var configuration = HttpContext.RequestServices.GetRequiredService<IConfiguration>();

        var allowedOrigins = configuration.GetSection("Sso:AllowedOrigins").Get<string[]>()
            ?? new[] { DefaultOrigin };
        var origin = HttpContext.Request.Headers.Origin.ToString();
        if (!string.IsNullOrWhiteSpace(origin) && !allowedOrigins.Contains(origin))
        {
            Logger.LogWarning("SSO request rejected from disallowed origin: {Origin}", origin);
            return Forbid();
        }

        var frontendBasePath = ResolveFrontendBasePath(configuration);

        var refreshToken = HttpContext.Request.Form["refreshToken"].ToString();
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return BadRequest("Missing refresh token");
        }

        try
        {
            var response = await TokenExchange.ExchangeAsync(
                new IdentityTokenRequest(string.Empty, SmsCode: null, refreshToken, ClientType: Role),
                cancellationToken);

            if (!response.Success)
            {
                Logger.LogWarning("SSO token exchange failed: {Message}", response.Message);
                return SsoFailureHtml(frontendBasePath, "sso=failed");
            }

            var isRole = response.UserInfo?.Roles.Any(r =>
                string.Equals(r, Role, StringComparison.OrdinalIgnoreCase)) ?? false;

            if (!isRole)
            {
                Logger.LogWarning("SSO user {UserId} does not have {Role} role", response.UserInfo?.UserId, Role);
                return SsoFailureHtml(frontendBasePath, "sso=no_permission");
            }

            var accessToken = response.AccessToken ?? string.Empty;
            var newRefreshToken = response.RefreshToken ?? string.Empty;

            var innerUserInfo = new
            {
                userId = response.UserInfo?.UserId ?? string.Empty,
                username = response.UserInfo?.Username ?? string.Empty,
                phone = string.Empty,
                authMethod = response.UserInfo?.AuthMethod ?? string.Empty,
                roles = response.UserInfo?.Roles.ToList() ?? new List<string>()
            };

            // Build the payload with a dynamic role-field key (isTeacher/isAssistant).
            var userInfoWrapper = new Dictionary<string, object?>
            {
                ["userInfo"] = innerUserInfo,
                [RoleFieldName] = isRole
            };
            var ssoPayload = new Dictionary<string, object?>
            {
                ["accessToken"] = accessToken,
                ["refreshToken"] = newRefreshToken,
                ["userInfo"] = userInfoWrapper,
                ["redirectUrl"] = frontendBasePath
            };
            var payloadJson = System.Text.Json.JsonSerializer.Serialize(ssoPayload);

            Logger.LogInformation("SSO login success for user {UserId}", response.UserInfo?.UserId);

            return Content(
                "<html><body><script>" +
                "(function(){" +
                "var d=JSON.parse('" + payloadJson + "');" +
                $"localStorage.setItem('{LocalStoragePrefix}AuthToken',d.accessToken);" +
                $"localStorage.setItem('{LocalStoragePrefix}RefreshToken',d.refreshToken);" +
                $"localStorage.setItem('{LocalStoragePrefix}Data',JSON.stringify(d.userInfo));" +
                "localStorage.setItem('refreshToken',d.refreshToken);" +
                "window.location.href=d.redirectUrl;" +
                "})()" +
                "</script></body></html>",
                "text/html");
        }
        catch (HttpRequestException ex)
        {
            Logger.LogError(ex, "SSO token exchange HTTP error");
            return SsoFailureHtml(frontendBasePath, "sso=error");
        }
    }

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
    /// Shared logic for <c>GET api/auth/check-{role}</c>. Validates the admin key
    /// (inherited from <see cref="PortalAdminAuthControllerBase"/>), then checks the
    /// role store by <c>userId</c> first, falling back to <c>phone</c>.
    /// Returns a 200 with a JSON object whose single property is <see cref="RoleFieldName"/>
    /// (built via <see cref="Dictionary{TKey, TValue}"/> so the key can vary per portal).
    /// </summary>
    protected async Task<IActionResult> CheckRoleCore()
    {
        var authResult = ValidateAdminRequest();
        if (authResult != null)
        {
            return authResult;
        }

        var userId = HttpContext.Request.Query["userId"].ToString();
        var phone = HttpContext.Request.Query["phone"].ToString();

        var isRole = false;
        if (!string.IsNullOrWhiteSpace(userId))
        {
            isRole = await RoleStore.IsRoleByUserIdAsync(userId);
        }
        if (!isRole && !string.IsNullOrWhiteSpace(phone))
        {
            isRole = await RoleStore.IsRoleByPhoneAsync(phone);
        }

        var payload = new Dictionary<string, object> { [RoleFieldName] = isRole };
        return Ok(payload);
    }

    /// <summary>
    /// Clears the portal's localStorage entries and redirects to the frontend with a
    /// status flag. Used by SSO failure paths (failed/no_permission/error).
    /// </summary>
    private ContentResult SsoFailureHtml(string frontendBasePath, string status)
    {
        return Content(
            "<html><body><script>" +
            $"localStorage.removeItem('{LocalStoragePrefix}AuthToken');" +
            $"localStorage.removeItem('{LocalStoragePrefix}RefreshToken');" +
            $"localStorage.removeItem('{LocalStoragePrefix}Data');" +
            $"window.location.href='{frontendBasePath}?{status}';" +
            "</script></body></html>",
            "text/html");
    }

    /// <summary>
    /// Resolves the frontend base path for SSO redirects. Uses the Referer header's path
    /// (up to <c>/api/</c>) when available, falling back to <c>Deployment:BasePath</c>.
    /// </summary>
    private string ResolveFrontendBasePath(IConfiguration configuration)
    {
        var referer = HttpContext.Request.Headers.Referer.ToString();
        if (!string.IsNullOrWhiteSpace(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var refererUri))
        {
            var path = refererUri.AbsolutePath;
            var apiIndex = path.IndexOf("/api/", StringComparison.OrdinalIgnoreCase);
            if (apiIndex > 0)
            {
                return path[..apiIndex].TrimEnd('/') + "/";
            }
        }

        var configuredBase = configuration["Deployment:BasePath"] ?? "/";
        return configuredBase.TrimEnd('/') + "/";
    }
}
