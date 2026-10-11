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
/// IKJEY6 provider-side PostgreSQL tests: the EF migration and the
/// DatabaseInitializer.GetTableCreationSql dual track must both create a
/// usable upload_record_removal_tombstone table, initialization must be
/// repeatable, and the three-state removal protocol (record / tombstone
/// replay / unknown record) must hold on the real provider.
/// Requires STUDENT_SCAN_TEST_CONNECTION (same dedicated-admin contract as
/// ProcessingUploadScanPostgresTests).
/// </summary>
public sealed class RemovalTombstonePostgresTests
{
    [Fact]
    public async Task MigrationAndDualTrackCreateUsableTombstoneTableIdempotently()
    {
        await using var database = await IsolatedDatabase.CreateAsync();

        // Empty database: the EF migration history builds the table.
        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync();
        }
        Assert.True(await database.TableExistsAsync("upload_record_removal_tombstone"));

        // Existing database missing the table: the dual-track creator
        // rebuilds it and is repeatable.
        await database.ExecuteAsync("DROP TABLE upload_record_removal_tombstone");
        await using (var context = database.CreateContext())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        }
        Assert.True(await database.TableExistsAsync("upload_record_removal_tombstone"));

        // Three-state protocol on the real provider.
        var recordId = Guid.NewGuid();
        var paths = new List<string> { "uploads/tomb-pg/a.jpg", "uploads/tomb-pg/b.jpg" };
        await using (var context = database.CreateContext())
        {
            var oss = new Mock<IOssService>();
            oss.Setup(x => x.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);
            var service = new ImageUploadDomainService(
                new ImageUploadRecordRepository(context),
                new ImageFingerprintRepository(context),
                new UploadRecordRemovalTombstoneRepository(context),
                new ReturnedRecordOperationRepository(context),
                new UnitOfWork(context),
                oss.Object,
                new UploadAnalysisQueue(),
                NullLogger<ImageUploadDomainService>.Instance, new Ruoyu.Study.Student.Database.SourceObjectProtection(context, Microsoft.Extensions.Logging.Abstractions.NullLogger<Ruoyu.Study.Student.Database.SourceObjectProtection>.Instance));

            // State 3: unknown record (no record, no tombstone).
            var unknown = await service.RemoveProcessedImagesAsync(Guid.NewGuid(), paths);
            Assert.False(unknown.Success);
            Assert.Equal(RemoveProcessedImagesErrorKind.UnknownRecord, unknown.ErrorKind);

            // State 1: record exists → full removal deletes it and writes the tombstone.
            await context.ImageUploadRecords.AddAsync(new Database.Entities.ImageUploadRecordEntity
            {
                Id = recordId,
                StudentId = "student-tomb-pg",
                Status = (int)UploadStatus.Processing,
                ImagePaths = "[{\"path\":\"uploads/tomb-pg/a.jpg\",\"type\":\"mistake\"},{\"path\":\"uploads/tomb-pg/b.jpg\",\"type\":\"mistake\"}]",
                ImageRotations = "[]",
                CreatedAt = DateTimeOffset.UtcNow,
                Version = 0
            });
            await context.SaveChangesAsync();

            var removal = await service.RemoveProcessedImagesAsync(recordId, paths);
            Assert.True(removal.Success);
            Assert.True(removal.RecordDeleted);

            // State 2: replay after the record is gone → idempotent success
            // from the tombstone, exactly one tombstone row.
            var replay = await service.RemoveProcessedImagesAsync(recordId, paths);
            Assert.True(replay.Success);
            Assert.True(replay.RecordDeleted);
            Assert.Equal(0, replay.RemainingImageCount);
        }

        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM upload_record_removal_tombstone"));
        Assert.Equal("2", await database.ScalarAsync(
            $"SELECT removed_image_count FROM upload_record_removal_tombstone WHERE record_id='{recordId}'"));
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
            var name = "student_removal_tomb_" + Guid.NewGuid().ToString("N");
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
