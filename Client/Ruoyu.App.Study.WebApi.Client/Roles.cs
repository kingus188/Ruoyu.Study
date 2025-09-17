namespace Ruoyu.App.Study.WebApi.Client;

public static class Roles
{
    public const string Consultant = "Consultant";
    public const string Teacher = "Teacher";
    public const string Assistant = "Assistant";
    public const string Parents = "Parents";
    public const string Student = "Student";
    public const string Administrator = "Administrator";

    public static bool IsAssistant(string role)
    {
        return role is Assistant;
    }

    public static bool IsTeacher(string role)
    {
        return role is Teacher or Consultant;
    }

    public static bool IsParent(string role)
    {
        return role is Roles.Parents;
    }
}