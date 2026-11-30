using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKJEY4 provider-side PostgreSQL tests: the EF migration and the
/// DatabaseInitializer.GetTableCreationSql dual track must both produce a
/// usable returned_record_operation table, initialization must be
/// repeatable for databases holding historical operations.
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
