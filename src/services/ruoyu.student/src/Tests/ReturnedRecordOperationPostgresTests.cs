using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKJEY4 provider-side PostgreSQL tests: the EF migration and the
/// DatabaseInitializer.GetTableCreationSql dual track must both produce a
/// usable returned_record_operation table, initialization must be
/// repeatable, and the idempotency protocol must hold on the real provider.
/// Requires STUDENT_SCAN_TEST_CONNECTION (same dedicated-admin contract as
/// ProcessingUploadScanPostgresTests).
/// </summary>
public sealed class ReturnedRecordOperationPostgresTests
{
    [Fact]
    public async Task MigrationAndDualTrackCreateUsableOperationTableIdempotently()
    {
        await using var database = await IsolatedDatabase.CreateAsync();

        // Empty database: the EF migration history builds the table.
        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync();
        }
        Assert.True(await database.TableExistsAsync("returned_record_operation"));

        // Existing database missing the table (legacy EnsureCreated shape):
        // the GetTableCreationSql dual track rebuilds it and is repeatable.
        await database.ExecuteAsync("DROP TABLE returned_record_operation");
        await using (var context = database.CreateContext())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        }
        Assert.True(await database.TableExistsAsync("returned_record_operation"));

        // The protocol works end-to-end on the real provider.
        var entries = new List<ImagePathEntry> { new() { Path = "uploads/pg/a.jpg", Type = "mistake" } };
        var otherEntries = new List<ImagePathEntry> { new() { Path = "uploads/pg/b.jpg", Type = "mistake" } };
        await using (var context = database.CreateContext())
        {
            var oss = new Mock<IOssService>();
            oss.Setup(x => x.DownloadAsync(It.IsAny<string>()))
                .ReturnsAsync(new MemoryStream(new byte[] { 1, 2, 3 }));
            var service = new ImageUploadDomainService(
                new ImageUploadRecordRepository(context),
                new ImageFingerprintRepository(context),
                new UploadRecordRemovalTombstoneRepository(context),
                new ReturnedRecordOperationRepository(context),
                new UnitOfWork(context),
                oss.Object,
                new UploadAnalysisQueue(),
                NullLogger<ImageUploadDomainService>.Instance, new Ruoyu.Study.Student.Database.SourceObjectProtection(context, Microsoft.Extensions.Logging.Abstractions.NullLogger<Ruoyu.Study.Student.Database.SourceObjectProtection>.Instance));

            var first = await service.CreateReturnedRecordAsync("student-pg", entries, "重新上传", "图片模糊", "mistake-return:pg-1");
            var replay = await service.CreateReturnedRecordAsync("student-pg", entries, "重新上传", "图片模糊", "mistake-return:pg-1");
            var conflict = await service.CreateReturnedRecordAsync("student-pg", otherEntries, "重新上传", "图片模糊", "mistake-return:pg-1");

            Assert.Equal(ReturnedRecordOperationOutcome.Created, first.Outcome);
            Assert.Equal(ReturnedRecordOperationOutcome.Replayed, replay.Outcome);
            Assert.Equal(first.Record!.Id, replay.Record!.Id);
            Assert.Equal(ReturnedRecordOperationOutcome.Conflict, conflict.Outcome);

            var summary = await service.GetReturnedRecordOperationAsync("mistake-return:pg-1");
            Assert.NotNull(summary);
            Assert.Equal(first.Record.Id, summary!.UploadRecordId);
            Assert.NotNull(summary.Record);

            // The conflicting attempt stored exactly one record and one fingerprint row.
            Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM image_upload_record"));
            Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM image_fingerprint"));
            Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM returned_record_operation"));
        }
    }

    private sealed class IsolatedDatabase : IAsyncDisposable
    {
        private readonly string _admin;
        private readonly string _name;
        private readonly string _connection;

        private IsolatedDatabase(string admin, string name)
        {
            _admin = admin;
            _name = name;
            _connection = new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString;
        }

        public static async Task<IsolatedDatabase> CreateAsync()
        {
            var admin = Environment.GetEnvironmentVariable("STUDENT_SCAN_TEST_CONNECTION");
            if (string.IsNullOrWhiteSpace(admin))
                throw Xunit.Sdk.SkipException.ForSkip("Set STUDENT_SCAN_TEST_CONNECTION to a dedicated PostgreSQL admin connection string.");
            var name = "student_returned_op_" + Guid.NewGuid().ToString("N");
            await using var connection = new NpgsqlConnection(admin);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
            await command.ExecuteNonQueryAsync();
            return new IsolatedDatabase(admin, name);
        }

        public StudentDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<StudentDbContext>().UseNpgsql(_connection).Options);

        public async Task ExecuteAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(_connection);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        }

        public async Task<string?> ScalarAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(_connection);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            return (await command.ExecuteScalarAsync())?.ToString();
        }

        public async Task<bool> TableExistsAsync(string tableName)
        {
            await using var connection = new NpgsqlConnection(_connection);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "SELECT EXISTS (SELECT FROM information_schema.tables WHERE table_schema='public' AND table_name=@t)",
                connection);
            command.Parameters.AddWithValue("t", tableName);
            return (bool)(await command.ExecuteScalarAsync())!;
        }

        public async ValueTask DisposeAsync()
        {
            NpgsqlConnection.ClearAllPools();
            await using var connection = new NpgsqlConnection(_admin);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP DATABASE \"{_name}\" WITH (FORCE)", connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}
