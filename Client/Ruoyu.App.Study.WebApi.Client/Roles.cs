using Qz.Infra.Auth.WebApi.Client.Dto;

namespace Ruoyu.App.Study.WebApi.Client;

public static class Roles
{
    public const string Consultant = "Consultant";
    public const string Teacher = "Teacher";
    public const string Assistant = "Assistant";
    public const string Parents = "Parents";
    public const string Student = "Student";
    public const string Administrator = "Administrator";

    public static bool IsTeacher(string role)
    {
        return role is (Roles.Teacher or Roles.Assistant or Roles.Consultant);
    }

    public static bool IsTeacher(this LoginStatus loginStatus)
    {
        return IsTeacher(loginStatus.Role);
    }

    public static bool IsParent(this LoginStatus loginStatus)
    {
        return loginStatus.Role is Roles.Parents;
    }
}