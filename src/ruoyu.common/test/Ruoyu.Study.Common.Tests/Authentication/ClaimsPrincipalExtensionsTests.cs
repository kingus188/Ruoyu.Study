using System;
using System.Security.Claims;
using FluentAssertions;
using Ruoyu.Study.Common.Authentication;
using Ruoyu.Study.Common.Constants;
using Xunit;

namespace Ruoyu.Study.Common.Tests.Authentication;

public class ClaimsPrincipalExtensionsTests
{
    private static ClaimsPrincipal BuildPrincipal(params Claim[] claims)
    {
        var identity = new ClaimsIdentity(claims, "TestAuth");
        return new ClaimsPrincipal(identity);
    }

    // ---------- GetUserId ----------

    [Fact]
    public void GetUserId_ReturnsNull_WhenPrincipalIsNull()
    {
        ClaimsPrincipal? user = null;
        user.GetUserId().Should().BeNull();
    }

    [Fact]
    public void GetUserId_ReturnsNull_WhenNoUserIdClaim()
    {
        var user = BuildPrincipal(new Claim("other", "value"));
        user.GetUserId().Should().BeNull();
    }

    [Fact]
    public void GetUserId_PrefersNameIdentifier_OverSub()
    {
        var user = BuildPrincipal(
            new Claim(ClaimTypes.NameIdentifier, "user-from-nameid"),
            new Claim("sub", "user-from-sub"));
        user.GetUserId().Should().Be("user-from-nameid");
    }

    [Fact]
    public void GetUserId_FallsBackToSub_WhenNameIdentifierMissing()
    {
        var user = BuildPrincipal(new Claim("sub", "user-from-sub"));
        user.GetUserId().Should().Be("user-from-sub");
    }

    // ---------- GetRequiredUserId ----------

    [Fact]
    public void GetRequiredUserId_Throws_WhenUserIdMissing()
    {
        var user = BuildPrincipal();
        var act = () => user.GetRequiredUserId();
        act.Should().Throw<UnauthorizedAccessException>()
            .WithMessage("*User id is missing*");
    }

    [Fact]
    public void GetRequiredUserId_ReturnsValue_WhenPresent()
    {
        var user = BuildPrincipal(new Claim(ClaimTypes.NameIdentifier, "user-id"));
        user.GetRequiredUserId().Should().Be("user-id");
    }

    // ---------- GetRoles ----------

    [Fact]
    public void GetRoles_ReturnsEmpty_WhenNoRoleClaims()
    {
        var user = BuildPrincipal(new Claim("sub", "u1"));
        user.GetRoles().Should().BeEmpty();
    }

    [Fact]
    public void GetRoles_ReadsBothRoleClaimTypes()
    {
        var user = BuildPrincipal(
            new Claim(ClaimTypes.Role, "teacher"),
            new Claim("role", "assistant"));
        var roles = user.GetRoles();
        roles.Should().HaveCount(2);
        roles.Should().Contain(new[] { "teacher", "assistant" });
    }

    [Fact]
    public void GetRoles_DeduplicatesCaseInsensitively()
    {
        var user = BuildPrincipal(
            new Claim(ClaimTypes.Role, "Teacher"),
            new Claim("role", "teacher"));
        user.GetRoles().Should().HaveCount(1);
    }

    // ---------- IsInAnyRole ----------

    [Fact]
    public void IsInAnyRole_ReturnsFalse_WhenPrincipalNull()
    {
        ClaimsPrincipal? user = null;
        user.IsInAnyRole("teacher").Should().BeFalse();
    }

    [Fact]
    public void IsInAnyRole_ReturnsFalse_WhenRoleEmpty()
    {
        var user = BuildPrincipal(new Claim("role", "teacher"));
        user.IsInAnyRole("").Should().BeFalse();
    }

    [Fact]
    public void IsInAnyRole_IsCaseInsensitive()
    {
        var user = BuildPrincipal(new Claim("role", "teacher"));
        user.IsInAnyRole("TEACHER").Should().BeTrue();
        user.IsInAnyRole("Teacher").Should().BeTrue();
        user.IsInAnyRole("teacher").Should().BeTrue();
    }

    [Fact]
    public void IsInAnyRole_ReturnsFalse_WhenRoleNotPresent()
    {
        var user = BuildPrincipal(new Claim("role", "teacher"));
        user.IsInAnyRole("student").Should().BeFalse();
    }

    [Fact]
    public void IsInAnyRole_ReturnsFalse_WhenNoRolesProvided()
    {
        var user = BuildPrincipal(new Claim("role", "teacher"));
        user.IsInAnyRole().Should().BeFalse();
    }

    [Fact]
    public void IsInAnyRole_ReturnsTrue_WhenAnyRoleMatches()
    {
        var user = BuildPrincipal(new Claim("role", "assistant"));
        user.IsInAnyRole(RoleConstants.Teacher, RoleConstants.Assistant).Should().BeTrue();
    }

    [Fact]
    public void IsInAnyRole_ReturnsFalse_WhenNoneMatch()
    {
        var user = BuildPrincipal(new Claim("role", "student"));
        user.IsInAnyRole(RoleConstants.Teacher, RoleConstants.Assistant).Should().BeFalse();
    }

    // ---------- IsStaff ----------

    [Theory]
    [InlineData(RoleConstants.Teacher, true)]
    [InlineData(RoleConstants.Assistant, true)]
    [InlineData(RoleConstants.Admin, true)]
    [InlineData(RoleConstants.Student, false)]
    public void IsStaff_ReturnsExpectedForEachRole(string role, bool expected)
    {
        var user = BuildPrincipal(new Claim("role", role));
        user.IsStaff().Should().Be(expected);
    }

    [Fact]
    public void IsStaff_ReturnsFalse_WhenNoRole()
    {
        var user = BuildPrincipal();
        user.IsStaff().Should().BeFalse();
    }

    [Fact]
    public void IsStaff_ReturnsTrue_WhenMultipleStaffRoles()
    {
        var user = BuildPrincipal(
            new Claim("role", "teacher"),
            new Claim("role", "assistant"));
        user.IsStaff().Should().BeTrue();
    }
}
