using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public interface IIdentityPasswordChangeClient
{
    Task<IdentityPasswordChangeResult> ChangeAsync(
        PasswordChangeRequest request, string bearerToken, CancellationToken cancellationToken = default);
}
