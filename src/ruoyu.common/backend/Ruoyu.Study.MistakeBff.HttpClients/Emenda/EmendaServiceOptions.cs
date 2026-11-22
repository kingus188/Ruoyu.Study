namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed class EmendaServiceOptions
{
    public const string SectionName = "EmendaService";
    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "";
    public string ApiKey { get; set; } = "";

    public bool CallerRevisionsEnabled { get; set; }
    public string TutorBaseUrl { get; set; } = "";
    public string TutorAnalysisKey { get; set; } = "";
    public bool RegionAnalysisEnabled => CallerRevisionsEnabled && !string.IsNullOrWhiteSpace(TutorAnalysisKey);

    internal void Validate()
    {
        if (!Enabled) return;
        if (RegionAnalysisEnabled && (!Uri.TryCreate(TutorBaseUrl, UriKind.Absolute, out var tutor)
            || tutor.Scheme is not ("http" or "https") || tutor.UserInfo.Length != 0 || tutor.Query.Length != 0 || tutor.Fragment.Length != 0
            || TutorAnalysisKey.Length > 4096 || TutorAnalysisKey.Any(c => c < 33 || c > 126)))
            throw new InvalidOperationException("Regional analysis requires a valid TutorBaseUrl and TutorAnalysisKey.");
        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
            || string.IsNullOrWhiteSpace(ApiKey) || ApiKey.Length > 4096
            || ApiKey.Any(c => c < 33 || c > 126))
            throw new InvalidOperationException("Enabled EmendaService requires a valid BaseUrl and ApiKey.");
    }
}
