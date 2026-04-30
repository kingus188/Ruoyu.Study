namespace QuantumZhou.Identity.Host;

internal sealed class AdminWebOptions
{
    public const string SectionName = "AdminWeb";

    public string[] AdminUsernames { get; set; } = Array.Empty<string>();
}
