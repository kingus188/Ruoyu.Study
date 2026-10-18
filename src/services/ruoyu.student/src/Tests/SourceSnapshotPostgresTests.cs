using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Npgsql;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Host.Services;
using Ruoyu.Study.Student.Host.Services.ImageUpload;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class SourceSnapshotPostgresTests
{
    [Fact]
    public async Task RealHttpsConditionalAcquireReplaysFullManifestAcrossRestartAndDisableAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync();
        var paths = new[] { "uploads/Legacy/猫😀.jpg", "mistakes/Shared.jpg", "uploads/Legacy/猫😀.jpg",
            "uploads/legacy/猫😀.jpg", "uploads/CURRENT.jpg", "uploads/current.jpg", "uploads/café.jpg", "uploads/cafe\u0301.jpg" };
        var expected = paths.Distinct(StringComparer.Ordinal).Select((key, index) => (key, bytes: Enumerable.Range(0, 4097 + index).Select(value => (byte)(value + index)).ToArray()))
            .ToDictionary(item => item.key, item => item.bytes, StringComparer.Ordinal);
        var record = await f.SeedAsync(paths, types: ["mistake", "homework", "custom\0type", "mistake", "mistake", "mistake", "mistake", "mistake"], rotations: [90, -90], bytes: expected);
        await f.StartAsync();
        using var acquire = await f.SendAsync(HttpMethod.Put, f.Route(record));
        Assert.Equal(HttpStatusCode.Created, acquire.StatusCode);
        var json = await acquire.Content.ReadAsStringAsync();
        var manifest = JsonSerializer.Deserialize<UploadSourceSnapshotModel>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.NotEqual(Guid.Empty, manifest.SnapshotId); Assert.Equal(record.Id, manifest.SourceUploadId);
        Assert.Equal(record.StudentId, manifest.StudentId); Assert.Equal(record.ContentRevision, manifest.ContentRevision);
        Assert.Equal("ruoyu.mistake", manifest.AcquiredBy); Assert.Equal(paths, manifest.Images.Select(image => image.Path));
        Assert.Equal(record.ImagePaths.Select(image => image.Type), manifest.Images.Select(image => image.Type));
        Assert.Equal(record.ImageRotations, manifest.ImageRotations);
        foreach (var image in manifest.Images)
        {
            await using var stream = await f.Files.DownloadAsync(image.Path); using var copy = new MemoryStream(); await stream.CopyToAsync(copy);
            Assert.Equal(expected[image.Path], copy.ToArray());
            Assert.Equal(expected[image.Path].LongLength, image.Length);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(expected[image.Path])).ToLowerInvariant(), image.Sha256);
        }
        Assert.Equal(expected.Count, f.Downloads.Count);
        using var replay = await f.SendAsync(HttpMethod.Put, f.Route(record)); Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(json, await replay.Content.ReadAsStringAsync()); Assert.Equal(expected.Count, f.Downloads.Count);
        await f.SqlAsync($"UPDATE image_upload_record SET status=1,comments='metadata reset',content_revision=gen_random_uuid() WHERE id='{record.Id}'");
        await f.StartAsync(enabled: false);
        using var read = await f.SendAsync(HttpMethod.Get, f.Route(record)); Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(json, await read.Content.ReadAsStringAsync());
        foreach (var image in expected)
            Assert.Equal(image.Value, await File.ReadAllBytesAsync(f.Files.GetFilePath(image.Key)));
        using var disabled = await f.SendAsync(HttpMethod.Put, f.Route(record)); Assert.Equal(HttpStatusCode.ServiceUnavailable, disabled.StatusCode);
        using var frozen = await f.Client!.DeleteAsync($"/api/students/student-a/uploads/{record.Id}");
        Assert.Equal(HttpStatusCode.Conflict, frozen.StatusCode); Assert.Contains("source_frozen", await frozen.Content.ReadAsStringAsync());
        Assert.Empty(f.Deletes); Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_source_snapshot"));
    }

    [Theory]
    [InlineData("missing", 404, "source_not_found")]
    [InlineData("stale", 409, "revision_conflict")]
    [InlineData("pending", 409, "source_state_conflict")]
    [InlineData("returned", 409, "source_state_conflict")]
    [InlineData("empty", 409, "source_content_conflict")]
    [InlineData("nomistake", 409, "source_content_conflict")]
    [InlineData("missingobject", 422, "source_unavailable")]
    [InlineData("readfailure", 503, "source_dependency_unavailable")]
    [InlineData("staging", 422, "unsupported_source")]
    [InlineData("homework", 422, "unsupported_source")]
    [InlineData("thumbnail", 422, "unsupported_source")]
    [InlineData("thumbnail-suffix", 422, "unsupported_source")]
    [InlineData("othernamespace", 422, "unsupported_source")]
    [InlineData("nulkey", 422, "unsupported_source")]
    [InlineData("traversal", 422, "unsupported_source")]
    public async Task PreconditionsAndAnyUnavailableImageProduceNoPartialCaptureAsync(string variant, int status, string kind)
    {
        await using var f = await SourceSnapshotFixture.CreateAsync();
        var key = variant switch
        { "staging" => "uploads/staging/x.jpg", "homework" => "uploads/homework/x.jpg", "thumbnail" => "uploads/thumbnails/x.jpg",
            "thumbnail-suffix" => "uploads/x_small.jpg", "othernamespace" => "homework/x.jpg", "nulkey" => "uploads/x\0.jpg", "traversal" => "uploads/a/../x.jpg", _ => "uploads/Other.jpg" };
        var record = await f.SeedAsync(variant == "empty" ? [] : ["uploads/First.jpg", key],
            status: variant == "pending" ? 1 : variant == "returned" ? 5 : 2, types: variant == "nomistake" ? ["homework", "homework"] : null);
        if (variant == "missing") record.Id = Guid.NewGuid();
        if (variant == "stale") record.ContentRevision = Guid.NewGuid();
        if (variant == "missingobject") await f.Files.DeleteAsync(key);
        if (variant == "readfailure") f.BeforeDownload = path => path == key ? Task.FromException(new IOException("Injected transport failure.")) : Task.CompletedTask;
        await f.StartAsync(); using var response = await f.SendAsync(HttpMethod.Put, f.Route(record));
        Assert.Equal(status, (int)response.StatusCode); Assert.Contains(kind, await response.Content.ReadAsStringAsync());
        Assert.Equal(0L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_source_snapshot")); Assert.Empty(f.Deletes);
        using var notAcquired = await f.SendAsync(HttpMethod.Get, f.Route(record)); Assert.Equal(HttpStatusCode.NotFound, notAcquired.StatusCode);
    }

    [Fact]
    public async Task TwoIndependentCapturesHaveOneIdentityAndOneHashPassAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync();
        var entered = Gate(); var release = Gate(); f.BeforeDownload = async _ => { entered.TrySetResult(); await release.Task; };
        await using var a = f.Context(); await using var b = f.Context();
        var first = f.Snapshots(a).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = f.Snapshots(b).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default);
        Assert.False(second.IsCompleted); release.SetResult();
        var results = await Task.WhenAll(first, second); Assert.Single(results.Where(result => result.Created));
        Assert.Equal(results[0].Snapshot.SnapshotId, results[1].Snapshot.SnapshotId); Assert.Single(f.Downloads);
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_source_snapshot"));
    }

    [Fact]
    public async Task CaptureWinsAgainstOldEfContentWriterAndDeletesWithoutLeakingTrackedChangesAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync();
        await using var writer = f.Context(); var repository = new ImageUploadRecordRepository(writer);
        var stale = (await repository.GetByIdAsync(record.Id))!; stale.ImagePaths[0].Type = "homework"; await repository.UpdateAsync(stale);
        var entered = Gate(); var release = Gate(); f.BeforeDownload = async _ => { entered.SetResult(); await release.Task; };
        await using var capture = f.Context(); var acquire = f.Snapshots(capture).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10)); var edit = writer.SaveChangesAsync(); Assert.False(edit.IsCompleted);
        release.SetResult(); await acquire; await Assert.ThrowsAsync<SourceFrozenException>(() => edit); Assert.Empty(writer.ChangeTracker.Entries());
        var error = await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync($"DELETE FROM image_upload_record WHERE id='{record.Id}'")); Assert.Equal("source_frozen", error.MessageText);
        await using var fresh = f.Context(); var current = (await new ImageUploadRecordRepository(fresh).GetByIdAsync(record.Id))!;
        Assert.Equal(record.ContentRevision, current.ContentRevision); Assert.Equal("mistake", Assert.Single(current.ImagePaths).Type); Assert.Empty(f.Deletes);
    }

    [Fact]
    public async Task ContentWriterWinsSoStaleCaptureHasNoPinsAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync();
        await using var editor = f.Context(); var repository = new ImageUploadRecordRepository(editor);
        var current = (await repository.GetByIdAsync(record.Id))!; current.ImageRotations = [90]; await repository.UpdateAsync(current); await editor.SaveChangesAsync();
        await using var capture = f.Context(); var error = await Assert.ThrowsAsync<SourceSnapshotException>(() => f.Snapshots(capture).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default));
        Assert.Equal("revision_conflict", error.ErrorKind); Assert.Empty(f.Downloads); Assert.Equal(0L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_source_snapshot"));
    }

    [Theory]
    [InlineData("delete")]
    [InlineData("admin-delete")]
    [InlineData("remove-one")]
    [InlineData("remove-many")]
    [InlineData("admin-remove")]
    [InlineData("processed-part")]
    [InlineData("processed-all")]
    [InlineData("after-review")]
    [InlineData("admin-review")]
    [InlineData("rotate")]
    [InlineData("append")]
    public async Task EveryStudentMutationRefusesFrozenSourcesAndPreservesFingerprintsTombstoneAndBytesAsync(string operation)
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync(["uploads/A.jpg", "uploads/B.jpg"]);
        await using var context = f.Context(); await f.Snapshots(context).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default);
        await f.SqlAsync($"UPDATE image_upload_record SET status=5 WHERE id='{record.Id}'"); var service = f.Domain(context);
        await Assert.ThrowsAsync<SourceFrozenException>(() => operation switch
        {
            "delete" => service.DeleteUploadRecordAsync(record.Id, "student-a"),
            "admin-delete" => service.AdminDeleteUploadRecordAsync(record.Id),
            "remove-one" => service.RemoveImageFromRecordAsync(record.Id, "student-a", 0),
            "remove-many" => service.RemoveImagesFromRecordAsync(record.Id, "student-a", ["uploads/A.jpg"]),
            "admin-remove" => service.AdminRemoveImagesFromRecordAsync(record.Id, ["uploads/A.jpg", "uploads/B.jpg"]),
            "processed-part" => service.RemoveProcessedImagesAsync(record.Id, ["uploads/A.jpg"]),
            "processed-all" => service.RemoveProcessedImagesAsync(record.Id, ["uploads/A.jpg", "uploads/B.jpg"]),
            "after-review" => service.DeleteUploadRecordAfterReviewAsync(record.Id, "student-a"),
            "admin-review" => service.AdminCompleteUploadReviewAsync(record.Id),
            "rotate" => service.RotateUploadImageAsync(record.Id, "student-a", 0, 90),
            "append" => service.AppendImagesToRecordAsync(record.Id, "student-a", ["uploads/staging/new.jpg"]),
            _ => throw new InvalidOperationException()
        });
        Assert.Empty(f.Deletes); Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM image_fingerprint"));
        Assert.Equal(0L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_record_removal_tombstone"));
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM image_upload_record"));
        Assert.True(await f.Files.ObjectExistsAsync("uploads/A.jpg")); Assert.True(await f.Files.ObjectExistsAsync("uploads/B.jpg"));
    }

    [Fact]
    public async Task CaptureDuringDeleteSaveMakesTombstoneTransactionRollbackAndClearsTrackerAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync();
        await using var delete = f.Context(); await using var capture = f.Context();
        var unit = new Mock<IUnitOfWork>(); unit.Setup(unit => unit.DiscardChanges()).Callback(delete.ChangeTracker.Clear);
        unit.Setup(unit => unit.SaveChangesAsync()).Returns(async () =>
        { await f.Snapshots(capture).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default); return await delete.SaveChangesAsync(); });
        await Assert.ThrowsAsync<SourceFrozenException>(() => f.Domain(delete, unit.Object).RemoveProcessedImagesAsync(record.Id, [record.ImagePaths[0].Path]));
        Assert.Empty(delete.ChangeTracker.Entries()); Assert.Equal(0L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_record_removal_tombstone"));
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM image_fingerprint WHERE upload_record_id IS NOT NULL")); Assert.Empty(f.Deletes);
    }

    [Fact]
    public async Task DelayedPostCommitDeleteRetainsOtherCurrentSourceAndCapturedExactKeyAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var source = await f.SeedAsync(["uploads/Shared.jpg"]);
        var other = await f.SeedAsync(["uploads/Shared.jpg"], status: 5);
        var committed = Gate(); var release = Gate(); await using var deletion = f.Context();
        var unit = new Mock<IUnitOfWork>(); unit.Setup(unit => unit.DiscardChanges()).Callback(deletion.ChangeTracker.Clear);
        unit.Setup(unit => unit.SaveChangesAsync()).Returns(async () => { var result = await deletion.SaveChangesAsync(); committed.SetResult(); await release.Task; return result; });
        var task = f.Domain(deletion, unit.Object).AdminDeleteUploadRecordAsync(other.Id);
        await committed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await using var capture = f.Context(); var result = await f.Snapshots(capture).AcquireAsync(source.Id, source.ContentRevision, "ruoyu.mistake", default);
        release.SetResult(); Assert.True(await task); Assert.NotEqual(Guid.Empty, result.Snapshot.SnapshotId);
        Assert.Empty(f.Deletes); Assert.True(await f.Files.ObjectExistsAsync("uploads/Shared.jpg"));
        // Uncaptured current refs are protected too, and case-sensitive keys do not alias.
        var uncaptured = await f.SeedAsync(["uploads/current.jpg"], status: 5);
        var lowerBytes = System.Text.Encoding.UTF8.GetBytes("Full source bytes for uploads/current.jpg");
        Assert.Equal(lowerBytes, await File.ReadAllBytesAsync(f.Files.GetFilePath("uploads/current.jpg")));
        Assert.False(await f.Protection(capture).DeleteIfUnreferencedAsync("uploads/current.jpg", f.Oss.Object));
        await f.SeedAsync(["uploads/CURRENT.jpg"], status: 5);
        Assert.Equal(System.Text.Encoding.UTF8.GetBytes("Full source bytes for uploads/CURRENT.jpg"),
            await File.ReadAllBytesAsync(f.Files.GetFilePath("uploads/CURRENT.jpg")));
        Assert.Equal(lowerBytes, await File.ReadAllBytesAsync(f.Files.GetFilePath("uploads/current.jpg")));
        await f.SqlAsync("DELETE FROM image_upload_record WHERE image_paths LIKE '%uploads/CURRENT.jpg%'");
        Assert.True(await f.Protection(capture).DeleteIfUnreferencedAsync("uploads/CURRENT.jpg", f.Oss.Object));
        Assert.False(await f.Files.ObjectExistsAsync("uploads/CURRENT.jpg"));
        await Assert.ThrowsAsync<FileNotFoundException>(() => f.Files.DownloadAsync("uploads/CURRENT.jpg"));
        Assert.True(await f.Files.ObjectExistsAsync(uncaptured.ImagePaths[0].Path));
        Assert.Equal(lowerBytes, await File.ReadAllBytesAsync(f.Files.GetFilePath(uncaptured.ImagePaths[0].Path)));
    }

    [Fact]
    public async Task DeleteLockSpansActualExternalDeleteAndReturnedPublicationWaitsThenFailsClosedAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync(status: 5);
        await f.SqlAsync($"DELETE FROM image_upload_record WHERE id='{record.Id}'");
        var entered = Gate(); var release = Gate(); f.BeforeDelete = async _ => { entered.SetResult(); await release.Task; };
        await using var context = f.Context(); var deletion = f.Protection(context).DeleteIfUnreferencedAsync(record.ImagePaths[0].Path, f.Oss.Object);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await using var returnedContext = f.Context();
        var returned = f.Domain(returnedContext).CreateReturnedRecordAsync("student-a", record.ImagePaths, "return", operationId: "return-locked");
        Assert.False(returned.IsCompleted); Assert.Empty(f.Downloads); release.SetResult(); Assert.True(await deletion);
        Assert.Equal(ReturnedRecordOperationOutcome.Failed, (await returned).Outcome);
        Assert.Equal(0L, await f.ScalarAsync<long>("SELECT count(*) FROM returned_record_operation")); Assert.Empty(returnedContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task CancellationAndLostCommitResponsePreserveObjectsAndFreshReadConfirmsSingleIdentityAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync();
        var entered = Gate(); var release = Gate(); f.BeforeDownload = async _ => { entered.TrySetResult(); await release.Task; };
        await using var context = f.Context(); using var cancel = new CancellationTokenSource();
        var pending = f.Snapshots(context).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", cancel.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10)); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending); release.SetResult(); f.BeforeDownload = null;
        Assert.Equal(0L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_source_snapshot")); Assert.Empty(context.ChangeTracker.Entries());
        await f.StartAsync(); f.Commit.LoseCommitResponse = true;
        using var unknown = await f.SendAsync(HttpMethod.Put, f.Route(record)); Assert.Equal(HttpStatusCode.ServiceUnavailable, unknown.StatusCode);
        using var read = await f.SendAsync(HttpMethod.Get, f.Route(record)); Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var json = await read.Content.ReadAsStringAsync();
        using var replay = await f.SendAsync(HttpMethod.Put, f.Route(record)); Assert.Equal(HttpStatusCode.OK, replay.StatusCode); Assert.Equal(json, await replay.Content.ReadAsStringAsync());
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_source_snapshot")); Assert.Empty(f.Deletes);
        Assert.True(await f.Files.ObjectExistsAsync(record.ImagePaths[0].Path));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public async Task CleanupSkipsWholeFrozenBatchAndContinuesUnfrozenRowsAfterStatusResetAsync(int status)
    {
        await using var f = await SourceSnapshotFixture.CreateAsync();
        await using var context = f.Context();
        for (var index = 0; index < 3; index++)
        { var record = await f.SeedAsync([$"uploads/frozen-{index}.jpg"]); await f.Snapshots(context).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default); }
        await f.SqlAsync($"UPDATE image_upload_record SET status={status}");
        var unFrozen = await f.SeedAsync(["uploads/expired.jpg"], status); await f.StartAsync(enabled: false);
        var services = new ServiceCollection(); services.AddLogging();
        services.AddDbContext<StudentDbContext>(options => options.UseNpgsql(f.Connection));
        services.AddScoped<IImageUploadRecordRepository, ImageUploadRecordRepository>(); services.AddScoped<IImageFingerprintRepository, ImageFingerprintRepository>();
        services.AddScoped<IUploadRecordRemovalTombstoneRepository, UploadRecordRemovalTombstoneRepository>(); services.AddScoped<IReturnedRecordOperationRepository, ReturnedRecordOperationRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>(); services.AddScoped<ISourceObjectProtection, SourceObjectProtection>(); services.AddScoped<ImageUploadDomainService>();
        services.AddSingleton(f.Oss.Object); services.AddSingleton<IUploadAnalysisQueue, UploadAnalysisQueue>();
        services.Configure<FingerprintCleanupOptions>(options => options.BatchSize = 2);
        await using var provider = services.BuildServiceProvider();
        var worker = new FingerprintCleanupWorker(provider, Options.Create(new FingerprintCleanupOptions()), NullLogger<FingerprintCleanupWorker>.Instance);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await (Task)typeof(FingerprintCleanupWorker).GetMethod("CleanupAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(worker, [timeout.Token])!;
        Assert.Equal(3L, await f.ScalarAsync<long>("SELECT count(*) FROM image_upload_record"));
        Assert.Equal(unFrozen.ImagePaths[0].Path, Assert.Single(f.Deletes));
        foreach (var index in Enumerable.Range(0, 3)) Assert.True(await f.Files.ObjectExistsAsync($"uploads/frozen-{index}.jpg"));
    }

    [Fact]
    public async Task DeleteCancellationFailureAndDbFailureNeverReleaseObjectsAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync(status: 5);
        await f.SqlAsync($"DELETE FROM image_upload_record WHERE id='{record.Id}'"); await using var context = f.Context(); var protection = f.Protection(context);
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        Assert.False(await protection.DeleteIfUnreferencedAsync(record.ImagePaths[0].Path, f.Oss.Object, cancelled.Token)); Assert.Empty(f.Deletes);
        f.FailDelete = true; Assert.False(await protection.DeleteIfUnreferencedAsync(record.ImagePaths[0].Path, f.Oss.Object));
        Assert.True(await f.Files.ObjectExistsAsync(record.ImagePaths[0].Path)); f.FailDelete = false;
        await f.SqlAsync("ALTER TABLE upload_source_snapshot RENAME TO unavailable_snapshots");
        Assert.False(await protection.DeleteIfUnreferencedAsync(record.ImagePaths[0].Path, f.Oss.Object)); Assert.Single(f.Deletes);
        Assert.True(await f.Files.ObjectExistsAsync(record.ImagePaths[0].Path));
    }

    [Fact]
    public async Task PathLockTimeoutFailsAcquisitionWithoutPinsAndDeletionWithoutEffectsAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync();
        await using var context = f.Context(); await using var publication = await f.Protection(context).LockForPublicationAsync(record.ImagePaths.Select(image => image.Path));
        await using var acquireContext = f.Context(); var error = await Assert.ThrowsAsync<PostgresException>(() => f.Snapshots(acquireContext).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default));
        Assert.Equal("55P03", error.SqlState); Assert.False(await f.Protection(acquireContext).DeleteIfUnreferencedAsync(record.ImagePaths[0].Path, f.Oss.Object));
        Assert.Empty(f.Downloads); Assert.Empty(f.Deletes); Assert.Equal(0L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_source_snapshot"));
    }

    [Fact]
    public async Task MigrateUpgradeStampedRepairImmutableDownAndBackupRestoreKeepAuthorityAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(initialize: false);
        await using (var context = f.Context())
        { await context.GetService<IMigrator>().MigrateAsync("20261002000000_AddUploadContentRevision"); }
        var record = await f.SeedAsync(); var before = await f.ScalarAsync<Guid>($"SELECT content_revision FROM image_upload_record WHERE id='{record.Id}'");
        await using (var context = f.Context()) { await context.Database.MigrateAsync(); await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance); }
        Assert.Equal(before, await f.ScalarAsync<Guid>($"SELECT content_revision FROM image_upload_record WHERE id='{record.Id}'"));
        Assert.Equal(0L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_source_snapshot"));
        await f.SqlAsync("DROP TRIGGER trg_acquired_upload_source ON image_upload_record; DROP TRIGGER trg_snapshot_immutable ON upload_source_snapshot;");
        await using (var context = f.Context()) { await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance); await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance); }
        await using var capture = f.Context(); var snapshot = (await f.Snapshots(capture).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default)).Snapshot;
        foreach (var statement in new[]
        {
            $"UPDATE image_upload_record SET student_id='other' WHERE id='{record.Id}'",
            $"UPDATE image_upload_record SET image_rotations='[90]' WHERE id='{record.Id}'",
            "UPDATE upload_source_snapshot SET manifest='{}'", "DELETE FROM upload_source_snapshot", "TRUNCATE upload_source_snapshot CASCADE"
        }) Assert.Equal("P0001", (await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync(statement))).SqlState);
        await f.SqlAsync($"UPDATE image_upload_record SET image_paths='[ \\\"uploads/Legacy.jpg\\\" ]',comments='equivalent',status=5 WHERE id='{record.Id}'".Replace("\\\"", "\""));
        await Assert.ThrowsAsync<PostgresException>(() => capture.GetService<IMigrator>().MigrateAsync("20261002000000_AddUploadContentRevision"));
        Assert.Equal(snapshot, (await f.Snapshots(capture).GetAsync(record.Id, record.ContentRevision, default))! with { Images = snapshot.Images, ImageRotations = snapshot.ImageRotations });
        var dump = await f.BackupAsync();
        await using var restored = await SourceSnapshotFixture.CreateAsync(initialize: false); await restored.RestoreAsync(dump); await restored.StartAsync(enabled: false);
        using var read = await restored.SendAsync(HttpMethod.Get, restored.Route(record)); Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var actual = await read.Content.ReadFromJsonAsync<UploadSourceSnapshotModel>(); Assert.Equal(snapshot.SnapshotId, actual!.SnapshotId); Assert.Equal(snapshot.Images, actual.Images);
        Assert.Equal("source_frozen", (await Assert.ThrowsAsync<PostgresException>(() => restored.SqlAsync($"DELETE FROM image_upload_record WHERE id='{record.Id}'"))).MessageText);
        await using var empty = await SourceSnapshotFixture.CreateAsync(); await using var emptyContext = empty.Context();
        await emptyContext.GetService<IMigrator>().MigrateAsync("20261002000000_AddUploadContentRevision");
        Assert.False(await empty.ScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM information_schema.tables WHERE table_name='upload_source_snapshot')"));
    }

    [Fact]
    public async Task SchemaCancellationAndFailureRollbackDoNotPublishPartialGuardsAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(initialize: false); await using var context = f.Context();
        await context.GetService<IMigrator>().MigrateAsync("20261002000000_AddUploadContentRevision");
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            await context.Database.ExecuteSqlRawAsync(UploadSourceSnapshotSchema.Sql);
            await transaction.RollbackAsync();
        }
        Assert.False(await f.ScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM information_schema.tables WHERE table_name='upload_source_snapshot')"));
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.Database.MigrateAsync(cancel.Token));
        Assert.False(await f.ScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM information_schema.tables WHERE table_name='upload_source_snapshot')"));
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            await context.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY");
            var failure = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(UploadSourceSnapshotSchema.Sql));
            Assert.Equal("25006", failure.SqlState); await transaction.RollbackAsync();
        }
        await context.Database.MigrateAsync(); Assert.True(await f.ScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM information_schema.tables WHERE table_name='upload_source_snapshot')"));
    }

    [Fact]
    public async Task ClassificationSecondSaveStopsOnCaptureAndRestartMetadataDoesNotReleaseAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync(status: 1);
        var services = new ServiceCollection(); services.AddLogging();
        services.AddDbContext<StudentDbContext>(options => options.UseNpgsql(f.Connection));
        services.AddScoped<IImageUploadRecordRepository, ImageUploadRecordRepository>(); services.AddScoped<IUnitOfWork, UnitOfWork>();
        var classifier = new Mock<IImageClassifier>();
        classifier.Setup(classifier => classifier.ClassifyAsync(It.IsAny<string>(), It.IsAny<List<ImagePathEntry>>(), It.IsAny<CancellationToken>()))
            .Returns(async (string student, List<ImagePathEntry> paths, CancellationToken token) =>
            {
                await using var capture = f.Context(); var latest = (await new ImageUploadRecordRepository(capture).GetByIdAsync(record.Id))!;
                await f.Snapshots(capture).AcquireAsync(latest.Id, latest.ContentRevision, "ruoyu.mistake", token);
                return new ClassifyResult { Success = true, ClassifiedImages = [new() { Path = paths[0].Path, Type = "homework" }] };
            });
        services.AddSingleton(classifier.Object);
        await using var provider = services.BuildServiceProvider(); var queue = new UploadAnalysisQueue();
        var worker = new ImageClassificationWorker(provider, queue, NullLogger<ImageClassificationWorker>.Instance);
        await (Task)typeof(ImageClassificationWorker).GetMethod("ProcessRecordAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(worker, [record.Id, CancellationToken.None])!;
        await using var fresh = f.Context(); var current = (await new ImageUploadRecordRepository(fresh).GetByIdAsync(record.Id))!;
        Assert.Equal("mistake", Assert.Single(current.ImagePaths).Type); Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM upload_source_snapshot"));
        await (Task)typeof(ImageClassificationWorker).GetMethod("RecoverPendingRecordsAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(worker, [CancellationToken.None])!;
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM image_upload_record WHERE status=1"));
        Assert.Equal("source_frozen", (await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync($"DELETE FROM image_upload_record WHERE id='{record.Id}'"))).MessageText);
        Assert.Empty(f.Deletes);
    }

    [Fact]
    public async Task CanonicalLegacyEquivalentMetadataAndCaseChangeUseExistingRevisionFunctionsAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); var record = await f.SeedAsync(["uploads/猫😀.jpg"], rotations: [90]);
        await using var context = f.Context(); var snapshot = (await f.Snapshots(context).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default)).Snapshot;
        await f.SqlAsync("UPDATE image_upload_record SET image_paths=@paths,image_rotations='[90, \"ignored\", null]',status=5 WHERE id=@id",
            new NpgsqlParameter("paths", "[ \"uploads/猫\\ud83d\\ude00.jpg\", null, {\"unused\":\"\\ud800\"} ]"), new NpgsqlParameter("id", record.Id));
        Assert.Equal(record.ContentRevision, await f.ScalarAsync<Guid>($"SELECT content_revision FROM image_upload_record WHERE id='{record.Id}'"));
        var error = await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync("UPDATE image_upload_record SET image_paths=@paths WHERE id=@id",
            new NpgsqlParameter("paths", "[\"uploads/猫😀.JPG\"]"), new NpgsqlParameter("id", record.Id)));
        Assert.Equal("source_frozen", error.MessageText);
        Assert.Equal(snapshot.SnapshotId, (await f.Snapshots(context).GetAsync(record.Id, record.ContentRevision, default))!.SnapshotId);
    }

    [Fact]
    public async Task ConcurrentStartupUpgradeAndStampedMissingTableConvergeWithoutReissuingRevisionAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(initialize: false);
        await using (var before = f.Context()) await before.GetService<IMigrator>().MigrateAsync("20261002000000_AddUploadContentRevision");
        var record = await f.SeedAsync(); await using var a = f.Context(); await using var b = f.Context();
        await Task.WhenAll(DatabaseInitializer.InitializeAsync(a, NullLoggerFactory.Instance), DatabaseInitializer.InitializeAsync(b, NullLoggerFactory.Instance));
        Assert.Equal(record.ContentRevision, await f.ScalarAsync<Guid>($"SELECT content_revision FROM image_upload_record WHERE id='{record.Id}'"));
        var expectedMigrations = a.Database.GetMigrations().ToArray();
        Assert.Equal(expectedMigrations, (await a.Database.GetAppliedMigrationsAsync()).ToArray());
        // An empty, stamped table may be absent after a broken legacy restore; startup repairs it with all guards.
        await f.SqlAsync("DROP TABLE source_handoff_receipt; DROP TABLE upload_source_snapshot; DROP FUNCTION guard_acquired_upload_source() CASCADE; DROP FUNCTION guard_upload_source_snapshot();");
        await DatabaseInitializer.InitializeAsync(a, NullLoggerFactory.Instance);
        await f.Snapshots(a).AcquireAsync(record.Id, record.ContentRevision, "ruoyu.mistake", default);
        Assert.Equal("source_frozen", (await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync($"DELETE FROM image_upload_record WHERE id='{record.Id}'"))).MessageText);
    }

    [Fact]
    public async Task PermissionDeniedSchemaUpgradeRollsBackAndDoesNotChangeExistingContentAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(initialize: false); await using var context = f.Context();
        await context.GetService<IMigrator>().MigrateAsync("20261002000000_AddUploadContentRevision"); var record = await f.SeedAsync();
        var role = "snapshot_limited_" + Guid.NewGuid().ToString("N");
        await f.SqlAsync($"CREATE ROLE {role} NOLOGIN; GRANT USAGE ON SCHEMA public TO {role}; GRANT SELECT,UPDATE ON image_upload_record TO {role}");
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await context.Database.ExecuteSqlAsync($"SELECT set_config('role', {role}, true)");
            var error = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(UploadSourceSnapshotSchema.Sql));
            Assert.Equal("42501", error.SqlState); await transaction.RollbackAsync();
            Assert.False(await f.ScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM information_schema.tables WHERE table_name='upload_source_snapshot')"));
            Assert.Equal(record.ContentRevision, await f.ScalarAsync<Guid>($"SELECT content_revision FROM image_upload_record WHERE id='{record.Id}'"));
        }
        finally { await f.SqlAsync($"DROP OWNED BY {role}; DROP ROLE {role}"); }
    }

    private static TaskCompletionSource Gate() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
