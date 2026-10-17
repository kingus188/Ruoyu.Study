using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace Ruoyu.Study.PortalAuthBff.Shared.Authorization;

/// <summary>
/// Staff boundary for shared controllers hosted by a staff portal (Teacher Portal, Assistant Portal).
/// The shared fallback policy only requires an authenticated user, and all portals accept the same
/// JWT audience, so a token issued to a student would otherwise reach these controllers.
/// For every action whose controller lives in one of the guarded assemblies, the filter asks the
/// portal's own <see cref="IRoleStore"/> whether the account is staff of this portal at request time.
/// A JWT role claim alone is never trusted. Actions marked <see cref="IAllowAnonymous"/> are skipped.
/// The filter runs before model binding and keeps no shared mutable state.
/// </summary>
public sealed class StaffPortalAuthorizationFilter : IAsyncAuthorizationFilter
{
    internal const string ForbiddenErrorCode = "STAFF_FORBIDDEN";
    internal const string UnavailableErrorCode = "STAFF_CHECK_UNAVAILABLE";

    private readonly IReadOnlySet<Assembly> _guardedAssemblies;
    private readonly IRoleStore _roleStore;
    private readonly ILogger<StaffPortalAuthorizationFilter> _logger;

    public StaffPortalAuthorizationFilter(
        IReadOnlySet<Assembly> guardedAssemblies,
        IRoleStore roleStore,
        ILogger<StaffPortalAuthorizationFilter> logger)
    {
        _guardedAssemblies = guardedAssemblies;
        _roleStore = roleStore;
        _logger = logger;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor descriptor
            || !_guardedAssemblies.Contains(descriptor.ControllerTypeInfo.Assembly)
            || descriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
        {
            return;
        }

        var user = context.HttpContext.User;
        var accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(accountId))
        {
            context.Result = Forbidden();
            return;
        }

        var cancellationToken = context.HttpContext.RequestAborted;
        cancellationToken.ThrowIfCancellationRequested();

        bool isStaff;
        try
        {
            isStaff = await _roleStore.IsRoleByUserIdAsync(accountId, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Staff membership check failed with {ExceptionType}.", ex.GetType().Name);
            context.Result = Unavailable();
            return;
        }

        if (!isStaff)
        {
            context.Result = Forbidden();
        }
    }

    internal static IActionResult Forbidden()
        => new ObjectResult(new { success = false, errorCode = ForbiddenErrorCode, message = "当前账号不具备该门户的教职权限" })
        {
            StatusCode = StatusCodes.Status403Forbidden,
        };

    internal static IActionResult Unavailable()
        => new ObjectResult(new { success = false, errorCode = UnavailableErrorCode, message = "权限校验暂不可用，请稍后重试" })
        {
            StatusCode = StatusCodes.Status503ServiceUnavailable,
        };
}
