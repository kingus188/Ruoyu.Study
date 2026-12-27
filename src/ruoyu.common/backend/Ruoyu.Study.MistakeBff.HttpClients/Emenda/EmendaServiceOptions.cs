namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed class EmendaServiceOptions
{
    public const string SectionName = "EmendaService";
    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string StudentAssertionPrivateKeyPath { get; set; } = "";
    public string StudentAssertionIssuer { get; set; } = "";
    public string StudentAssertionAudience { get; set; } = "";
    public string CallerName { get; set; } = "";
    public bool CanUpload { get; private set; }

    internal void SetSigningKeyValidated() => CanUpload = true;
    private static bool AssertionValue(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 2048
        && value == value.Trim() && !value.Any(char.IsControl);

    public bool TaskReanalysisEnabled { get; set; }
    public bool ExamExportsEnabled { get; set; }

    internal void Validate()
    {
        if ((!string.IsNullOrEmpty(StudentAssertionPrivateKeyPath) || !string.IsNullOrEmpty(StudentAssertionIssuer)
            || !string.IsNullOrEmpty(StudentAssertionAudience) || !string.IsNullOrEmpty(CallerName))
            && (!AssertionValue(StudentAssertionPrivateKeyPath) || !AssertionValue(StudentAssertionIssuer)
                || !AssertionValue(StudentAssertionAudience) || !AssertionValue(CallerName)))
            throw new InvalidOperationException("Student assertion configuration must be complete and valid.");
        if (!Enabled) return;
        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
            || string.IsNullOrWhiteSpace(ApiKey) || ApiKey.Length > 4096
            || ApiKey.Any(c => c < 33 || c > 126))
            throw new InvalidOperationException("Enabled EmendaService requires a valid BaseUrl and ApiKey.");
    }
}
