using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace Ruoyu.Study.PortalAuthBff.Shared.Authorization;

/// <summary>
/// Registration helper for <see cref="StaffPortalAuthorizationFilter"/>.
/// Staff portals call it from <c>AddControllers</c> with the shared controller assemblies they host.
/// User Portal must not register it.
/// </summary>
public static class StaffPortalAuthorizationMvcOptionsExtensions
{
    /// <summary>
    /// Requires a verified staff member of this portal (via the registered <c>IRoleStore</c>)
    /// for every non-anonymous action whose controller is defined in <paramref name="guardedAssemblies"/>.
    /// </summary>
    public static MvcOptions AddStaffPortalAuthorization(this MvcOptions options, params Assembly[] guardedAssemblies)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Filters.Add(new StaffPortalAuthorizationFilterFactory(guardedAssemblies));
        return options;
    }
}
