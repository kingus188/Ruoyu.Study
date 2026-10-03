using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Database.Repositories;

public sealed class UploadSourceSnapshotRepository : IUploadSourceSnapshotRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly StudentDbContext _context;
    private readonly IOssService _oss;
    public UploadSourceSnapshotRepository(StudentDbContext context, IOssService oss) { _context = context; _oss = oss; }

    public async Task<UploadSourceSnapshotModel?> GetAsync(Guid sourceId, Guid revision, CancellationToken cancellationToken)
    {
        await using var context = SourceObjectLocks.FreshContext(_context);
        return await ReadAsync(context, sourceId, revision, cancellationToken);
    }

    public async Task<(UploadSourceSnapshotModel Snapshot, bool Created)> AcquireAsync(Guid sourceId, Guid revision,
        string subject, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        await using var context = SourceObjectLocks.FreshContext(_context);
        var historical = await ReadAsync(context, sourceId, revision, token);
        if (historical is not null) return (historical, false);
        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, token);
        await context.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", token);
        // READ COMMITTED returns the winning current row after waiting, rather than the caller's stale tracked model.
        var source = await context.ImageUploadRecords.FromSqlInterpolated(
            $"SELECT * FROM image_upload_record WHERE id={sourceId} FOR UPDATE").SingleOrDefaultAsync(token);
        if (source is null) throw new SourceSnapshotException("source_not_found", 404);
        var replay = await ReadAsync(context, sourceId, revision, token);
        if (replay is not null) return (replay, false);
        if (source.ContentRevision != revision) throw new SourceSnapshotException("revision_conflict", 409);
        var record = ImageUploadRecordRepository.ToModel(source);
        if (record.Status != (int)UploadStatus.Processing) throw new SourceSnapshotException("source_state_conflict", 409);
        if (record.ImagePaths.Count == 0 || !record.ImagePaths.Any(entry => entry.Type == "mistake"))
            throw new SourceSnapshotException("source_content_conflict", 409);
        if (record.ImagePaths.Any(entry => !SourceObjectLocks.IsCapturable(entry.Path)))
            throw new SourceSnapshotException("unsupported_source", 422);
        await SourceObjectLocks.AcquireAsync(context, record.ImagePaths.Select(entry => entry.Path), token);
        var bytes = new Dictionary<string, (long Length, string Hash)>(StringComparer.Ordinal);
        foreach (var entry in record.ImagePaths)
        {
            if (bytes.ContainsKey(entry.Path)) continue;
            try
            {
                var download = _oss.DownloadAsync(entry.Path);
                Stream stream;
                try { stream = await download.WaitAsync(token); }
                catch (OperationCanceledException)
                {
                    // The underlying client cannot cancel DownloadAsync; dispose any eventual stream.
                    _ = download.ContinueWith(task => { if (task.Status == TaskStatus.RanToCompletion) task.Result.Dispose(); }, TaskScheduler.Default);
                    throw;
                }
                await using (stream)
                {
                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    var buffer = new byte[81920];
                    long length = 0;
                    int read;
                    while ((read = await stream.ReadAsync(buffer, token)) != 0)
                    { hash.AppendData(buffer, 0, read); length = checked(length + read); }
                    bytes.Add(entry.Path, (length, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()));
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or
                Minio.Exceptions.ObjectNotFoundException or Minio.Exceptions.AccessDeniedException)
            { throw new SourceSnapshotException("source_unavailable", 422); }
            catch (Exception) { throw new SourceSnapshotException("source_dependency_unavailable", 503); }
        }
        var acquired = await context.Database.SqlQueryRaw<DateTimeOffset>("SELECT clock_timestamp() AS \"Value\"").SingleAsync(token);
        var snapshot = new UploadSourceSnapshotModel(Guid.NewGuid(), sourceId, record.StudentId, revision, acquired, subject,
            record.ImagePaths.Select(entry => new SourceSnapshotImage(entry.Path, entry.Type, bytes[entry.Path].Length, bytes[entry.Path].Hash)).ToArray(),
            record.ImageRotations.ToArray());
        context.UploadSourceSnapshots.Add(new UploadSourceSnapshotEntity
        {
            SnapshotId = snapshot.SnapshotId, SourceUploadId = sourceId, ContentRevision = revision,
            Manifest = JsonSerializer.Serialize(snapshot, JsonOptions), ObjectKeys = bytes.Keys.ToArray(),
            AcquiredAt = acquired, AcquiredBy = subject
        });
        await context.SaveChangesAsync(token);
        // Unknown commit/HTTP response never triggers compensating deletion or a second identity.
        await transaction.CommitAsync(token);
        return (snapshot, true);
    }

    private static async Task<UploadSourceSnapshotModel?> ReadAsync(StudentDbContext context, Guid sourceId, Guid revision, CancellationToken token)
    {
        var row = await context.UploadSourceSnapshots.AsNoTracking()
            .SingleOrDefaultAsync(snapshot => snapshot.SourceUploadId == sourceId && snapshot.ContentRevision == revision, token);
        return row is null ? null : JsonSerializer.Deserialize<UploadSourceSnapshotModel>(row.Manifest, JsonOptions)
            ?? throw new InvalidOperationException("Persisted source snapshot is invalid.");
    }
}
