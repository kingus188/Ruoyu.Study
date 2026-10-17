using System.Reflection;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace Ruoyu.Study.PortalAuthBff.Shared.Authorization;

/// <summary>
/// Creates a <see cref="StaffPortalAuthorizationFilter"/> per request from the request services,
/// so the portal's registered <see cref="IRoleStore"/> is resolved in the request scope.
/// </summary>
public sealed class StaffPortalAuthorizationFilterFactory : IFilterFactory
{
    private readonly IReadOnlySet<Assembly> _guardedAssemblies;

    public StaffPortalAuthorizationFilterFactory(IEnumerable<Assembly> guardedAssemblies)
    {
        ArgumentNullException.ThrowIfNull(guardedAssemblies);
        _guardedAssemblies = guardedAssemblies.ToHashSet();
        if (_guardedAssemblies.Count == 0)
        {
            throw new ArgumentException("At least one guarded assembly is required.", nameof(guardedAssemblies));
        }
    }

    public bool IsReusable => false;

    public IFilterMetadata CreateInstance(IServiceProvider serviceProvider)
        => new StaffPortalAuthorizationFilter(
            _guardedAssemblies,
            serviceProvider.GetRequiredService<IRoleStore>(),
            serviceProvider.GetRequiredService<ILogger<StaffPortalAuthorizationFilter>>());
}
