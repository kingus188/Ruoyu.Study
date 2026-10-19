using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public interface IIdentityLoginOptionsClient
{
    Task<IdentityLoginOptions?> GetAsync(CancellationToken cancellationToken = default);
}
