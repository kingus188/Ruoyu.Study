using System.Security.Claims;
using SignaCore.Client.AspNetCore;
using Xunit;

namespace Ruoyu.Study.AdminConsole.Tests;

public sealed class ResponseVocabularyTests
{
    [Theory]
    [InlineData(SignInReason.AuthorityUnreachable, "identity_unavailable")]
    [InlineData(SignInReason.UserCanceled, "canceled")]
    [InlineData(SignInReason.PreSignInDenied, "denied")]
    [InlineData(SignInReason.InvalidReturnUrl, "sign_in_failed")]
    public void SignInReasons_MapToTheClosedPageVocabulary(SignInReason reason, string expected) =>
        Assert.Equal(expected, AdminConsoleResponseWriter.AuthError(reason));

    [Theory]
    [InlineData("role", "admin", true)]
    [InlineData(ClaimTypes.Role, "admin", true)]
    [InlineData("role", "Admin", false)]
    [InlineData("roles", "admin", false)]
    [InlineData("role", "admin ", false)]
    public void RoleGate_MatchesTheRoleClaimExactly(string type, string value, bool expected)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("role", "teacher"), new Claim(type, value)], "test"));
        Assert.Equal(expected, AdminConsoleRoleGate.HasRole(principal, "admin"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void RoleGate_WithBlankRequiredRole_AdmitsNobody(string? required)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("role", "admin")], "test"));
        Assert.False(AdminConsoleRoleGate.HasRole(principal, required));
    }
}
