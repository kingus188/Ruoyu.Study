using System.Security.Claims;
using Ruoyu.Study.MistakeReviewBff.Shared;

namespace Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure;

/// <summary>
/// Default ISubjectResolver test implementation returning math/chinese/english (1,2,3).
/// Used as the default setup for MockSubjectResolver; tests can override the mock
/// when they need to exercise "no subjects" or restricted subject scenarios.
/// </summary>
public class TestSubjectResolver : ISubjectResolver
{
    public static readonly List<int> DefaultSubjects = new() { 1, 2, 3 };

    public Task<List<int>> GetSubjectIdsAsync(ClaimsPrincipal user, CancellationToken ct) => Task.FromResult(DefaultSubjects);
}
