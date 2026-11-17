namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed class EmendaServiceOptions
{
    public const string SectionName = "EmendaService";
    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "";
    public string ApiKey { get; set; } = "";

    internal void Validate()
    {
        if (!Enabled) return;
        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
            || string.IsNullOrWhiteSpace(ApiKey) || ApiKey.Length > 4096
            || ApiKey.Any(c => c < 33 || c > 126))
            throw new InvalidOperationException("Enabled EmendaService requires a valid BaseUrl and ApiKey.");
    }
}
