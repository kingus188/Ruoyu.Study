using Qz.Infra.Auth.WebApi.Client.Dto;

namespace Ruoyu.Study.Client.Api;

internal static class Roles
{
    internal const string Consultant = "Consultant";
    internal const string Teacher = "Teacher";
    internal const string Assistant = "Assistant";
    internal const string Parents = "Parents";
    internal const string Student = "Student";
    internal const string Administrator = "Administrator";

    internal static bool IsTeacher(string role)
    {
        return role is (Roles.Teacher or Roles.Assistant or Roles.Consultant);
    }

    internal static bool IsTeacher(this LoginStatus loginStatus)
    {
        return IsTeacher(loginStatus.Role);
    }

    internal static bool IsParent(this LoginStatus loginStatus)
    {
        return loginStatus.Role is Roles.Parents;
    }
}