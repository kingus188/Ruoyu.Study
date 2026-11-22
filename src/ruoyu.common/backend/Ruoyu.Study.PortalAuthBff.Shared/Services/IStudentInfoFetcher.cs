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
    /// Returns the students bound to <paramref name="userId"/>.
    /// A cancellation requested through <paramref name="cancellationToken"/> is propagated.
    /// Other downstream failures, including downstream timeouts when the request token was
    /// not canceled, are logged and converted to an empty list.
    /// </summary>
    Task<List<StudentInfo>> FetchAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Reads current mappings and propagates unavailable or malformed responses.</summary>
    Task<List<StudentInfo>> FetchStrictAsync(string userId, CancellationToken cancellationToken = default);
}
