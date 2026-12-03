using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public static class VocabularyNotebookPhoto
{
    public const int MaxPhotoBytes = 20 * 1024 * 1024;

    public static async Task<(byte[] Content, string ContentType)?> ReadAsync(HttpRequest request, CancellationToken ct)
    {
        if (!request.HasFormContentType) return null;
        IFormCollection form;
        try { form = await request.ReadFormAsync(ct); }
        catch (Exception error) when (error is InvalidDataException or IOException or BadHttpRequestException) { return null; }
        if (form.Files.Count != 1 || form.Files[0].Name != "file") return null;
        var file = form.Files[0];
        var type = (file.ContentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        if (type is not ("image/jpeg" or "image/png") || file.Length is 0 or > MaxPhotoBytes) return null;
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return (buffer.ToArray(), type);
    }
}
