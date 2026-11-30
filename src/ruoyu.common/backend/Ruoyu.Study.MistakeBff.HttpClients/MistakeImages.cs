using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>Mistake pictures never expose an anonymous signing path or a storage URL.</summary>
public static class MistakeImages
{
    public const string ClientName = "MistakeImages";

    /// <summary>
    /// The prefix Emenda's retired conversation collection wrote to (mistake-http-v11). Its objects belong to no
    /// mistake any more and may hold other students' evidence, so Portal never signs or links them.
    /// </summary>
    public static bool IsRetiredConversationPath(string path) => Under(path, "mistakes", "conversation");
    public static bool IsSharedOriginalPath(string path) => Under(path, "uploads", "originals");

    private static bool Under(string path, string root, string folder)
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
        return segments.Count >= 2 && segments[0].Equals(root, StringComparison.OrdinalIgnoreCase)
            && segments[1].Equals(folder, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Portal URL for one mistake picture at a display size. Extraction pictures are read through the
    /// authenticated per-mistake route (Emenda serves the sized bytes), as is any path under the retired
    /// conversation prefix (Emenda answers 404); legacy pictures keep the signed image route, which applies the
    /// same Emenda size vocabulary.
    /// </summary>
    public static string Url(MistakeItemDto item, string path, string size)
    {
        var index = item.SourceRegions.FindIndex(region => region.SourceImagePath == path);
        return LocalUrl(item, path, index, EmendaImageSize.Normalize(size) ?? EmendaImageSize.Full);
    }

    private static string LocalUrl(MistakeItemDto item, string path, int index, string size)
    {
        if (index < 0 || (!MistakeSourceKind.IsManaged(item) && !IsRetiredConversationPath(path)))
            return $"/api/image?path={Uri.EscapeDataString(path)}&size={size}";
        var url = $"/api/mistake/{item.Id}/images/{index}?studentId={Uri.EscapeDataString(item.StudentId)}";
        return size == EmendaImageSize.Full ? url : url + "&size=" + size;
    }

    public static List<EmendaDisplayLinks> ForDisplay(MistakeItemDto item, bool list = false)
    {
        return item.SourceRegions.Select((region, index) =>
        {
            var image = item.Content.Images.ElementAtOrDefault(index);
            EmendaDisplayLinks? upstream = null;
            if (image is not null && (image.DisplayUrl ?? image.ThumbnailUrl ?? image.DetailUrl ?? image.FullscreenUrl ?? image.OriginalUrl) is not null)
                upstream = new(image.DisplayUrl!, image.ThumbnailUrl!, image.DetailUrl!, image.FullscreenUrl!, image.OriginalUrl!);

            return EmendaDisplayLinks.ForPortal(upstream, $"/api/mistakes/{item.Id}/images/{index}",
                size => LocalUrl(item, region.SourceImagePath, index, size), list);
        }).ToList();
    }

    public static IHttpClientBuilder AddMistakeImages(this IServiceCollection services)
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
