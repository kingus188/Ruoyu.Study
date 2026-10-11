using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4S PostgreSQL 测试：首次评分建卡、重复评分追加日志、并发评分不丢更新、
/// 二次冲突抛出且不写半条数据、级联删除、取消令牌不写数据、到期查询。
/// 需要 STUDENT_SCAN_TEST_CONNECTION（与其他 Student PostgreSQL 套件相同的专用管理员连接串）。
/// </summary>
public sealed class VocabularyMemoryPostgresTests
{
    private static readonly DateTimeOffset Base = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task FirstRatingCreatesCardAndRepeatAppendsLog()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            var card = await service.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base, Guid.NewGuid());

            Assert.Equal(1, card.Reps);
            Assert.Equal(MemoryCardState.Learning, card.State);
            Assert.Equal(1, card.LearningStep);
            Assert.Equal(Base + TimeSpan.FromMinutes(10), card.DueAt);
        }

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            var card = await service.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base + TimeSpan.FromMinutes(1));

            Assert.Equal(2, card.Reps);
            Assert.Equal(MemoryCardState.Review, card.State);
            Assert.Null(card.LearningStep);
        }

        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_memory_card"));
        var logs = await database.ReadListAsync(
            "SELECT rating || '|' || elapsed_days || '|' || (stability_before IS NULL) || '|' || (due_before IS NULL) FROM vocab_review_log ORDER BY id");
        Assert.Equal(new[] { "3|0|true|true", "3|0|false|false" }, logs);
    }

    [Fact]
    public async Task ConcurrentRatingsProduceTwoLogsWithoutLostUpdate()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;

        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();
        var serviceA = CreateService(contextA);
        var serviceB = CreateService(contextB);

        // 服务 A 的请求先读到卡（保持跟踪，模拟长请求），随后 B 完成一次评分。
        await serviceA.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base);
        _ = await new MemoryCardRepository(contextA).FindAsync(student, "apple", "苹果");
        await serviceB.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base + TimeSpan.FromMinutes(1));

        // A 基于过期版本提交：第一次保存冲突 → 自动重读重试 → 成功。
        // 版本轨迹：建卡 0 → B 评分为 1 → A 重试成功为 2。
        var final = await serviceA.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base + TimeSpan.FromMinutes(2));

        Assert.Equal(3, final.Reps);
        Assert.Equal(2, final.Version);
        Assert.Equal("3", await database.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
        Assert.Equal("3", await database.ScalarAsync("SELECT reps FROM vocab_memory_card"));
        Assert.Equal("2", await database.ScalarAsync("SELECT version FROM vocab_memory_card"));
    }

    [Fact]
    public async Task ConflictingRetryThrowsAndWritesNoPartialData()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;

        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();
        var serviceB = CreateService(contextB);

        await CreateService(contextA).RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base);
        _ = await new MemoryCardRepository(contextA).FindAsync(student, "apple", "苹果");
        await serviceB.RecordAsync(student, "apple", "苹果", ReviewRating.Hard, Base + TimeSpan.FromMinutes(1));

        // 在 A 重试写入前，用装饰仓储注入第三次并发写，使 A 的重试也冲突。
        var competingWrites = 0;
        var inner = new MemoryCardRepository(contextA);
        var decorated = new DecoratingCardRepository(inner, onBeforeSecondUpdate: async () =>
        {
            competingWrites++;
            await serviceB.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base + TimeSpan.FromMinutes(2));
        });
        var serviceA = new VocabularyMemoryService(
            decorated, new MemoryReviewLogRepository(contextA), new UnitOfWork(contextA),
            Microsoft.Extensions.Options.Options.Create(new VocabularyFsrsOptions()));

        await Assert.ThrowsAsync<MemoryCardConflictException>(() =>
            serviceA.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base + TimeSpan.FromMinutes(3)));

        Assert.Equal(1, competingWrites);
        // 库中只有初始评分与 B 的两次评分：A 未写任何半条数据。
        Assert.Equal("3", await database.ScalarAsync("SELECT reps FROM vocab_memory_card"));
        Assert.Equal("3", await database.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
    }

    [Fact]
    public async Task DeletingStudentCascadesCardsAndLogsButNotOtherStudents()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;
        var other = await database.SeedStudentAsync();

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            await service.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base);
            await service.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base + TimeSpan.FromMinutes(1));
            await service.RecordAsync(other, "apple", "苹果", ReviewRating.Good, Base);
        }

        await database.ExecuteAsync($"DELETE FROM student_profile WHERE id = '{student}'");

        Assert.Equal("0", await database.ScalarAsync($"SELECT count(*) FROM vocab_memory_card WHERE student_id = '{student}'"));
        Assert.Equal("0", await database.ScalarAsync($"SELECT count(*) FROM vocab_review_log WHERE student_id = '{student}'"));
        Assert.Equal("1", await database.ScalarAsync($"SELECT count(*) FROM vocab_memory_card WHERE student_id = '{other}'"));
        Assert.Equal("1", await database.ScalarAsync($"SELECT count(*) FROM vocab_review_log WHERE student_id = '{other}'"));
    }

    [Fact]
    public async Task CanceledTokenWritesNothing()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();

        await using var context = database.CreateContext();
        var service = CreateService(context);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.RecordAsync(database.StudentId, "apple", "苹果", ReviewRating.Good, Base, null, canceled.Token));

        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_memory_card"));
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
    }

    [Fact]
    public async Task GetDueOnPostgresFiltersByStudentDueAndKeys()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            await service.RecordAsync(student, "apple", "苹果", ReviewRating.Good, Base - TimeSpan.FromHours(2));
            await service.RecordAsync(student, "banana", "香蕉", ReviewRating.Good, Base - TimeSpan.FromHours(2));
        }

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            var due = await service.GetDueAsync(student, Base - TimeSpan.FromHours(1));
            Assert.Equal(new[] { "apple", "banana" }, due.Select(c => c.WordKey).OrderBy(w => w).ToArray());

            var filtered = await service.GetDueAsync(student, Base - TimeSpan.FromHours(1), [new CardKey("apple", "苹果")]);
            Assert.Equal(new[] { "apple" }, filtered.Select(c => c.WordKey).ToArray());

            Assert.Empty(await service.GetDueAsync(student, Base - TimeSpan.FromHours(3)));
        }
    }

    private static VocabularyMemoryService CreateService(StudentDbContext context) => new(
        new MemoryCardRepository(context),
        new MemoryReviewLogRepository(context),
        new UnitOfWork(context),
        Microsoft.Extensions.Options.Options.Create(new VocabularyFsrsOptions()));

    /// <summary>
    /// 装饰仓储：仅用于在第二次（重试）写入前注入并发竞争写。
    /// </summary>
    private sealed class DecoratingCardRepository(IMemoryCardRepository inner, Func<Task> onBeforeSecondUpdate) : IMemoryCardRepository
    {
        private int _updates;

        public Task<MemoryCardModel?> FindAsync(Guid studentId, string wordKey, string meaningKey, CancellationToken cancellationToken = default) =>
            inner.FindAsync(studentId, wordKey, meaningKey, cancellationToken);

        public Task AddAsync(MemoryCardModel card, CancellationToken cancellationToken = default) =>
            inner.AddAsync(card, cancellationToken);

        public async Task UpdateAsync(MemoryCardModel card, CancellationToken cancellationToken = default)
        {
            if (++_updates == 2) await onBeforeSecondUpdate();
            await inner.UpdateAsync(card, cancellationToken);
        }

        public Task<List<MemoryCardModel>> GetDueAsync(Guid studentId, DateTimeOffset now, IReadOnlyCollection<CardKey>? keys = null, int limit = 100, CancellationToken cancellationToken = default) =>
            inner.GetDueAsync(studentId, now, keys, limit, cancellationToken);

        public Task<HashSet<CardKey>> FindExistingKeysAsync(Guid studentId, IReadOnlyCollection<CardKey> keys, CancellationToken cancellationToken = default) =>
            inner.FindExistingKeysAsync(studentId, keys, cancellationToken);

        public Task<int> CountDueAsync(Guid studentId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            inner.CountDueAsync(studentId, now, cancellationToken);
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

        public Guid StudentId { get; private set; }

        public static async Task<IsolatedDatabase> CreateAsync()
        {
            var admin = Environment.GetEnvironmentVariable("STUDENT_SCAN_TEST_CONNECTION");
            if (string.IsNullOrWhiteSpace(admin))
                throw Xunit.Sdk.SkipException.ForSkip("Set STUDENT_SCAN_TEST_CONNECTION to a dedicated PostgreSQL admin connection string.");
            var name = "student_vocab_fsrs_" + Guid.NewGuid().ToString("N");
            await using var connection = new NpgsqlConnection(admin);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
            await command.ExecuteNonQueryAsync();
            return new IsolatedDatabase(admin, name);
        }

        public StudentDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<StudentDbContext>().UseNpgsql(_connection).Options);

        public async Task MigrateAndSeedStudentAsync()
        {
            await using var context = CreateContext();
            await context.Database.MigrateAsync();
            StudentId = await SeedStudentAsync();
        }

        public async Task<Guid> SeedStudentAsync()
        {
            var id = Guid.NewGuid();
            await ExecuteAsync($"INSERT INTO student_profile (id, name, grade, created_at, updated_at) VALUES ('{id}', 'vocab-test', 3, now(), now())");
            return id;
        }

        public async Task ExecuteAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(_connection);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        }

        public async Task<string> ScalarAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(_connection);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            return (await command.ExecuteScalarAsync())?.ToString() ?? string.Empty;
        }

        public async Task<List<string>> ReadListAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(_connection);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            var rows = new List<string>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                rows.Add(reader.GetValue(0).ToString() ?? string.Empty);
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
