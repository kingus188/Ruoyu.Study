using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Ruoyu.Study.Common.StorageReferences;
using Ruoyu.Study.Mistake.Database;
using Ruoyu.Study.Mistake.Database.Entities;
using Ruoyu.Study.Mistake.Database.Repositories;
using Ruoyu.Study.Mistake.Domain.Models;

namespace Ruoyu.Study.Mistake.Service.Tests;

public sealed class LegacyReturnJournalPostgresTests
{
    private const string Hash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private static readonly string Actor = "11111111-1111-1111-1111-111111111111";
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    [Theory]
    [InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)][InlineData(6)]
    [InlineData(7)][InlineData(8)][InlineData(9)][InlineData(10)][InlineData(11)]
    public async Task EveryKnownPrefixAndEmptyUpgradeOnceConcurrentlyAsync(int version)
    {
        await using var f = await DatabaseAsync.CreateAsync(initialize: false);
        await using (var before = f.Context())
        {
            if (version > 0) await before.GetService<IMigrator>().MigrateAsync(before.Database.GetMigrations().ElementAt(version - 1));
        }
        var results = await Task.WhenAll(UpgradeAsync(), UpgradeAsync());
        Assert.Single(results.Where(r => r.Upgraded));
        Assert.All(results, r => Assert.Equal(13, r.ToVersion));
        await using var after = f.Context();
        Assert.Equal(13, (await after.Database.GetAppliedMigrationsAsync()).Count());
        Assert.Empty(await after.LegacyReturns.ToListAsync());
        Assert.False((await DatabaseInitializer.UpgradeToTargetAsync(after)).Upgraded);
        async Task<DatabaseUpgradeResult> UpgradeAsync() { await using var db = f.Context(); return await DatabaseInitializer.UpgradeToTargetAsync(db); }
    }

    [Theory]
    [InlineData("CREATE TABLE legacy_return(extra integer)")]
    [InlineData("CREATE FUNCTION guard_legacy_return() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN RETURN NEW; END'")]
    [InlineData("INSERT INTO \"__EFMigrationsHistory\" VALUES ('20261010000001_AddLegacyReturns','8.0.10')")]
    public async Task PartialUnknownOrConflictingUpgradeLeavesElevenUntouchedAsync(string mutation)
    {
        await using var f = await DatabaseAsync.CreateAsync(initialize: false);
        await using var db = f.Context();
        await db.GetService<IMigrator>().MigrateAsync(LegacyArchiveSchema.Migration);
        await f.SqlAsync(mutation);
        var before = await f.FactsAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseInitializer.UpgradeToTargetAsync(db));
        Assert.Equal(before, await f.FactsAsync());
    }

    [Theory]
    [InlineData(null)][InlineData("")][InlineData("Cause")]
    public async Task EveryStagePreservesOriginalAndExactlyOneFinalLogAsync(string? cause)
    {
        await using var f = await DatabaseAsync.CreateAsync();
        var item = await f.SeedAsync(["mistakes/A.jpg", "uploads/中.jpg", "mistakes/A.jpg"]);
        var op = await f.Journal.CreateAsync(item, Actor, "Reason", cause, 8, 2);
        var original = op.OriginalItem;
        Assert.Equal("Capturing", op.Phase);
        Assert.Equal(op.OperationId, (await f.Journal.CreateAsync(item, Actor, "Reason", cause, 8, 2)).OperationId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Journal.CreateAsync(item, Actor, "Different", cause, 8, 2));
        if (cause is null) await Assert.ThrowsAsync<InvalidOperationException>(() => f.Journal.CreateAsync(item, Actor, "Reason", "", 8, 2));
        await f.ReadyAsync(op);
        await using (var db = f.Context())
        {
            Assert.Equal(new[] { "mistakes/A.jpg", "uploads/中.jpg" }, (await db.LegacyReturnObjects.OrderBy(o => o.Position).ToListAsync()).Select(o => o.SourcePath));
            Assert.Equal(1, (await db.MistakeItems.SingleAsync()).ReviewStatus);
            Assert.Equal(2, await db.ProcessLogs.CountAsync());
            Assert.Equal(1, await db.MistakePractices.CountAsync());
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Journal.CompleteAsync(item, op.OwnerId, op.Fence, op.OperationId, op.StudentId, Guid.NewGuid(), DateTimeOffset.UtcNow, "wrong", op.PayloadDigest!));
        await f.CompleteAsync(op);
        await using var after = f.Context();
        var completed = await after.LegacyReturns.SingleAsync();
        Assert.Equal("Completed", completed.Phase); Assert.Equal(original, completed.OriginalItem);
        var m = await after.MistakeItems.SingleAsync();
        Assert.Equal(3, m.ReviewStatus); Assert.Equal(cause, m.RootCause); Assert.Equal(8, m.Grade); Assert.Equal(2, m.Subject);
        Assert.Equal(3, await after.ProcessLogs.CountAsync()); Assert.Equal(1, await after.MistakePractices.CountAsync());
        Assert.Equal(1, await after.ProcessLogs.CountAsync(l => l.Id == completed.FinalLogId));
        Assert.Equal(completed.FinalLogId, (await f.Journal.CreateAsync(item, Actor, "Reason", cause, 8, 2)).FinalLogId);
        Assert.False(await f.Journal.RenewAsync(item, op.OwnerId, op.Fence));
        await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync("BEGIN;" + LegacyReturnSchema.Down + ";COMMIT"));
    }

    [Fact]
    public async Task UnspecifiedOriginalMetadataIsFrozenForInvalidRequestsAsync()
    {
        await using var f = await DatabaseAsync.CreateAsync(); var id = await f.SeedAsync(["uploads/A.jpg"]);
        await f.SqlAsync("UPDATE mistake_item SET grade=0,subject=0,source_upload_id='legacy-upload',source_regions='[{\"sourceImagePath\":\"uploads/A.jpg\",\"legacyNote\":\"retain exactly\"}]'::jsonb");
        await using var before = f.Context();
        var originalRegions = await before.Database.SqlQueryRaw<string>("SELECT source_regions::text AS \"Value\" FROM mistake_item").SingleAsync();
        var op = await f.Journal.CreateAsync(id, Actor, null, null, -1, 99);
        using var original = JsonDocument.Parse(op.OriginalItem);
        var region = original.RootElement.GetProperty("sourceRegions")[0];
        Assert.Equal("retain exactly", region.GetProperty("legacyNote").GetString());
        Assert.False(region.TryGetProperty("boundingBox", out _));
        Assert.Equal(0, op.Grade); Assert.Equal(0, op.Subject);
        Assert.Equal(op.OperationId, (await f.Journal.CreateAsync(id, Actor, null, null, 99, -1)).OperationId);
        await f.ReadyAsync(op); await f.CompleteAsync(op);
        await using var db = f.Context(); var item = await db.MistakeItems.SingleAsync();
        Assert.Equal(0, item.Grade); Assert.Equal(0, item.Subject); Assert.Equal("legacy-upload", item.SourceUploadId);
        Assert.Equal(3, item.ReviewStatus); Assert.Equal(3, await db.ProcessLogs.CountAsync());
        Assert.Equal(originalRegions, await db.Database.SqlQueryRaw<string>("SELECT source_regions::text AS \"Value\" FROM mistake_item").SingleAsync());
    }

    [Fact]
    public async Task ByteIdentitySelectionAndSendingCannotBeReplacedAsync()
    {
        await using var f = await DatabaseAsync.CreateAsync(); var id = await f.SeedAsync(["uploads/A.jpg"]);
        var op = await f.Journal.CreateAsync(id, Actor, null, null, 0, 0);
        await f.Journal.CaptureAsync(id, op.OwnerId, op.Fence, 0, 4, Hash);
        await f.Journal.CaptureAsync(id, op.OwnerId, op.Fence, 0, 4, Hash);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Journal.CaptureAsync(id, op.OwnerId, op.Fence, 0, 5, Hash));
        await f.Journal.PrepareAsync(id, op.OwnerId, op.Fence);
        var unknown = await f.Journal.ReserveAsync(id, op.OwnerId, op.Fence, 0);
        await Assert.ThrowsAsync<DbUpdateException>(() => f.Journal.SelectAsync(id, op.OwnerId, op.Fence, unknown.AttemptId, 4, Hash));
        await f.Journal.UnknownAsync(id, op.OwnerId, op.Fence, unknown.AttemptId);
        await Assert.ThrowsAsync<DbUpdateException>(() => f.Journal.SettleAsync(id, op.OwnerId, op.Fence, unknown.AttemptId));
        var selected = await f.Journal.ReserveAsync(id, op.OwnerId, op.Fence, 0);
        await f.Journal.SettleAsync(id, op.OwnerId, op.Fence, selected.AttemptId);
        await Assert.ThrowsAsync<DbUpdateException>(() => f.Journal.SelectAsync(id, op.OwnerId, op.Fence, selected.AttemptId, 5, Hash));
        await f.Journal.SelectAsync(id, op.OwnerId, op.Fence, selected.AttemptId, 4, Hash);
        await f.SendAsync(op);
        await Assert.ThrowsAsync<DbUpdateException>(() => f.Journal.SendAsync(id, op.OwnerId, op.Fence, "{}", Hash));
        foreach (var sql in new[] { "UPDATE legacy_return SET original_item='{}'", "UPDATE legacy_return SET actor='other'", "UPDATE legacy_return SET phase='Capturing'", "UPDATE legacy_return_object SET expected_length=9", "UPDATE legacy_return_object SET selected_attempt_id=NULL", "UPDATE legacy_return_attempt SET object_key='uploads/new.jpg'", "DELETE FROM legacy_return_attempt" })
            Assert.Equal("P0001", (await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync(sql))).SqlState);
    }

    [Fact]
    public async Task ConditionalOwnerLeaseFencesStaleWritersAndRetainsEveryCandidateAsync()
    {
        await using var f = await DatabaseAsync.CreateAsync(); var id = await f.SeedAsync(["uploads/A.jpg"]);
        var old = await f.Journal.CreateAsync(id, Actor, null, null, 0, 0);
        Assert.Null(await f.Journal.AcquireAsync(id));
        Assert.True(await f.Journal.RenewAsync(id, old.OwnerId, old.Fence));
        Assert.False(await f.Journal.RenewAsync(id, Guid.NewGuid(), old.Fence));
        await f.Journal.CaptureAsync(id, old.OwnerId, old.Fence, 0, 4, Hash);
        await f.Journal.PrepareAsync(id, old.OwnerId, old.Fence);
        var candidate = await f.Journal.ReserveAsync(id, old.OwnerId, old.Fence, 0);
        Assert.True(await f.Journal.ReleaseAsync(id, old.OwnerId, old.Fence));
        var current = (await f.Journal.AcquireAsync(id))!;
        Assert.Equal(old.Fence + 1, current.Fence); Assert.NotEqual(old.OwnerId, current.OwnerId);
        foreach (var action in new Func<Task>[] {
            () => f.Journal.SettleAsync(id, old.OwnerId, old.Fence, candidate.AttemptId),
            () => f.Journal.CaptureAsync(id, old.OwnerId, old.Fence, 0, 4, Hash),
            () => f.Journal.ErrorAsync(id, old.OwnerId, old.Fence, "failed"),
            () => f.Journal.SendAsync(id, old.OwnerId, old.Fence, "{}", Hash) })
            Assert.Equal("lease_lost", (await Assert.ThrowsAsync<InvalidOperationException>(action)).Message);
        await f.Journal.UnknownAsync(id, current.OwnerId, current.Fence, candidate.AttemptId);
        await using var db = f.Context(); Assert.Equal("Unknown", (await db.LegacyReturnAttempts.SingleAsync()).Phase);
        Assert.Null((await db.LegacyReturnObjects.SingleAsync()).SelectedAttemptId);
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task AllSqlWritersAndTruncationFailBeforeChangingProtectedHistoryAsync(bool completed)
    {
        await using var f = await DatabaseAsync.CreateAsync(); var id = await f.SeedAsync(["uploads/A.jpg"]);
        var other = await f.SeedAsync(["uploads/other.jpg"]);
        var op = await f.Journal.CreateAsync(id, Actor, null, null, 0, 0);
        if (completed) { await f.ReadyAsync(op); await f.CompleteAsync(op); }
        foreach (var sql in new[] {
            $"UPDATE mistake_item SET review_status=2 WHERE id='{id}'", $"UPDATE mistake_item SET source_regions='[]' WHERE id='{id}'",
            $"UPDATE mistake_item SET student_id='other' WHERE id='{id}'", $"UPDATE mistake_item SET question_id='other' WHERE id='{id}'",
            $"DELETE FROM mistake_item WHERE id='{id}'", $"UPDATE mistake_practice SET is_correct=false WHERE mistake_item_id='{id}'",
            $"DELETE FROM mistake_practice WHERE mistake_item_id='{id}'", $"UPDATE process_log SET details='other' WHERE mistake_item_id='{id}'",
            $"DELETE FROM process_log WHERE mistake_item_id='{id}'", "TRUNCATE mistake_item CASCADE", "TRUNCATE mistake_practice",
            "TRUNCATE process_log CASCADE", "TRUNCATE reanalyze_job", "TRUNCATE legacy_return CASCADE",
            $"UPDATE mistake_practice SET mistake_item_id='{id}' WHERE mistake_item_id='{other}'",
            $"INSERT INTO reanalyze_job(id,item_id,reviewer_id,student_id,created_at) VALUES('{Guid.NewGuid()}','{id}','{Actor}','{op.StudentId}',now())",
            $"INSERT INTO process_log(id,mistake_item_id,action,created_at) VALUES('{Guid.NewGuid()}','{id}',4,now())" })
            Assert.Equal("P0001", (await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync(sql))).SqlState);
        await f.SqlAsync($"UPDATE mistake_item SET review_status=2 WHERE id='{other}'");
        await using var db = f.Context(); Assert.Equal(2, await db.MistakeItems.CountAsync()); Assert.Equal(2, await db.MistakePractices.CountAsync());
        Assert.Equal(completed ? 3 : 1, (await db.MistakeItems.SingleAsync(m => m.Id == id)).ReviewStatus);
    }

    [Fact]
    public async Task DeferredFinalizationCannotCommitOnlyReceiptOrOnlyRejectedAsync()
    {
        await using var f = await DatabaseAsync.CreateAsync(); var id = await f.SeedAsync(["uploads/A.jpg"]);
        var op = await f.Journal.CreateAsync(id, Actor, null, null, 0, 0); await f.ReadyAsync(op);
        await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync($"BEGIN; UPDATE legacy_return SET phase='Completed',confirmed_record_id='{Guid.NewGuid()}',receipt_created_at=now(),completed_at=now(),final_log_id='{Guid.NewGuid()}'; COMMIT"));
        await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync($"UPDATE mistake_item SET review_status=3 WHERE id='{id}'"));
        Assert.Equal("Sending", (await f.Journal.GetAsync(id))!.Phase);
        await f.CompleteAsync(op);
    }

    [Theory]
    [InlineData("confirm")][InlineData("delete")][InlineData("metadata")][InlineData("job")]
    public async Task ConcurrentLegacyIntentAndOldWriterHaveExactlyOneWinnerAsync(string writer)
    {
        await using var f = await DatabaseAsync.CreateAsync(); var id = await f.SeedAsync(["uploads/A.jpg"]);
        var sql = writer switch {
            "confirm" => $"UPDATE mistake_item SET review_status=2 WHERE id='{id}'",
            "delete" => $"DELETE FROM mistake_item WHERE id='{id}'",
            "metadata" => $"UPDATE mistake_item SET source_regions='[]' WHERE id='{id}'",
            _ => $"INSERT INTO reanalyze_job(id,item_id,reviewer_id,student_id,created_at) VALUES('{Guid.NewGuid()}','{id}','{Actor}','22222222-2222-2222-2222-222222222222',now())" };
        var results = await Task.WhenAll(AttemptAsync(() => f.Journal.CreateAsync(id, Actor, null, null, 0, 0)), AttemptAsync(() => f.SqlAsync(sql)));
        Assert.Equal(1, results.Count(x => x));
        async Task<bool> AttemptAsync(Func<Task> action) { try { await action(); return true; } catch (Exception e) when (e is InvalidOperationException or NpgsqlException or DbUpdateException) { return false; } }
    }

    [Fact]
    public async Task FullReferencesIncludeOriginalUnknownSelectedPayloadAndCompletedAndFailClosedAsync()
    {
        await using var f = await DatabaseAsync.CreateAsync(); var paths = new[] { "uploads/A.jpg", "uploads/a.jpg", "mistakes/中.jpg", "mistakes/😀.jpg" };
        var id = await f.SeedAsync(paths); var op = await f.Journal.CreateAsync(id, Actor, null, null, 0, 0);
        await f.Journal.CaptureAsync(id, op.OwnerId, op.Fence, 0, 4, Hash);
        for (var p = 1; p < paths.Length; p++) await f.Journal.CaptureAsync(id, op.OwnerId, op.Fence, p, 4, Hash);
        await f.Journal.PrepareAsync(id, op.OwnerId, op.Fence);
        var unknown = await f.Journal.ReserveAsync(id, op.OwnerId, op.Fence, 0); await f.Journal.UnknownAsync(id, op.OwnerId, op.Fence, unknown.AttemptId);
        for (var p = 0; p < paths.Length; p++) { var a = await f.Journal.ReserveAsync(id, op.OwnerId, op.Fence, p); await f.Journal.SettleAsync(id, op.OwnerId, op.Fence, a.AttemptId); await f.Journal.SelectAsync(id, op.OwnerId, op.Fence, a.AttemptId, 4, Hash); }
        await f.SendAsync(op); await f.CompleteAsync(op);
        var store = new StorageReferenceStore(f.Connection, new("mistake")); var meta = await store.CaptureAsync("owner", CancellationToken.None);
        var page = await store.GetPageAsync(meta.SnapshotId, 0, "owner", CancellationToken.None);
        await using var db = f.Context(); var all = paths.Concat((await db.LegacyReturnAttempts.ToListAsync()).Select(a => a.ObjectKey)).Concat(["mistakes/practice.jpg"]).ToArray();
        Assert.Equal(StorageReferenceContract.CanonicalKeys(all), page.Keys); Assert.False(meta.DeletionAuthorized);
        Assert.Equal(StorageReferenceContract.Coverage("mistake"), meta.Coverage);
        Assert.Equal(StorageReferenceContract.Digest("mistake", page.Keys), meta.Sha256);
        await f.SqlAsync("ALTER TABLE legacy_return_attempt RENAME TO hidden_attempt");
        await Assert.ThrowsAsync<PostgresException>(() => store.CaptureAsync("owner", CancellationToken.None));
        Assert.Equal(1, await db.Set<StorageReferenceSnapshot>().CountAsync());
    }

    [Fact]
    public async Task WholeDatabaseBackupRestoresJournalAllPinsOldHistoryAndGuardsAsync()
    {
        await using var f = await DatabaseAsync.CreateAsync(); var id = await f.SeedAsync(["uploads/A.jpg"]);
        var op = await f.Journal.CreateAsync(id, Actor, null, null, 0, 0); await f.ReadyAsync(op); await f.CompleteAsync(op);
        await f.SqlAsync("INSERT INTO legacy_archive(source_table,source_key,kind,payload,reason,archived_at) VALUES('old','identity','row','{}','retained',now())");
        var before = await f.FactsAsync();
        var container = Environment.GetEnvironmentVariable("MISTAKE_LEGACY_RETURN_TEST_CONTAINER") ?? throw new InvalidOperationException("Set owned PostgreSQL container for the dump/restore test.");
        var dump = await DockerAsync(["exec", container, "pg_dump", "-U", "postgres", "-Fc", f.Name]);
        await using var restored = await DatabaseAsync.CreateAsync(initialize: false);
        await DockerAsync(["exec", "-i", container, "pg_restore", "-U", "postgres", "-d", restored.Name], dump);
        await using var db = restored.Context(); Assert.False((await DatabaseInitializer.UpgradeToTargetAsync(db)).Upgraded);
        Assert.Equal(before, await restored.FactsAsync());
        var copy = (await restored.Journal.GetAsync(id))!; Assert.Equal(op.OperationId, copy.OperationId); Assert.Equal("Completed", copy.Phase);
        await Assert.ThrowsAsync<PostgresException>(() => restored.SqlAsync($"DELETE FROM mistake_item WHERE id='{id}'"));
        await Assert.ThrowsAsync<PostgresException>(() => restored.SqlAsync("TRUNCATE legacy_return CASCADE"));
    }

    [Fact]
    public async Task OriginalEfAndRepositoryWritersCannotModifyOrQueueProtectedItemsAsync()
    {
        await using var f = await DatabaseAsync.CreateAsync(); var id = await f.SeedAsync(["uploads/A.jpg"]);
        await f.SqlAsync($"UPDATE mistake_item SET source_upload_id='{Guid.NewGuid()}' WHERE id='{id}'");
        var op = await f.Journal.CreateAsync(id, Actor, null, null, 0, 0);
        await using var db = f.Context();
        var item = await db.MistakeItems.SingleAsync(); item.RootCause = "late writer";
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("P0001", ((PostgresException)failure.InnerException!).SqlState);
        db.ChangeTracker.Clear();
        foreach (var action in new Func<Task>[] {
            () => new MistakeItemRepository(db).DeleteAsync(id),
            () => new MistakeItemRepository(db).UpdateAsync(new() { Id = id }),
            () => new MistakeItemRepository(db).SetRootCauseDeferredAsync(id, "late", DateTimeOffset.UtcNow),
            () => new ProcessLogRepository(db).AddAsync(new() { MistakeItemId = id }),
            () => new ProcessLogRepository(db).RemoveByMistakeItemIdAsync(id),
            () => new MistakePracticeRepository(db).AddAsync(new() { MistakeItemId = id }),
            () => new MistakePracticeRepository(db).RemoveByMistakeItemIdAsync(id),
            () => new ReanalyzeJobRepository(db).AddAsync(new() { ItemId = id }) })
            Assert.Equal("return_in_progress", (await Assert.ThrowsAsync<InvalidOperationException>(action)).Message);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Equal("Capturing", (await f.Journal.GetAsync(id))!.Phase);
        Assert.Equal(op.OriginalItem, (await f.Journal.GetAsync(id))!.OriginalItem);
    }

    [Theory]
    [InlineData("")][InlineData("other/a.jpg")][InlineData("uploads/../a.jpg")]
    [InlineData("uploads/mistake-returns/reserved.jpg")][InlineData("mistakes/source-targets/reserved.jpg")]
    public async Task InvalidOriginalPathsNeverCommitAnyIntentAsync(string path)
    {
        await using var f = await DatabaseAsync.CreateAsync();
        Guid id;
        if (path.StartsWith("mistakes/source-targets/", StringComparison.Ordinal))
        {
            // The existing original-input guard already prevents this reserved namespace.
            await Assert.ThrowsAsync<DbUpdateException>(() => f.SeedAsync([path])); return;
        }
        id = await f.SeedAsync([path]);
        await Assert.ThrowsAsync<DbUpdateException>(() => f.Journal.CreateAsync(id, Actor, null, null, 0, 0));
        await using var db = f.Context(); Assert.Empty(await db.LegacyReturns.ToListAsync()); Assert.Empty(await db.LegacyReturnObjects.ToListAsync());
        Assert.Equal(1, (await db.MistakeItems.SingleAsync()).ReviewStatus);
    }

    [Fact]
    public async Task MissingCapturedImageConflictsAndDamagedReferenceRowFailClosedAsync()
    {
        await using var f = await DatabaseAsync.CreateAsync(); var id = await f.SeedAsync(["uploads/A.jpg", "uploads/B.jpg"]);
        var op = await f.Journal.CreateAsync(id, Actor, null, null, 0, 0);
        await f.Journal.CaptureAsync(id, op.OwnerId, op.Fence, 0, 4, Hash);
        await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync("UPDATE legacy_return SET phase='Prepared'"));
        Assert.Equal("Capturing", (await f.Journal.GetAsync(id))!.Phase);
        await f.Journal.ErrorAsync(id, op.OwnerId, op.Fence, "return_source_changed", conflict: true);
        Assert.Null(await f.Journal.AcquireAsync(id));
        await f.SqlAsync("ALTER TABLE legacy_return DISABLE TRIGGER USER; UPDATE legacy_return SET original_item='{}'");
        var store = new StorageReferenceStore(f.Connection, new("mistake"));
        await Assert.ThrowsAsync<JsonException>(() => store.CaptureAsync("owner", CancellationToken.None));
        await using var db = f.Context(); Assert.Equal(0, await db.Set<StorageReferenceSnapshot>().CountAsync());
    }

    private static async Task<byte[]> DockerAsync(string[] arguments, byte[]? input = null)
    {
        var start = new ProcessStartInfo("docker") { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = input is not null };
        foreach (var a in arguments) start.ArgumentList.Add(a);
        using var process = Process.Start(start)!; var errors = process.StandardError.ReadToEndAsync(); using var output = new MemoryStream();
        var read = process.StandardOutput.BaseStream.CopyToAsync(output);
        if (input is not null) { await process.StandardInput.BaseStream.WriteAsync(input); process.StandardInput.Close(); }
        await read; await process.WaitForExitAsync(); Assert.Equal(0, process.ExitCode); _ = await errors; return output.ToArray();
    }

    private sealed class DatabaseAsync(string admin, string name) : IAsyncDisposable
    {
        public string Name { get; } = name;
        public string Connection { get; } = new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString;
        public DbContextOptions<MistakeDbContext> Options => new DbContextOptionsBuilder<MistakeDbContext>().UseNpgsql(Connection).Options;
        public MistakeDbContext Context() => new(Options);
        public LegacyReturnJournal Journal => new(Options);
        public static async Task<DatabaseAsync> CreateAsync(bool initialize = true)
        {
            var admin = Environment.GetEnvironmentVariable("MISTAKE_LEGACY_RETURN_TEST_CONNECTION");
            if (string.IsNullOrWhiteSpace(admin)) throw Xunit.Sdk.SkipException.ForSkip("Set dedicated PostgreSQL 15 connection.");
            var name = "legacy_return_" + Guid.NewGuid().ToString("N");
            await using var connection = new NpgsqlConnection(admin); await connection.OpenAsync();
            await new NpgsqlCommand($"CREATE DATABASE {name}", connection).ExecuteNonQueryAsync();
            var f = new DatabaseAsync(admin, name);
            try { if (initialize) { await using var db = f.Context(); await DatabaseInitializer.UpgradeToTargetAsync(db); } return f; }
            catch { await f.DisposeAsync(); throw; }
        }
        public async Task<Guid> SeedAsync(string[] paths)
        {
            await using var db = Context(); var id = Guid.NewGuid(); var student = "22222222-2222-2222-2222-222222222222";
            db.MistakeItems.Add(new() { Id = id, StudentId = student, Grade = 7, Subject = 1, ReviewStatus = 1,
                SourceUploadId = "", RootCause = "old", SourceRegions = paths.Select(p => new SourceRegionEntry { SourceImagePath = p }).ToList() });
            db.ProcessLogs.Add(new() { MistakeItemId = id, Action = 1, StudentId = student, Details = "original history" });
            db.ProcessLogs.Add(new() { MistakeItemId = id, Action = 2, StudentId = student, Details = "analysis history" });
            db.MistakePractices.Add(new() { MistakeItemId = id, StudentId = student, ImagePaths = ["mistakes/practice.jpg"], PracticeDate = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(); return id;
        }
        public async Task ReadyAsync(LegacyReturnEntity op)
        {
            await using var db = Context(); var objects = await db.LegacyReturnObjects.Where(o => o.ItemId == op.ItemId).OrderBy(o => o.Position).ToListAsync();
            foreach (var obj in objects) await Journal.CaptureAsync(op.ItemId, op.OwnerId, op.Fence, obj.Position, 4, Hash);
            await Journal.PrepareAsync(op.ItemId, op.OwnerId, op.Fence);
            foreach (var obj in objects) { var a = await Journal.ReserveAsync(op.ItemId, op.OwnerId, op.Fence, obj.Position); await Journal.SettleAsync(op.ItemId, op.OwnerId, op.Fence, a.AttemptId); await Journal.SelectAsync(op.ItemId, op.OwnerId, op.Fence, a.AttemptId, 4, Hash); }
            await SendAsync(op);
        }
        public async Task SendAsync(LegacyReturnEntity op)
        {
            await using var db = Context(); var keys = await (from o in db.LegacyReturnObjects join a in db.LegacyReturnAttempts on o.SelectedAttemptId equals a.AttemptId where o.ItemId == op.ItemId orderby o.Position select a.ObjectKey).ToListAsync();
            op.Payload = JsonSerializer.Serialize(new { operationId = op.OperationId, comments = "Rejected", returnReason = op.ReturnReason, imageEntries = keys.Select(p => new { path = p, type = "mistake" }) }, Json);
            await using var connection = new NpgsqlConnection(Connection); await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT return_payload_digest(@student,@payload)", connection);
            command.Parameters.AddWithValue("student", op.StudentId); command.Parameters.AddWithValue("payload", op.Payload);
            op.PayloadDigest = (string)(await command.ExecuteScalarAsync())!;
            await Journal.SendAsync(op.ItemId, op.OwnerId, op.Fence, op.Payload, op.PayloadDigest);
        }
        public Task CompleteAsync(LegacyReturnEntity op) => Journal.CompleteAsync(op.ItemId, op.OwnerId, op.Fence, op.OperationId, op.StudentId, Guid.NewGuid(), DateTimeOffset.UtcNow, "returned-payload-v1", op.PayloadDigest!);
        public async Task SqlAsync(string sql) { await using var c = new NpgsqlConnection(Connection); await c.OpenAsync(); await new NpgsqlCommand(sql, c).ExecuteNonQueryAsync(); }
        public async Task<string> FactsAsync()
        {
            await using var c = new NpgsqlConnection(Connection); await c.OpenAsync();
            await using var tables = new NpgsqlCommand("SELECT tablename FROM pg_tables WHERE schemaname='public' ORDER BY tablename", c);
            var names = new List<string>(); await using (var reader = await tables.ExecuteReaderAsync()) { while (await reader.ReadAsync()) names.Add(reader.GetString(0)); }
            var rows = new List<string>(); foreach (var n in names) { await using var cmd = new NpgsqlCommand($"SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text,'[]') FROM \"{n}\" t", c); rows.Add(n + ":" + await cmd.ExecuteScalarAsync()); }
            return string.Join("\n", rows);
        }
        public async ValueTask DisposeAsync() { await using var c = new NpgsqlConnection(admin); await c.OpenAsync(); await new NpgsqlCommand($"DROP DATABASE {Name} WITH (FORCE)", c).ExecuteNonQueryAsync(); }
    }
}
