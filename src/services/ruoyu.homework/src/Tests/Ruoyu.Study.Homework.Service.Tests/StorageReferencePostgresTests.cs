using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Common.StorageReferences;
using Ruoyu.Study.Homework.Database;

namespace Ruoyu.Study.Homework.Service.Tests;

public sealed class StorageReferencePostgresTests
{
    [HomeworkReferencePostgresFact]
    public async Task EmptyDatabase_InitializesLiteralJsonDefaultsAndAllReferenceSourcesAsync()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var context = fixture.Context();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        await fixture.SqlAsync("""
            INSERT INTO homework(id,student_id,subject,status,created_at) VALUES('00000000-0000-0000-0000-000000000001','fixture',1,0,now());
            INSERT INTO homework_detail(id,homework_id,image_paths,comments)
              VALUES(gen_random_uuid(),'00000000-0000-0000-0000-000000000001','["uploads/detail.jpg"]','uploads/free-text-not-reference.jpg');
            INSERT INTO homework_daily_submission(id,homework_id,student_id,sub_date,image_paths)
              VALUES(gen_random_uuid(),'00000000-0000-0000-0000-000000000001',gen_random_uuid(),current_date,'["uploads/daily.jpg"]');
            INSERT INTO homework_annotation(id,homework_id,source_image_path,edit_token,created_at,updated_at)
              VALUES(gen_random_uuid(),'00000000-0000-0000-0000-000000000001','uploads/annotation.jpg',gen_random_uuid(),now(),now());
            """);
        var store = new StorageReferenceStore(fixture.Connection, new("homework"));
        var snapshot = await store.CaptureAsync("audit", CancellationToken.None);
        var page = await store.GetPageAsync(snapshot.SnapshotId, 0, "audit", CancellationToken.None);
        Assert.Equal(new[] { "uploads/annotation.jpg", "uploads/daily.jpg", "uploads/detail.jpg" }, page.Keys);
        Assert.False(snapshot.DeletionAuthorized);
        await using var connection = new NpgsqlConnection(fixture.Connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT document_json::text FROM homework_annotation", connection);
        using var json = System.Text.Json.JsonDocument.Parse((string)(await command.ExecuteScalarAsync())!);
        Assert.Equal(1, json.RootElement.GetProperty("version").GetInt32());
        Assert.Empty(json.RootElement.GetProperty("marks").EnumerateArray());
    }

    [HomeworkReferencePostgresFact]
    public async Task CanonicalByteLimit_AcceptsExactBoundaryAndRejectsOneExtraWithoutPartialSnapshotAsync()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var context = fixture.Context();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        var header = new[] { StorageReferenceContract.Version, "homework", "1" }
            .Sum(value => 4 + StorageReferenceContract.Utf8.GetByteCount(value)) + 4;
        var length = StorageReferenceContract.MaximumBytes - header;
        await fixture.SqlAsync($"""
            INSERT INTO homework(id,student_id,subject,status,created_at) VALUES('00000000-0000-0000-0000-000000000001','fixture',1,0,now());
            INSERT INTO homework_detail(id,homework_id,image_paths)
              VALUES(gen_random_uuid(),'00000000-0000-0000-0000-000000000001',json_build_array(repeat('x',{length}))::text);
            """);
        var store = new StorageReferenceStore(fixture.Connection, new("homework"));
        var snapshot = await store.CaptureAsync("audit", CancellationToken.None);
        var page = await store.GetPageAsync(snapshot.SnapshotId, 0, "audit", CancellationToken.None);
        Assert.Equal(length, Assert.Single(page.Keys).Length);
        await fixture.SqlAsync($"UPDATE homework_detail SET image_paths=json_build_array(repeat('x',{length + 1}))::text");
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CaptureAsync("audit", CancellationToken.None));
        await using var connection = new NpgsqlConnection(fixture.Connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM storage_reference_snapshot", connection);
        Assert.Equal(1L, await command.ExecuteScalarAsync());
    }

    [HomeworkReferencePostgresFact]
    public async Task VocabularyPlanRows_ProduceNoStorageReferencesAsync()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var context = fixture.Context();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        // A vocabulary plan homework row plus one normal row with a detail image: the snapshot
        // must stay identical to the no-vocabulary case (the new type owns no images).
        await fixture.SqlAsync("""
            INSERT INTO homework(id,student_id,subject,status,created_at) VALUES('00000000-0000-0000-0000-000000000001','fixture',1,0,now());
            INSERT INTO homework_detail(id,homework_id,image_paths)
              VALUES(gen_random_uuid(),'00000000-0000-0000-0000-000000000001','["uploads/detail.jpg"]');
            INSERT INTO homework(id,student_id,subject,status,created_at,homework_type,plan_id,operation_id,batch_id)
              VALUES('00000000-0000-0000-0000-000000000002','fixture',3,1,now(),'VocabularyPlan',
                     gen_random_uuid(),gen_random_uuid(),gen_random_uuid());
            """);
        var store = new StorageReferenceStore(fixture.Connection, new("homework"));
        var snapshot = await store.CaptureAsync("audit", CancellationToken.None);
        var page = await store.GetPageAsync(snapshot.SnapshotId, 0, "audit", CancellationToken.None);
        Assert.Equal(new[] { "uploads/detail.jpg" }, page.Keys);
        Assert.False(snapshot.DeletionAuthorized);
    }

    [HomeworkReferencePostgresFact]
    public async Task ExistingIncompatibleReferenceSchema_IsRejectedWithoutRepairAsync()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var context = fixture.Context();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        await fixture.SqlAsync("DROP INDEX \"IX_storage_reference_snapshot_expiry\"");
        await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance));
        await using var connection = new NpgsqlConnection(fixture.Connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT to_regclass('public.\"IX_storage_reference_snapshot_expiry\"') IS NULL", connection);
        Assert.True((bool)(await command.ExecuteScalarAsync())!);
    }

    private sealed class Fixture(string admin, string name) : IAsyncDisposable
    {
        public string Connection { get; } = new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString;
        public HomeworkDbContext Context() => new(new DbContextOptionsBuilder<HomeworkDbContext>().UseNpgsql(Connection).Options);
        public static async Task<Fixture> CreateAsync()
        {
            var admin = Environment.GetEnvironmentVariable("HOMEWORK_REFERENCE_TEST_CONNECTION")!;
            var name = "homework_refs_" + Guid.NewGuid().ToString("N");
            await using var connection = new NpgsqlConnection(admin); await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection); await command.ExecuteNonQueryAsync();
            return new(admin, name);
        }
        public async Task SqlAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(Connection); await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection); await command.ExecuteNonQueryAsync();
        }
        public async ValueTask DisposeAsync()
        {
            await using var connection = new NpgsqlConnection(admin); await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", connection); await command.ExecuteNonQueryAsync();
        }
    }
}

public sealed class HomeworkReferencePostgresFactAttribute : FactAttribute
{
    public HomeworkReferencePostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("HOMEWORK_REFERENCE_TEST_CONNECTION")))
            Skip = "Set HOMEWORK_REFERENCE_TEST_CONNECTION to an owned PostgreSQL 15 instance.";
    }
}
