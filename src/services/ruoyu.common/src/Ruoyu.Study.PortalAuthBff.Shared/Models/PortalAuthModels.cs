namespace Ruoyu.Study.PortalAuthBff.Shared.Models;

/// <summary>
/// Configuration for the shared <c>EnumOptionsController</c>.
/// Registered via <c>services.Configure&lt;EnumOptionsSettings&gt;(...)</c> in each portal's Program.cs.
/// </summary>
public class EnumOptionsSettings
{
    /// <summary>
    /// When true, the response includes a <c>classifications</c> group (user_portal only).
    /// Default false matches teacher_portal / assistant_portal behavior.
    /// </summary>
    public bool IncludeClassifications { get; set; } = false;

    /// <summary>
    /// When true, grade display names use <c>GradeConstants.FullDisplayNames</c> (e.g. "小学一年级");
    /// when false, they use <c>GradeConstants.DisplayNames</c> (e.g. "一年级").
    /// Default false matches teacher_portal / assistant_portal behavior; user_portal sets this to true
    /// to preserve its original response data.
    /// </summary>
    public bool UseFullGradeDisplayNames { get; set; } = false;
}

/// <summary>
/// Request body for <c>POST api/student/set-default</c>.
/// </summary>
public class SetDefaultStudentRequest
{
    public string StudentId { get; set; } = string.Empty;
}

/// <summary>
/// Student summary returned by <c>IStudentInfoFetcher</c> and embedded in each portal's
/// login response. Field set matches the per-portal <c>StudentInfo</c> classes that this replaces.
/// </summary>
public class StudentInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

/// <summary>
/// Single enum option row returned by <c>GET api/enum-options</c>.
/// </summary>
public sealed record EnumOption(int Value, string Name, string DisplayName);
