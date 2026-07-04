using System.Security.Claims;
using AssistantWebApi.Subjects;
using Xunit;

namespace AssistantWebApi.Tests;

public class AssistantSubjectResolverTests : DbTestBase
{
    private readonly AssistantSubjectResolver _resolver;

    public AssistantSubjectResolverTests()
    {
        _resolver = new AssistantSubjectResolver(DbService);
    }

    private static ClaimsPrincipal CreateUser(string? userId)
    {
        var claims = new List<Claim>();
        if (!string.IsNullOrWhiteSpace(userId))
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
            claims.Add(new Claim("sub", userId));
        }
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    [Fact]
    public void GetSubjectIds_UserIdEmpty_ReturnsEmptyList()
    {
        var user = CreateUser(null);
        var result = _resolver.GetSubjectIds(user);
        Assert.Empty(result);
    }

    [Fact]
    public void GetSubjectIds_UserIdNotEmpty_NoRecord_ReturnsEmptyList()
    {
        var user = CreateUser("user-1");
        var result = _resolver.GetSubjectIds(user);
        Assert.Empty(result);
    }

    [Fact]
    public void GetSubjectIds_UserIdHasRecord_ReturnsSubjects()
    {
        DbService.AddAssistantByUserId("user-1", [1, 3, 5]);
        var user = CreateUser("user-1");
        var result = _resolver.GetSubjectIds(user);
        Assert.Equal(3, result.Count);
        Assert.Contains(1, result);
        Assert.Contains(3, result);
        Assert.Contains(5, result);
    }

    [Fact]
    public void GetSubjectIds_UsesSubClaim_WhenNameIdentifierMissing()
    {
        DbService.AddAssistantByUserId("user-2", [2]);
        var claims = new[] { new Claim("sub", "user-2") };
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
        var result = _resolver.GetSubjectIds(user);
        Assert.Single(result);
        Assert.Contains(2, result);
    }
}
