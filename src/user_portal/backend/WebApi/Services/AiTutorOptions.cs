using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace WebApi.Services;

/// <summary>Optional startup snapshot; invalid configuration disables only this adapter.</summary>
public sealed class AiTutorOptions
{
    private static readonly TimeSpan DefaultOperation = TimeSpan.FromSeconds(110);
    private static readonly TimeSpan DefaultChatFirst = TimeSpan.FromSeconds(110);
    private static readonly TimeSpan DefaultChatIdle = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DefaultChatTotal = TimeSpan.FromSeconds(165);

    public Uri? BaseAddress { get; }
    public bool CollectMistakes { get; }
    public string CollectionKey { get; }
    internal TimeSpan OperationTimeout { get; init; } = DefaultOperation;
    internal TimeSpan ChatFirstOutputTimeout { get; init; } = DefaultChatFirst;
    internal TimeSpan ChatInactivityTimeout { get; init; } = DefaultChatIdle;
    internal TimeSpan ChatTotalTimeout { get; init; } = DefaultChatTotal;
    internal static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    public AiTutorOptions(string? url, IConfiguration? service = null)
    {
        CollectMistakes = bool.TryParse(service?["CollectMistakes"], out var collect) && collect;
        CollectionKey = service?["CollectionKey"] ?? "";
        if (CollectMistakes && (CollectionKey.Length is < 32 or > 256 || CollectionKey.Any(char.IsControl)))
            throw new InvalidOperationException("AiTutorService requires an independent CollectionKey for conversation collection.");
        if (!string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https" && !string.IsNullOrEmpty(uri.Host)
            && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment))
            BaseAddress = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
        // Optional integer-second budgets: unset, unparsable or non-positive keys keep the defaults,
        // so a misconfigured value cannot disable the adapter's safety budgets.
        OperationTimeout = Seconds(service?["OperationTimeoutSeconds"]) ?? DefaultOperation;
        ChatFirstOutputTimeout = Seconds(service?["ChatFirstOutputTimeoutSeconds"]) ?? DefaultChatFirst;
        ChatInactivityTimeout = Seconds(service?["ChatInactivityTimeoutSeconds"]) ?? DefaultChatIdle;
        ChatTotalTimeout = Seconds(service?["ChatTotalTimeoutSeconds"]) ?? DefaultChatTotal;
    }

    private static TimeSpan? Seconds(string? seconds)
        => int.TryParse(seconds, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0 ? TimeSpan.FromSeconds(value) : null;
}
