using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>Conversation evidence never exposes an anonymous signing path or a storage URL.</summary>
public static class ConversationMistakeImages
{
    public const string ClientName = "ConversationMistakeImages";

    public static bool IsConversationPath(string path)
    {
        // Match the provider's decoded, separator-normalized namespace, including encoded aliases.
        for (var pass = 0; pass < 4; pass++)
        {
            var decoded = Uri.UnescapeDataString(path);
            if (decoded == path) break;
            path = decoded;
        }
        var segments = new List<string>();
        foreach (var part in path.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".") continue;
            if (part == "..") { if (segments.Count > 0) segments.RemoveAt(segments.Count - 1); continue; }
            segments.Add(part);
        }
        return segments.Count >= 2 && segments[0].Equals("mistakes", StringComparison.OrdinalIgnoreCase)
            && segments[1].Equals("conversation", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Portal URL for one mistake picture at a display size. Extraction and conversation pictures are
    /// read through the authenticated per-mistake route (Emenda serves the sized bytes); legacy pictures
    /// keep the signed image route, which applies the same Emenda size vocabulary.
    /// </summary>
    public static string Url(MistakeItemDto item, string path, string size)
    {
        var index = item.SourceRegions.FindIndex(region => region.SourceImagePath == path);
        var display = EmendaImageSize.Normalize(size) ?? EmendaImageSize.Full;
        var managed = item.SourceUploadId?.StartsWith("extract:", StringComparison.Ordinal) == true
            || item.ConversationSource is not null || IsConversationPath(path);
        if (!managed || index < 0)
            return $"/api/image?path={Uri.EscapeDataString(path)}&size={display}";
        var url = $"/api/mistake/{item.Id}/images/{index}?studentId={Uri.EscapeDataString(item.StudentId)}";
        return display == EmendaImageSize.Full ? url : url + "&size=" + display;
    }

    public static IHttpClientBuilder AddConversationMistakeImages(this IServiceCollection services)
        => services.AddHttpClient(ClientName, client => client.Timeout = TimeSpan.FromSeconds(15))
            .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

    /// <summary>Reads one picture of an already authorized mistake through Emenda, at a display size.</summary>
    public static async Task<(byte[] Bytes, string MediaType)> ReadAsync(IEmendaHttpClient emenda, MistakeItemDto item, int index,
        string size, CancellationToken ct)
    {
        if (index < 0 || index >= item.SourceRegions.Count || !Guid.TryParse(item.Id, out var id)) throw new ArgumentOutOfRangeException(nameof(index));
        var image = await emenda.ReadMistakeImageAsync(id, index, size, ct);
        return (image.Bytes, image.ContentType);
    }
}
