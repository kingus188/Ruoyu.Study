using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>Dedicated Student transport: no browser credentials, redirects, cookies or retries.</summary>
public sealed class StudentSharedOriginals(IHttpClientFactory factory)
{
    public const int MaxBytes = 4_500_000;
    internal const string ClientName = "StudentSharedOriginals";
    private record Envelope<T>(bool Success, T? Data);
    private record Attachment(Guid ImageId, string Sha256, string MimeType, int ByteLength);

    public async Task<Guid> AttachAsync(string student, Guid conversation, byte[] bytes, string mime, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Originals(student, conversation)) { Content = new ByteArrayContent(bytes) };
        request.Content.Headers.ContentType = new(mime);
        var attached = await JsonAsync<Attachment>(request, ct);
        if (attached.ImageId == Guid.Empty || attached.MimeType != mime || attached.ByteLength != bytes.Length ||
            attached.Sha256 != Convert.ToHexStringLower(SHA256.HashData(bytes))) throw new InvalidDataException("Invalid attachment receipt.");
        return attached.ImageId;
    }

    public async Task<(byte[] Bytes, string Mime)> ReadAsync(string student, Guid conversation, Guid image, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Originals(student, conversation)}/{image:D}");
        using var client = factory.CreateClient(ClientName);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        var mime = response.Content.Headers.ContentType?.MediaType;
        if (mime is not ("image/png" or "image/jpeg" or "image/webp") || response.Content.Headers.ContentEncoding.Count != 0)
            throw new InvalidDataException("Invalid shared original media.");
        await response.Content.LoadIntoBufferAsync(MaxBytes, ct);
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        if (ImageMedia(bytes) != mime) throw new InvalidDataException("Shared original content does not match its media type.");
        return (bytes, mime);
    }

    public static string? ImageMedia(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[137, 80, 78, 71, 13, 10, 26, 10])) return "image/png";
        if (bytes.StartsWith((ReadOnlySpan<byte>)[255, 216, 255])) return "image/jpeg";
        return bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes.Slice(8, 4).SequenceEqual("WEBP"u8) ? "image/webp" : null;
    }

    public async Task<UploadImagesResult> SubmitAsync(string student, Guid conversation, Guid image, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Originals(student, conversation)}/{image:D}/submit");
        return await JsonAsync<UploadImagesResult>(request, ct);
    }

    public async Task<string> PresignAsync(string student, Guid recordId, string path, string size, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/students/{StudentSegment(student)}/uploads/{recordId:D}/originals/presigned-url")
            { Content = JsonContent.Create(new { objectPath = path, size, expirySeconds = 300 }) };
        var result = await JsonAsync<PresignedUrlResult>(request, ct);
        if (!Uri.TryCreate(result.Url, UriKind.Absolute, out var url) || url.Scheme is not ("https" or "http") || url.UserInfo.Length != 0)
            throw new InvalidDataException("Invalid Student image location.");
        return result.Url;
    }

    private static string StudentSegment(string student) => student.Length is > 0 and <= 36 && student is not ("." or "..") && !student.Any(c => c is '/' or '\\' or '%' || char.IsControl(c))
        ? Uri.EscapeDataString(student) : throw new ArgumentException("Invalid Student identifier.");

    private static string Originals(string student, Guid conversation) => $"api/students/{StudentSegment(student)}/conversations/{conversation:D}/originals";
    private async Task<T> JsonAsync<T>(HttpRequestMessage request, CancellationToken ct) where T : class
    {
        using var client = factory.CreateClient(ClientName);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType != "application/json") throw new InvalidDataException("Invalid Student response.");
        await response.Content.LoadIntoBufferAsync(128 * 1024, ct);
        return await response.Content.ReadFromJsonAsync<Envelope<T>>(ct) is { Success: true, Data: { } value } ? value
            : throw new InvalidDataException("Invalid Student receipt.");
    }
}

public sealed class SharedOriginalsAccess(IConfiguration configuration)
{
    internal string? PortalKey { get; } = configuration["SharedOriginals:PortalKey"];
    internal Uri? BaseAddress { get; } = ServiceAddress(configuration["StudentService:Url"]);
    public bool CanRead => BaseAddress != null && PortalKey is { Length: >= 32 } && !string.IsNullOrWhiteSpace(PortalKey);
    private static Uri? ServiceAddress(string? value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback) && uri.Host.Length != 0
        && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0
        ? new Uri(uri.AbsoluteUri.TrimEnd('/') + "/") : null;
    private readonly HashSet<string> enabled = configuration.GetSection("SharedOriginals:EnabledStudents").GetChildren()
        .Select(x => x.Value).OfType<string>().ToHashSet(StringComparer.Ordinal);
    public bool CanAttach(string canonicalStudent) => CanRead && enabled.Contains(canonicalStudent);
}

public static class StudentSharedOriginalsRegistration
{
    public static void AddStudentSharedOriginals(this IServiceCollection services)
    {
        services.AddSingleton<SharedOriginalsAccess>();
        services.AddScoped<StudentSharedOriginals>();
        services.AddHttpClient(StudentSharedOriginals.ClientName, (sp, client) =>
        {
            var access = sp.GetRequiredService<SharedOriginalsAccess>();
            if (!access.CanRead) throw new InvalidOperationException("Student shared originals are not configured.");
            client.BaseAddress = access.BaseAddress;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access.PortalKey);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
    }
}
