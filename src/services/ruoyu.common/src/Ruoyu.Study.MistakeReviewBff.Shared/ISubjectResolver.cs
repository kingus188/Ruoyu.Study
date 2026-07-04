using System.Security.Claims;

namespace Ruoyu.Study.MistakeReviewBff.Shared;

/// <summary>
/// Resolves the list of subject IDs the current user is allowed to review/view.
/// Implemented by each Portal (teacher_portal, assistant_portal) according to its own data model.
/// </summary>
public interface ISubjectResolver
{
    /// <summary>
    /// Returns the list of subject IDs the given user is authorized to access.
    /// An empty list means "no subjects" (the caller should return empty results).
    /// A list containing all subject IDs [1..9] means "no subject-level restriction".
    /// </summary>
    List<int> GetSubjectIds(ClaimsPrincipal user);
}
