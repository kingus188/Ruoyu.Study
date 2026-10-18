namespace WebApi.Services;

/// <summary>Optional startup snapshot; invalid configuration disables only this adapter.</summary>
public sealed class AiTutorOptions
{
    public Uri? BaseAddress { get; }
    internal TimeSpan OperationTimeout { get; init; } = TimeSpan.FromSeconds(110);
    internal static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    public AiTutorOptions(string? url)
    {
        if (!string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https" && !string.IsNullOrEmpty(uri.Host)
            && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment))
            BaseAddress = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }
}
