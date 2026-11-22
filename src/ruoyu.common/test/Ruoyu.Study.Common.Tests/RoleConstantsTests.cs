using Ruoyu.Study.Common.Constants;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public class RoleConstantsTests
{
    [Fact]
    public void Student_ShouldBeStudentString()
    {
        Assert.Equal("student", RoleConstants.Student);
    }

    [Fact]
    public void Teacher_ShouldBeTeacherString()
    {
        Assert.Equal("teacher", RoleConstants.Teacher);
    }

    [Fact]
    public void Admin_ShouldBeAdminString()
    {
        Assert.Equal("admin", RoleConstants.Admin);
    }

    [Fact]
    public void StaffRoles_ShouldContainTeacherAndAdmin()
    {
        Assert.Equal(2, RoleConstants.StaffRoles.Length);
        Assert.Contains(RoleConstants.Teacher, RoleConstants.StaffRoles);
        Assert.Contains(RoleConstants.Admin, RoleConstants.StaffRoles);
    }

    [Fact]
    public void StaffRoles_ShouldNotContainStudent()
    {
        Assert.DoesNotContain(RoleConstants.Student, RoleConstants.StaffRoles);
    }
}
