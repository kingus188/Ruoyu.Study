using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
namespace Ruoyu.Study.Student.Database.Repositories;

public sealed class SourceHandoffRepository(StudentDbContext database, IOssService oss) : ISourceHandoffRepository
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static bool HashValid(string? hash) => hash is not null && Regex.IsMatch(hash,"\\A[0-9a-f]{64}\\z");
    public async Task<SourceHandoffReceipt?> GetAsync(Guid source, Guid revision, CancellationToken cancellationToken)
    {
        await using var db = SourceObjectLocks.FreshContext(database);
        var row = await db.SourceHandoffReceipts.AsNoTracking().SingleOrDefaultAsync(r => r.SourceUploadId == source && r.ContentRevision == revision,cancellationToken);
        return row is null ? null : await ReceiptAsync(db,row,cancellationToken);
    }
    private static async Task<SourceHandoffReceipt> ReceiptAsync(StudentDbContext db, SourceHandoffReceiptEntity row, CancellationToken ct)
    {
        var s = await db.UploadSourceSnapshots.AsNoTracking().SingleAsync(s => s.SnapshotId == row.SnapshotId,ct);
        var snapshot = JsonSerializer.Deserialize<UploadSourceSnapshotModel>(s.Manifest,Json) ?? throw new SourceSnapshotException("handoff_receipt_unavailable",503);
        var targets = JsonSerializer.Deserialize<SourceHandoffTarget[]>(row.Targets,Json) ?? [];
        try { Validate(snapshot,new(row.SnapshotId,row.GroupsDigest,targets)); }
        catch (SourceSnapshotException) { throw new SourceSnapshotException("handoff_receipt_unavailable",503); }
        var canonical = SourceHandoffCanonical.Payload(row.SourceUploadId,row.ContentRevision,row.SnapshotId,row.StudentId,row.GroupsDigest,targets);
        if (row.ReceiptId == Guid.Empty || row.SourceUploadId != snapshot.SourceUploadId || row.ContentRevision != snapshot.ContentRevision
            || row.StudentId != snapshot.StudentId || row.OperationId != $"mistake-handoff:{row.SnapshotId:D}"
            || row.PayloadCanonical != canonical || row.PayloadDigest != SourceHandoffCanonical.Hash(canonical)
            || row.CommittedAt.Offset != TimeSpan.Zero || row.CommittedAt.Year < 1970 || row.RemainingImageCount != snapshot.Images.Count(i=>i.Type!="mistake")
            || row.RecordDeleted != (row.RemainingImageCount == 0) || (row.RecordDeleted ? row.ResultingContentRevision.HasValue : row.ResultingContentRevision is null || row.ResultingContentRevision == Guid.Empty || row.ResultingContentRevision == row.ContentRevision)
            || !row.TargetKeys.SequenceEqual(targets.OrderBy(t => t.SourcePath,StringComparer.Ordinal).Select(t => t.TargetKey)))
            throw new SourceSnapshotException("handoff_receipt_unavailable",503);
        return new(row.ReceiptId,row.OperationId,row.SourceUploadId,row.ContentRevision,row.SnapshotId,row.StudentId,row.GroupsDigest,
            row.PayloadDigest,SourceHandoffCanonical.Version,row.CommittedAt,row.RecordDeleted,row.RemainingImageCount,row.ResultingContentRevision);
    }
    private static void Validate(UploadSourceSnapshotModel snapshot, SourceHandoffRequest request)
    {
        if (request.SnapshotId != snapshot.SnapshotId || !HashValid(request.GroupsDigest) || request.Targets is null)
            throw new SourceSnapshotException("handoff_payload_conflict",409);
        var images = snapshot.Images.Where(i => i.Type == "mistake").DistinctBy(i => i.Path,StringComparer.Ordinal).ToArray();
        if (images.Length == 0 || request.Targets.Count != images.Length || request.Targets.Select(t => t.SourcePath).Distinct(StringComparer.Ordinal).Count() != images.Length)
            throw new SourceSnapshotException("handoff_targets_conflict",409);
        foreach (var t in request.Targets)
        {
            var image = images.SingleOrDefault(i => i.Path == t.SourcePath);
            var pieces = t.TargetKey?.Split('/') ?? [];
            if (image is null || image.Length != t.Length || image.Sha256 != t.Sha256 || t.Length < 0 || !HashValid(t.Sha256)
                || pieces.Length != 6 || pieces[0] != "mistakes" || pieces[1] != "source-targets"
                || pieces[2] != snapshot.SourceUploadId.ToString("D") || pieces[3] != snapshot.ContentRevision.ToString("D")
                || !Guid.TryParseExact(pieces[4],"D",out var attempt) || attempt == Guid.Empty || pieces[4] != attempt.ToString("D") || pieces[5] != "original")
                throw new SourceSnapshotException("handoff_targets_conflict",409);
        }
    }
    public async Task<(SourceHandoffReceipt Receipt, bool Created)> ConsumeAsync(Guid source, Guid revision,
        SourceHandoffRequest request, bool enabled, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var ct = deadline.Token;
        await using var db = SourceObjectLocks.FreshContext(database);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='5s'",ct);
        // A snapshot lock serializes same-condition calls even after the current record was deleted.
        var snapshotRow = await db.UploadSourceSnapshots.FromSqlInterpolated($"SELECT * FROM upload_source_snapshot WHERE source_upload_id={source} AND content_revision={revision} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct)
            ?? throw new SourceSnapshotException("snapshot_not_found",404);
        var snapshot = JsonSerializer.Deserialize<UploadSourceSnapshotModel>(snapshotRow.Manifest,Json) ?? throw new SourceSnapshotException("handoff_receipt_unavailable",503);
        Validate(snapshot,request);
        var canonical = SourceHandoffCanonical.Payload(source,revision,snapshot.SnapshotId,snapshot.StudentId,request.GroupsDigest,request.Targets);
        var existing = await db.SourceHandoffReceipts.AsNoTracking().SingleOrDefaultAsync(r => r.SnapshotId == snapshot.SnapshotId,ct);
        if (existing is not null)
        {
            if (canonical != existing.PayloadCanonical) throw new SourceSnapshotException("handoff_payload_conflict",409);
            return (await ReceiptAsync(db,existing,ct),false);
        }
        if (!enabled) throw new SourceSnapshotException("handoff_disabled",503);
        var entity = await db.ImageUploadRecords.FromSqlInterpolated($"SELECT * FROM image_upload_record WHERE id={source} FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new SourceSnapshotException("source_not_found",404);
        var current = ImageUploadRecordRepository.ToModel(entity);
        if (entity.ContentRevision != revision || entity.StudentId != snapshot.StudentId
            || !current.ImagePaths.Select(i => (i.Path,i.Type)).SequenceEqual(snapshot.Images.Select(i => (i.Path,i.Type)))
            || !current.ImageRotations.SequenceEqual(snapshot.ImageRotations)) throw new SourceSnapshotException("revision_conflict",409);
        await SourceObjectLocks.AcquireAsync(db,snapshot.Images.Select(i => i.Path).Concat(request.Targets.Select(t => t.TargetKey)),ct);
        foreach (var target in request.Targets.OrderBy(t => t.SourcePath,StringComparer.Ordinal))
        {
            var download = oss.DownloadAsync(target.TargetKey);
            Stream stream;
            try { stream = await download.WaitAsync(ct); }
            catch (OperationCanceledException) { _ = download.ContinueWith(t => { if(t.Status == TaskStatus.RanToCompletion)t.Result.Dispose(); },TaskScheduler.Default); throw; }
            await using (stream)
            {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); var buffer = new byte[81920]; long length = 0; int n;
                while ((n = await stream.ReadAsync(buffer,ct)) != 0) { hash.AppendData(buffer,0,n); length = checked(length+n); }
                if (length != target.Length || Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant() != target.Sha256)
                    throw new SourceSnapshotException("handoff_target_unavailable",503);
            }
        }
        var remaining = current.ImagePaths.Where(i => i.Type != "mistake").ToArray();
        var now = await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct);
        var row = new SourceHandoffReceiptEntity { ReceiptId=Guid.NewGuid(),SnapshotId=snapshot.SnapshotId,SourceUploadId=source,
            ContentRevision=revision,OperationId=$"mistake-handoff:{snapshot.SnapshotId:D}",StudentId=snapshot.StudentId,GroupsDigest=request.GroupsDigest,
            PayloadCanonical=canonical,PayloadDigest=SourceHandoffCanonical.Hash(canonical),Targets=JsonSerializer.Serialize(request.Targets.OrderBy(t=>t.SourcePath,StringComparer.Ordinal),Json),
            TargetKeys=request.Targets.OrderBy(t=>t.SourcePath,StringComparer.Ordinal).Select(t=>t.TargetKey).ToArray(),CommittedAt=now,
            RecordDeleted=remaining.Length==0,RemainingImageCount=remaining.Length };
        db.SourceHandoffReceipts.Add(row); await db.SaveChangesAsync(ct);
        if (remaining.Length == 0)
        {
            db.UploadRecordRemovalTombstones.Add(new() { RecordId=source,RemovedAt=now,RemovedImageCount=current.ImagePaths.Count });
            db.ImageUploadRecords.Remove(entity); await db.SaveChangesAsync(ct);
        }
        else
        {
            entity.ImagePaths=JsonSerializer.Serialize(remaining,Json); entity.Version++;
            await db.SaveChangesAsync(ct); row.ResultingContentRevision=entity.ContentRevision; await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return (await ReceiptAsync(db,row,ct),true);
    }
}
