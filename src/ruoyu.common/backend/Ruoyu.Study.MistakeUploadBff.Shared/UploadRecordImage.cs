using System.Net;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace Ruoyu.Study.MistakeUploadBff.Shared;

/// <summary>Both portals authorize the requesting principal before invoking this record-scoped read.</summary>
public sealed class UploadRecordImage(IStudentHttpClient records, StudentSharedOriginals originals, IHttpClientFactory clients)
{
    internal static string Url(string student, UploadRecordDto record, int index, string size)
    {
        var path = record.ImageEntries[index].Path;
        return MistakeImages.IsSharedOriginalPath(path)
            ? $"/api/upload-record/{record.Id}/images/{index}?studentId={Uri.EscapeDataString(student)}&size={size}"
            : $"/api/image?path={Uri.EscapeDataString(path)}&size={size}";
    }

    public async Task<IActionResult> ReadAsync(string student, Guid id, int index, string? size, CancellationToken ct)
    {
        if (size is not (null or "full" or "small" or "medium" or "thumbnail")) return new BadRequestResult();
        if (index < 0) return new NotFoundResult();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var record = await records.GetUploadRecordStrictAsync(student, id.ToString("D"), budget.Token);
            if (record == null || !Guid.TryParse(record.Id, out var actual) || actual != id || record.StudentId != student || index >= record.ImageEntries.Count)
                return new NotFoundResult();
            var path = record.ImageEntries[index].Path;
            if (!MistakeImages.IsSharedOriginalPath(path)) return new NotFoundResult();
            var url = await originals.PresignAsync(student, id, path, size ?? "full", budget.Token);
            // Only Student supplies the signed target. This separate transport never carries the service key.
            using var client = clients.CreateClient(MistakeImages.ClientName);
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, budget.Token);
            response.EnsureSuccessStatusCode();
            await response.Content.LoadIntoBufferAsync(15 * 1024 * 1024, budget.Token);
            var bytes = await response.Content.ReadAsByteArrayAsync(budget.Token);
            // Some S3 backends serve the original as octet-stream. Only serve known image signatures.
            var media = StudentSharedOriginals.ImageMedia(bytes);
            return media == null ? new StatusCodeResult(502) : new FileContentResult(bytes, media);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { return new StatusCodeResult(504); }
        catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound) { return new NotFoundResult(); }
        catch (Exception) { return new StatusCodeResult(502); }
    }
}
