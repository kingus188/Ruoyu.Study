using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;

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

    public static string Url(MistakeItemDto item, string path, string size)
    {
        var index = item.SourceRegions.FindIndex(region => region.SourceImagePath == path);
        if (item.SourceUploadId?.StartsWith("extract:", StringComparison.Ordinal) == true
            && Guid.TryParseExact(item.SourceUploadId[8..], "N", out var job) && job != Guid.Empty
            && Guid.TryParse(item.QuestionId, out var question) && question != Guid.Empty && index >= 0)
            return $"/api/emenda/extractions/{job:D}/questions/{question:D}/images/{index}?studentId={Uri.EscapeDataString(item.StudentId)}";
        if (item.ConversationSource is null && !IsConversationPath(path))
            return $"/api/image?path={Uri.EscapeDataString(path)}&size={size}";
        return $"/api/mistake/{item.Id}/images/{index}?studentId={Uri.EscapeDataString(item.StudentId)}";
    }

    public static IHttpClientBuilder AddConversationMistakeImages(this IServiceCollection services)
        => services.AddHttpClient(ClientName, client => client.Timeout = TimeSpan.FromSeconds(15))
            .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

    public static async Task<(byte[] Bytes, string MediaType)> ReadAsync(IMistakeHttpClient mistakes, IHttpClientFactory clients,
        MistakeItemDto item, int index, CancellationToken ct)
    {
        if (index < 0 || index >= item.SourceRegions.Count) throw new ArgumentOutOfRangeException(nameof(index));
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(15));
        var token = budget.Token;
        var signed = await mistakes.GetPresignedUrlAsync(item.SourceRegions[index].SourceImagePath, 60, "full", token);
        if (!Uri.TryCreate(signed.Url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0)
            throw new InvalidDataException();
        using var client = clients.CreateClient(ClientName);
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        var media = response.Content.Headers.ContentType?.MediaType;
        if (media is not ("image/jpeg" or "image/png" or "image/webp") || response.Content.Headers.ContentLength > 15 * 1024 * 1024)
            throw new InvalidDataException();
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int count;
        while ((count = await stream.ReadAsync(buffer, token)) > 0)
        {
            if (output.Length + count > 15 * 1024 * 1024) throw new InvalidDataException();
            output.Write(buffer, 0, count);
        }
        token.ThrowIfCancellationRequested();
        return (output.ToArray(), media);
    }
}
