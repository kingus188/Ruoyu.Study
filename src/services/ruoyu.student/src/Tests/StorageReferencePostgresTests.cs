using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ruoyu.Study.Common.StorageReferences;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class StorageReferencePostgresTests
{
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(499)] [InlineData(500)] [InlineData(501)] [InlineData(1001)]
    public async Task Capture_PagesAreImmutableAcrossWritersAndInstancesAsync(int count)
    {
        await using var fixture = await SourceSnapshotFixture.CreateAsync();
        await fixture.SqlAsync("""
            INSERT INTO image_upload_record(id,student_id,status,image_paths,image_rotations,created_at,version)
            SELECT gen_random_uuid(),'reference-test',1,json_build_array('uploads/'||lpad(n::text,6,'0')||'.jpg')::text,'[]',now(),0
            FROM generate_series(1,@count) n
            """, new NpgsqlParameter("count", count));
        var store = new StorageReferenceStore(fixture.Connection, new("student"));
        var snapshot = await store.CaptureAsync("audit-a", CancellationToken.None);
        Assert.False(snapshot.DeletionAuthorized);
        Assert.Equal(count, snapshot.EntryCount);
        Assert.Equal(Math.Max(1, (count + 499) / 500), snapshot.PageCount);
        await fixture.SqlAsync("DELETE FROM image_upload_record");
        await fixture.SeedAsync(["uploads/after-capture.jpg"]);
        var keys = new List<string>();
        for (var page = 0; page < snapshot.PageCount; page++)
        {
            var restarted = new StorageReferenceStore(fixture.Connection, new("student"));
            var result = await restarted.GetPageAsync(snapshot.SnapshotId, page, "audit-a", CancellationToken.None);
            Assert.Equal(page == snapshot.PageCount - 1, result.IsLast);
            keys.AddRange(result.Keys);
        }
        Assert.Equal(count, keys.Count);
        Assert.Equal(snapshot.Sha256, StorageReferenceContract.Digest("student", keys));
        Assert.DoesNotContain("uploads/after-capture.jpg", keys);
        await Assert.ThrowsAsync<PostgresException>(() => fixture.SqlAsync("UPDATE storage_reference_snapshot SET requester='changed'"));
        await Assert.ThrowsAsync<PostgresException>(() => fixture.SqlAsync("DELETE FROM storage_reference_snapshot"));
        await Assert.ThrowsAsync<PostgresException>(() => fixture.SqlAsync("TRUNCATE storage_reference_snapshot"));
    }

    [Fact]
    public async Task Capture_ProtectsCaseUnicodeAndDetachedFingerprintAsync()
    {
        await using var fixture = await SourceSnapshotFixture.CreateAsync();
        var record = await fixture.SeedAsync(["uploads/A.jpg", "uploads/a.jpg", "uploads/中.jpg", "uploads/😀.jpg", "uploads/\uE000.jpg"]);
        await fixture.SqlAsync("UPDATE image_fingerprint SET upload_record_id=NULL,oss_path='uploads/historical.jpg'");
        var store = new StorageReferenceStore(fixture.Connection, new("student"));
        var snapshot = await store.CaptureAsync("audit", CancellationToken.None);
        var page = await store.GetPageAsync(snapshot.SnapshotId, 0, "audit", CancellationToken.None);
        Assert.Equal(new[] { "uploads/A.jpg", "uploads/a.jpg", "uploads/historical.jpg", "uploads/中.jpg", "uploads/\uE000.jpg", "uploads/😀.jpg" }, page.Keys);
        Assert.NotEqual(Guid.Empty, record.Id);
    }

    [Fact]
    public async Task Page_RejectsOwnerMissingBoundsAndInvalidDataAsync()
    {
        await using var fixture = await SourceSnapshotFixture.CreateAsync();
        var store = new StorageReferenceStore(fixture.Connection, new("student"));
        var snapshot = await store.CaptureAsync("audit", CancellationToken.None);
        Assert.Equal(403, (await Assert.ThrowsAsync<StorageReferenceException>(() => store.GetPageAsync(snapshot.SnapshotId, 0, "other", CancellationToken.None))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<StorageReferenceException>(() => store.GetPageAsync(Guid.NewGuid(), 0, "audit", CancellationToken.None))).StatusCode);
        Assert.Equal(400, (await Assert.ThrowsAsync<StorageReferenceException>(() => store.GetPageAsync(snapshot.SnapshotId, 1, "audit", CancellationToken.None))).StatusCode);
        var bad = Guid.NewGuid();
        await fixture.SqlAsync("""
            INSERT INTO storage_reference_snapshot(snapshot_id,requester,provider,version,created_at,expires_at,coverage,keys,entry_count,sha256)
            SELECT @id,requester,provider,version,created_at,expires_at,coverage,'["uploads/a","uploads/a"]'::jsonb,2,sha256
            FROM storage_reference_snapshot WHERE snapshot_id=@source
            """, new NpgsqlParameter("id", bad), new NpgsqlParameter("source", snapshot.SnapshotId));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetPageAsync(bad, 0, "audit", CancellationToken.None));
        var expired = Guid.NewGuid();
        await fixture.SqlAsync("""
            INSERT INTO storage_reference_snapshot(snapshot_id,requester,provider,version,created_at,expires_at,coverage,keys,entry_count,sha256)
            SELECT @id,requester,provider,version,created_at-interval '11 minutes',expires_at-interval '11 minutes',coverage,keys,entry_count,sha256
            FROM storage_reference_snapshot WHERE snapshot_id=@source
            """, new NpgsqlParameter("id", expired), new NpgsqlParameter("source", snapshot.SnapshotId));
        Assert.Equal(410, (await Assert.ThrowsAsync<StorageReferenceException>(() => store.GetPageAsync(expired, 0, "audit", CancellationToken.None))).StatusCode);
        await fixture.SqlAsync("DELETE FROM storage_reference_snapshot WHERE snapshot_id=@id", new NpgsqlParameter("id", expired));
    }

    [Fact]
    public async Task Capture_CancelledRequestLeavesNoSnapshotAsync()
    {
        await using var fixture = await SourceSnapshotFixture.CreateAsync();
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        var store = new StorageReferenceStore(fixture.Connection, new("student"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.CaptureAsync("audit", cancelled.Token));
        Assert.Equal(0L, await fixture.ScalarAsync<long>("SELECT count(*) FROM storage_reference_snapshot"));
    }
    [Theory]
    [InlineData("ALTER TABLE storage_reference_snapshot ALTER COLUMN requester SET DEFAULT 'unexpected'")]
    [InlineData("DROP INDEX \"IX_storage_reference_snapshot_expiry\"")]
    [InlineData("ALTER TABLE storage_reference_snapshot DROP CONSTRAINT \"PK_storage_reference_snapshot\"")]
    [InlineData("ALTER TABLE storage_reference_snapshot ENABLE ROW LEVEL SECURITY")]
    [InlineData("ALTER TABLE storage_reference_snapshot DISABLE TRIGGER trg_reference_snapshot")]
    public async Task ExistingSchema_RejectsIncompatibleCatalogBeforeRepairAsync(string mutation)
    {
        await using var fixture = await SourceSnapshotFixture.CreateAsync();
        await using var connection = new NpgsqlConnection(fixture.Connection);
        await StorageReferenceSchema.VerifyExistingAsync(connection, CancellationToken.None);
        await fixture.SqlAsync(mutation);
        await Assert.ThrowsAsync<InvalidOperationException>(() => StorageReferenceSchema.VerifyExistingAsync(connection, CancellationToken.None));
    }

}
