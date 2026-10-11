using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4V 迁移门禁测试：全新库纯迁移链、盖章（历史已应用但表被删）库经
/// DatabaseInitializer 双轨修复、重复启动三种形态得到相同结构；Down 迁移
/// 只删除新增的三张表。全程不掩盖缺表问题（结构直接用 information_schema 比对）。
/// 需要 STUDENT_SCAN_TEST_CONNECTION。
/// </summary>
public sealed class VocabularyDailyMigrationPostgresTests
{
    private const string PreviousMigration = "20261011010000_AddVocabularyLearningPlans";

    [Fact]
    public async Task FreshMigrationStampsAndRepeatInitShapesConvergeToSameStructure()
    {
        // 形态 1：全新库，纯 EF 迁移链。
        await using var fresh = await IsolatedDatabase.CreateAsync();
        await using (var context = fresh.CreateContext())
        {
            await context.Database.MigrateAsync();
        }

        var freshShape = await fresh.ReadStructureAsync();

        // 形态 2：盖章库（历史已标记应用、表不存在）→ 双轨修复 + 形态 3：重复启动。
        await using var stamped = await IsolatedDatabase.CreateAsync();
        await using (var context = stamped.CreateContext())
        {
            await context.Database.MigrateAsync();
        }

        await stamped.ExecuteAsync("DROP TABLE vocab_attempt");
        await stamped.ExecuteAsync("DROP TABLE vocab_issued_question");
        await stamped.ExecuteAsync("DROP TABLE vocab_plan_day");
        await using (var context = stamped.CreateContext())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        }

        var stampedShape = await stamped.ReadStructureAsync();
        Assert.Equal(freshShape, stampedShape);

        // 形态 4（生产全新部署路径）：空库直接走 DatabaseInitializer。
        await using var initialized = await IsolatedDatabase.CreateAsync();
        await using (var context = initialized.CreateContext())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        }
        Assert.Equal(freshShape, await initialized.ReadStructureAsync());
    }

    [Fact]
    public async Task DownMigrationDropsOnlyTheNewDailyTables()
    {
        await using var database = await IsolatedDatabase.CreateAsync();

        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync();
        }

        Assert.True(await database.TableExistsAsync("vocab_plan_day"));
        Assert.True(await database.TableExistsAsync("vocab_issued_question"));
        Assert.True(await database.TableExistsAsync("vocab_attempt"));

        await using (var context = database.CreateContext())
        {
            // EF Core 8 的 facade 没有“迁移到指定版本”重载，走 IMigrator。
            context.Database.GetService<IMigrator>().Migrate(PreviousMigration);
        }

        Assert.False(await database.TableExistsAsync("vocab_plan_day"));
        Assert.False(await database.TableExistsAsync("vocab_issued_question"));
        Assert.False(await database.TableExistsAsync("vocab_attempt"));
        // 其他迁移产物保持原状（含 IKKT4S/IKKT4U 的四张表）。
        Assert.True(await database.TableExistsAsync("student_profile"));
        Assert.True(await database.TableExistsAsync("vocab_memory_card"));
        Assert.True(await database.TableExistsAsync("vocab_review_log"));
        Assert.True(await database.TableExistsAsync("vocab_plan"));
        Assert.True(await database.TableExistsAsync("vocab_plan_change"));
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
            var name = "student_vocab_daily_migration_" + Guid.NewGuid().ToString("N");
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

        /// <summary>列结构（名称|类型|可空|默认值）+ 索引名清单，用于跨形态比对。</summary>
        public async Task<List<string>> ReadStructureAsync()
        {
            await using var connection = new NpgsqlConnection(_connection);
            await connection.OpenAsync();

            var structure = new List<string>();
            await using (var command = new NpgsqlCommand("""
                SELECT table_name || '|' || column_name || '|' || data_type || '|' || is_nullable || '|' || coalesce(column_default, '-')
                FROM information_schema.columns
                WHERE table_schema='public' AND table_name IN ('vocab_plan_day','vocab_issued_question','vocab_attempt')
                ORDER BY table_name, ordinal_position
                """, connection))
            await using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                    structure.Add(reader.GetString(0));
            }

            await using (var indexCommand = new NpgsqlCommand("""
                SELECT tablename || '|' || indexname
                FROM pg_indexes
                WHERE schemaname='public' AND tablename IN ('vocab_plan_day','vocab_issued_question','vocab_attempt')
                ORDER BY tablename, indexname
                """, connection))
            await using (var indexReader = await indexCommand.ExecuteReaderAsync())
            {
                while (await indexReader.ReadAsync())
                    structure.Add(indexReader.GetString(0));
            }

            return structure;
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
