using System.Security.Cryptography;
using ImageMagick;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace WebApi.Services;

/// <summary>Submit original tutoring images through the existing student intake workflow.</summary>
public sealed class AiTutorMistakeWriter(IStudentHttpClient uploads, StudentSharedOriginals originals)
{
    internal static (byte[] Bytes, string Mime) Decode(string image)
    {
        if (image.Length > 6_000_000) throw new ArgumentException("Image exceeds the tutoring budget.");
        var separator = image.IndexOf(',');
        var media = separator < 0 ? null : image[..separator] switch
        {
            "data:image/jpeg;base64" => "image/jpeg",
            "data:image/png;base64" => "image/png",
            "data:image/webp;base64" => "image/webp",
            _ => null
        };
        if (media is null) throw new ArgumentException("Invalid tutoring image.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(image[(separator + 1)..]); }
        catch (FormatException) { throw new ArgumentException("Invalid tutoring image."); }
        if (bytes.Length == 0) throw new ArgumentException("An original question image is required.");
        if (StudentSharedOriginals.ImageMedia(bytes) != media) throw new ArgumentException("Image content does not match its media type.");
        try { using var decoded = GuardedImageDecoder.Load(bytes); }
        catch (Exception error) when (error is MagickException or InvalidDataException or ArgumentException)
        { throw new ArgumentException("Invalid tutoring image."); }
        return (bytes, media);
    }

    internal Task<object> SaveAsync(AiTutorLearningLeases.Lease lease, string studentId, string image, CancellationToken ct)
    {
        var (bytes, media) = Decode(image);
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        return Once(lease, hash, ct, () => SubmitAsync(studentId, bytes, media, hash, ct));
    }

    internal Task<object> SaveAsync(AiTutorLearningLeases.Lease lease, string studentId, Guid conversation, Guid image, CancellationToken ct)
        => Once(lease, image.ToString("D"), ct, async () => await ReceiptAsync(await originals.SubmitAsync(studentId, conversation, image, ct), studentId, ct));

    private static Task<object> Once(AiTutorLearningLeases.Lease lease, string key, CancellationToken ct, Func<Task<object>> submit)
    {
        ct.ThrowIfCancellationRequested();
        lock (lease.Saves)
        {
            if (lease.Saves.TryGetValue(key, out var existing)) return existing;
            if (lease.Saves.Count >= 2) throw new ArgumentException("At most two original images can be submitted per turn.");
            // Keep failed/unknown outcomes too: repeating a callback must not repeat a write.
            var pending = submit();
            lease.Saves.Add(key, pending);
            return pending;
        }
    }

    private async Task<object> SubmitAsync(string studentId, byte[] bytes, string media, string hash, CancellationToken ct)
    {
        var staged = await uploads.StageImageAsync(bytes, media, ct);
        if (!staged.Success || string.IsNullOrWhiteSpace(staged.StagingPath))
            throw new InvalidDataException("Question image staging is unavailable.");
        ct.ThrowIfCancellationRequested();
        var result = await uploads.UploadImagesByPathsAsync(studentId, [staged.StagingPath], [hash], null, ct);
        return await ReceiptAsync(result, studentId, ct);
    }

    private async Task<object> ReceiptAsync(UploadImagesResult result, string studentId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (result.Success && result.Record is { } record)
            return Receipt(record, studentId, "submitted");
        if (!result.Success && result.Duplicates is [{ ImageIndex: 0 } duplicate]
            && Guid.TryParse(duplicate.UploadRecordId, out var duplicateId) && duplicateId != Guid.Empty)
        {
            var existing = await uploads.GetUploadRecordStrictAsync(studentId, duplicate.UploadRecordId, ct);
            if (existing is not null && Guid.TryParse(existing.Id, out var actual) && actual == duplicateId)
                return Receipt(existing, studentId, "already_submitted");
        }
        throw new InvalidDataException("Question submission outcome is unavailable.");
    }

    private static object Receipt(UploadRecordDto record, string studentId, string status)
    {
        if (!string.Equals(record.StudentId, studentId, StringComparison.OrdinalIgnoreCase)
            || !Guid.TryParse(record.Id, out var id) || id == Guid.Empty
            || !UploadStatusConstants.EnglishNames.ContainsKey(record.Status))
            throw new InvalidDataException("Invalid question submission scope.");
        return new { status, uploadId = id.ToString("D"), processingStatus = UploadStatusConstants.GetEnglishName(record.Status),
            note = "The original image is submitted to the existing recognition and review workflow. This is not a confirmed mistake or proof of mastery." };
    }
}
