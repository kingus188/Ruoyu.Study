using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Fetches the student list for a given identity account id.
/// Replaces the duplicated gRPC + mapping + RpcException-fallback block that existed in
/// each portal's <c>AuthController.SmsLogin</c> and <c>AuthController.Me</c> methods.
/// </summary>
public interface IStudentInfoFetcher
{
    /// <summary>
    /// Returns the students bound to <paramref name="userId"/>. On gRPC failure the method
    /// logs a warning and returns an empty list (matching the original per-portal behavior).
    /// </summary>
    Task<List<StudentInfo>> FetchAsync(string userId, CancellationToken cancellationToken = default);
}
