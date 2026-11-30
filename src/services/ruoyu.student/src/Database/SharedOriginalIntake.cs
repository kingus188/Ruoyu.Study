using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Database;

internal sealed class SharedOriginalIntake(StudentDbContext db, SharedOriginalStore originals, IOssService oss,
    IImageUploadRecordRepository records, IImageFingerprintRepository fingerprints, IUploadAnalysisQueue queue,
    ISourceObjectProtection protection)
{
    internal async Task<UploadImagesResult?> SubmitHeldAsync(string student, Guid conversation, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await originals.LockStudentAsync(student, ct);
        var image = await originals.HeldAsync(student, "chat", conversation, id, ct);
        if (image == null) return null;
        await originals.VerifiedBytesAsync(image, ct);
        var result = await SubmitLockedAsync(student, [image], null, null, ct);
        await tx.CommitAsync(ct);
        if (result.Success) queue.Enqueue(result.Record!.Id);
        return result;
    }

    internal async Task<UploadImagesResult> SubmitStagingAsync(string student, IReadOnlyList<string> paths, string? comments, Guid? appendTo, CancellationToken ct)
    {
        if (paths.Count is 0 or > 50 || !paths.All(SharedOriginalKeys.IsStaging)) throw new ArgumentException("Invalid staging paths.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await originals.LockStudentAsync(student, ct);
        ImageUploadRecordModel? record = null;
        if (appendTo.HasValue)
        {
            record = await records.GetByIdAndStudentIdAsync(appendTo.Value,student);
            if (record == null || record.Status == (int)UploadStatus.Processing) return new();
            if (await records.IsSourceFrozenAsync(record.Id)) throw new SourceFrozenException();
        }
        var images = new List<OriginalDescriptor>();
        foreach (var key in paths)
        {
            using var stream = await oss.DownloadAsync(key);
            var bytes = await SharedOriginalStore.ReadBoundedAsync(stream, SharedOriginalStore.MaxBytes, ct);
            images.Add(await originals.RegisterLockedAsync(student, bytes, ct));
        }
        var result = await SubmitLockedAsync(student, images, comments, record, ct);
        await tx.CommitAsync(ct);
        if (result.Success)
        {
            queue.Enqueue(result.Record!.Id);
            foreach (var path in paths) await protection.DeleteIfUnreferencedAsync(path,oss,ct);
        }
        return result;
    }

    private async Task<UploadImagesResult> SubmitLockedAsync(string student, List<OriginalDescriptor> images, string? comments, ImageUploadRecordModel? append, CancellationToken ct)
    {
        var duplicates = new List<DuplicateImageInfo>();
        var seen = new HashSet<Guid>();
        for (var i = 0; i < images.Count; i++)
        {
            var image = images[i];
            if (!seen.Add(image.ImageId)) return new() { Duplicates = [new() { ImageIndex=i, CreatedAt=DateTimeOffset.MinValue }] };
            // A hold is an actual, current record reference. A chat registration or orphan fingerprint is not a submission.
            var recordId = await db.Database.SqlQuery<Guid?>($"SELECT record_id AS \"Value\" FROM original_upload_hold WHERE image_id={image.ImageId} ORDER BY record_id LIMIT 1").FirstOrDefaultAsync(ct);
            if (recordId == null)
            {
                // Old clients supplied hashes. Never accept one as proof without verifying the current object's bytes and membership.
                var candidates = await fingerprints.GetByHashesAndStudentIdAsync([image.Sha256],student);
                foreach (var fp in candidates.Where(f => f.UploadRecordId.HasValue && !SharedOriginalKeys.IsReservedOrUnsafe(f.OssPath)))
                {
                    var legacy = await records.GetByIdAndStudentIdAsync(fp.UploadRecordId!.Value,student);
                    if (legacy == null || !legacy.ImagePaths.Any(p => p.Path == fp.OssPath)) continue;
                    try
                    {
                        using var stream = await oss.DownloadAsync(fp.OssPath);
                        if (Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct)) != image.Sha256) continue;
                    }
                    catch (Exception e) when (e is FileNotFoundException or Minio.Exceptions.ObjectNotFoundException) { continue; }
                    recordId = legacy.Id;
                    break;
                }
            }
            if (recordId.HasValue && await records.GetByIdAndStudentIdAsync(recordId.Value,student) is { } existing)
                duplicates.Add(new() { ImageIndex=i, UploadRecordId=existing.Id, CreatedAt=existing.CreatedAt });
        }
        if (duplicates.Count > 0) return new() { Duplicates=duplicates };
        var record = append ?? new ImageUploadRecordModel { StudentId=student, Comments=comments };
        var start = record.ImagePaths.Count;
        record.ImagePaths.AddRange(images.Select(image => new ImagePathEntry { Path=image.ObjectKey, Type="mistake", ImageId=image.ImageId }));
        record.Status = (int)UploadStatus.Pending;
        if (append == null) await records.AddAsync(record);
        else { record.UpdatedAt = DateTimeOffset.UtcNow; await records.UpdateAsync(record); }
        await fingerprints.AddRangeAsync(images.Select((image,i) => new ImageFingerprintModel { Id=Guid.NewGuid(), Hash=image.Sha256,
            StudentId=student, UploadRecordId=record.Id, ImageIndex=start+i, OssPath=image.ObjectKey, CreatedAt=DateTimeOffset.UtcNow }).ToList());
        await db.SaveChangesAsync(ct);
        foreach (var image in images) await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO original_upload_hold VALUES ({image.ImageId},{record.Id})",ct);
        return new() { Success=true, Record=record };
    }
}
