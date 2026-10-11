using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyReviewStateMigrationPostgresTests
{
    private const string PreviousMigration = "20261011020000_AddVocabularyLearningDaily";

    [Fact]
    public async Task OldRowsUpgradeOldWriterAndControlledDownPreserveUnknownHistory()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await using (var context = database.CreateContext())
            await context.Database.GetService<IMigrator>().MigrateAsync(PreviousMigration);
        // Reproduce the actual old binary's schema, since creation SQL also supports fresh databases.
        await database.ExecuteAsync("ALTER TABLE vocab_review_log DROP COLUMN state_before, DROP COLUMN state_after");
        await database.ExecuteAsync("""
            INSERT INTO student_profile VALUES ('10000000-0000-0000-0000-000000000001','history',3,now(),now());
            INSERT INTO vocab_memory_card(student_id,word_key,meaning_key,state,due_at,reps,lapses,last_reviewed_at,first_learned_at,version)
            VALUES ('10000000-0000-0000-0000-000000000001','word','meaning',2,now(),1,0,now(),now(),0);
            """);
        await InsertOldWriterAsync(database);
        var original = await database.ReadListAsync("SELECT to_jsonb(log)::text FROM vocab_review_log log ORDER BY id");
        await using (var context = database.CreateContext()) await context.Database.MigrateAsync();
        Assert.Equal(original, await database.ReadListAsync("SELECT (to_jsonb(log) - 'state_before' - 'state_after')::text FROM vocab_review_log log ORDER BY id"));
        Assert.Equal(new[] { "smallint|YES|-", "smallint|YES|-" }, await StateShapeAsync(database));
        await InsertOldWriterAsync(database);
        Assert.Equal(new[] { "3|5|6|true|true", "3|5|6|true|true" }, await LogValuesAsync(database));
        await database.ExecuteAsync("UPDATE vocab_review_log SET state_before=2,state_after=3 WHERE id=2");
        var beforeDown = await database.ReadListAsync("SELECT (to_jsonb(log) - 'state_before' - 'state_after')::text FROM vocab_review_log log ORDER BY id");
        var cardBeforeDown = await database.ReadListAsync("SELECT to_jsonb(card)::text FROM vocab_memory_card card");
        await using (var context = database.CreateContext())
            await context.Database.GetService<IMigrator>().MigrateAsync(PreviousMigration);
        Assert.Empty(await StateShapeAsync(database));
        Assert.Equal(beforeDown, await database.ReadListAsync("SELECT to_jsonb(log)::text FROM vocab_review_log log ORDER BY id"));
        Assert.Equal(cardBeforeDown, await database.ReadListAsync("SELECT to_jsonb(card)::text FROM vocab_memory_card card"));
        Assert.True(await database.TableExistsAsync("vocab_memory_card"));
        Assert.True(await database.TableExistsAsync("vocab_attempt"));
        Assert.True(await database.TableExistsAsync("source_handoff_receipt"));
        await using (var context = database.CreateContext()) await context.Database.MigrateAsync();
        Assert.Equal(new[] { "3|5|6|true|true", "3|5|6|true|true" }, await LogValuesAsync(database));
    }

    [Fact]
    public async Task FreshEmptyStampedMissingTableAndColumnsConvergeIncludingConcurrentStartup()
    {
        await using var fresh = await IsolatedDatabase.CreateAsync();
        await using (var context = fresh.CreateContext()) await context.Database.MigrateAsync();
        var shape = await StateShapeAsync(fresh);
        Assert.Equal(new[] { "smallint|YES|-", "smallint|YES|-" }, shape);

        await using var empty = await IsolatedDatabase.CreateAsync();
        await using (var context = empty.CreateContext())
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        Assert.Equal(shape, await StateShapeAsync(empty));

        await fresh.ExecuteAsync("ALTER TABLE vocab_review_log DROP COLUMN state_before, DROP COLUMN state_after");
        await using (var contextA = fresh.CreateContext())
        await using (var contextB = fresh.CreateContext())
            await Task.WhenAll(DatabaseInitializer.InitializeAsync(contextA, NullLoggerFactory.Instance),
                DatabaseInitializer.InitializeAsync(contextB, NullLoggerFactory.Instance));
        Assert.Equal(shape, await StateShapeAsync(fresh));
        await fresh.ExecuteAsync("DROP TABLE vocab_review_log");
        await using (var context = fresh.CreateContext())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        }
        Assert.Equal(shape, await StateShapeAsync(fresh));
    }

    private static Task InsertOldWriterAsync(IsolatedDatabase database) => database.ExecuteAsync("""
        INSERT INTO vocab_review_log(student_id,word_key,meaning_key,rating,reviewed_at,stability_after,difficulty_after,due_after,elapsed_days)
        VALUES ('10000000-0000-0000-0000-000000000001','word','meaning',3,now(),5,6,now(),0)
        """);

    private static Task<List<string>> StateShapeAsync(IsolatedDatabase database) => database.ReadListAsync("""
        SELECT data_type || '|' || is_nullable || '|' || coalesce(column_default,'-')
        FROM information_schema.columns WHERE table_name='vocab_review_log' AND column_name IN ('state_before','state_after')
        ORDER BY column_name
        """);

    private static Task<List<string>> LogValuesAsync(IsolatedDatabase database) => database.ReadListAsync("""
        SELECT rating || '|' || stability_after || '|' || difficulty_after || '|' || (state_before IS NULL) || '|' || (state_after IS NULL)
        FROM vocab_review_log ORDER BY id
        """);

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
            var name = "student_vocab_state_" + Guid.NewGuid().ToString("N");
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

        public async Task<List<string>> ReadListAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(_connection);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            var rows = new List<string>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync()) rows.Add(reader.GetString(0));
            return rows;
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
