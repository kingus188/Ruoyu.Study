using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4U 计划 PostgreSQL 测试：建计划成功、已有 Active 409、两个并发创建只有一个成功
/// （部分唯一索引兜底）、adopt 与学生修改并发只一方成功、删除学生级联删除计划与变更、
/// 取消不写数据、重复启动收敛（DatabaseInitializer 幂等）。
/// 需要 STUDENT_SCAN_TEST_CONNECTION（与其他 Student PostgreSQL 套件相同的专用管理员连接串）。
/// </summary>
public sealed class VocabularyPlanPostgresTests
{
    private static readonly Guid TeacherA = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid TeacherB = Guid.Parse("00000000-0000-0000-0000-0000000000b2");

    [Fact]
    public async Task CreateSucceedsThenSecondCreateConflicts()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            var plan = await service.CreateAsync(student, VocabPlanActor.AsStudent(), "book-1", null, 20);

            Assert.Equal(VocabPlanStatus.Active, plan.Status);
            Assert.Equal(10, plan.TotalWords);
            Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_plan"));
            Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_plan_change"));
        }

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            await Assert.ThrowsAsync<VocabPlanActiveExistsException>(() =>
                service.CreateAsync(student, VocabPlanActor.AsStudent(), "book-2", null, 15));

            // 409 后不追加任何行。
            Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_plan"));
            Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_plan_change"));
        }
    }

    [Fact]
    public async Task TwoConcurrentCreatesOnlyOneWinsViaPartialUniqueIndex()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;

        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();

        // 两个请求都已读过“无 Active”（绕过前置检查），同时插入；
        // 部分唯一索引 IX_vocab_plan_student_id_active 使第二个提交失败。
        var serviceA = new VocabularyPlanService(
            new PrecheckedPlanRepository(contextA), new VocabPlanChangeRepository(contextA),
            new VocabPlanDayRepository(contextA),
            new FixedScopeReader(10), new UnitOfWork(contextA));
        var serviceB = new VocabularyPlanService(
            new PrecheckedPlanRepository(contextB), new VocabPlanChangeRepository(contextB),
            new VocabPlanDayRepository(contextB),
            new FixedScopeReader(10), new UnitOfWork(contextB));

        var results = await Task.WhenAll(
            TryAsync(() => serviceA.CreateAsync(student, VocabPlanActor.AsStudent(), "book-1", null, 20)),
            TryAsync(() => serviceB.CreateAsync(student, VocabPlanActor.AsStudent(), "book-1", null, 20)));

        Assert.Single(results.Where(r => r.Succeeded));
        var loser = results.Single(r => !r.Succeeded);
        Assert.IsType<VocabPlanActiveExistsException>(loser.Error);

        // 输家的事务整体失败：计划与变更都只有赢家的一行。
        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_plan"));
        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_plan_change"));
    }

    [Fact]
    public async Task AdoptRacingStudentUpdateOnlyOneSideSucceeds()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;

        VocabPlanModel plan;
        await using (var context = database.CreateContext())
        {
            plan = await CreateService(context).CreateAsync(student, VocabPlanActor.AsStudent(), "book-1", null, 20);
        }

        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();
        // 两方都基于 version 0：A 教师接管，B 学生提高每日数量。
        var adopt = TryAsync(() => CreateService(contextA).AdoptAsync(plan.Id, TeacherA, expectedVersion: 0));
        var raise = TryAsync(() => CreateService(contextB).UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), expectedVersion: 0, null, null, 30));
        var results = await Task.WhenAll(adopt, raise);

        Assert.Single(results.Where(r => r.Succeeded));
        var loser = results.Single(r => !r.Succeeded);
        Assert.IsType<VocabPlanVersionConflictException>(loser.Error);

        // 只有一方生效，且变更行只有 create + 赢家一条。
        Assert.Equal("2", await database.ScalarAsync("SELECT count(*) FROM vocab_plan_change"));
        var row = await database.ReadListAsync(
            "SELECT controller::text || '|' || daily_new_words::text FROM vocab_plan");
        Assert.Single(row);
    }

    [Fact]
    public async Task EndedPlanAllowsNewActivePlan()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            var first = await service.CreateAsync(student, VocabPlanActor.AsStudent(), "book-1", null, 20);
            await context.Database.ExecuteSqlRawAsync("UPDATE vocab_plan SET status=3 WHERE id={0}", first.Id);
        }

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            var second = await service.CreateAsync(student, VocabPlanActor.AsTeacher(TeacherA), "book-2", ["u1"], 15);

            // 部分唯一索引只约束 Active：Ended + Active 共存。
            Assert.Equal(VocabPlanStatus.Active, second.Status);
            var active = await service.GetStudentPlanAsync(student);
            Assert.Equal(second.Id, active!.Id);
            Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_plan WHERE status=3"));
        }
    }

    [Fact]
    public async Task DeletingStudentCascadesPlansAndChangesButNotOtherStudents()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;
        var other = await database.SeedStudentAsync();

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            var plan = await service.CreateAsync(student, VocabPlanActor.AsStudent(), "book-1", null, 20);
            await service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version, null, null, 25);
            var otherPlan = await service.CreateAsync(other, VocabPlanActor.AsTeacher(TeacherA), "book-1", null, 20);
            await service.AdoptAsync(otherPlan.Id, TeacherB, otherPlan.Version);
        }

        await database.ExecuteAsync($"DELETE FROM student_profile WHERE id = '{student}'");

        Assert.Equal("0", await database.ScalarAsync($"SELECT count(*) FROM vocab_plan WHERE student_id = '{student}'"));
        Assert.Equal("0", await database.ScalarAsync(
            $"SELECT count(*) FROM vocab_plan_change c JOIN vocab_plan p ON p.id = c.plan_id WHERE p.student_id = '{student}'"));
        Assert.Equal("1", await database.ScalarAsync($"SELECT count(*) FROM vocab_plan WHERE student_id = '{other}'"));
        Assert.Equal("2", await database.ScalarAsync(
            $"SELECT count(*) FROM vocab_plan_change c JOIN vocab_plan p ON p.id = c.plan_id WHERE p.student_id = '{other}'"));
    }

    [Fact]
    public async Task CanceledTokenWritesNothing()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();

        await using var context = database.CreateContext();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateService(context).CreateAsync(database.StudentId, VocabPlanActor.AsStudent(), "book-1", null, 20, canceled.Token));

        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_plan"));
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_plan_change"));
    }

    [Fact]
    public async Task RepeatedInitializerIsIdempotentForPlanTables()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            var plan = await service.CreateAsync(database.StudentId, VocabPlanActor.AsStudent(), "book-1", null, 20);
            await service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version, null, null, 25);
        }

        await using (var context = database.CreateContext())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        }

        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_plan"));
        Assert.Equal("2", await database.ScalarAsync("SELECT count(*) FROM vocab_plan_change"));
        Assert.Equal("25", await database.ScalarAsync("SELECT daily_new_words FROM vocab_plan"));
    }

    [Fact]
    public async Task BatchGetReturnsExistingPlansOnly()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var student = database.StudentId;
        var other = await database.SeedStudentAsync();

        VocabPlanModel planA;
        VocabPlanModel planB;
        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            planA = await service.CreateAsync(student, VocabPlanActor.AsStudent(), "book-1", null, 20);
            planB = await service.CreateAsync(other, VocabPlanActor.AsStudent(), "book-2", null, 20);
        }

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            var plans = await service.ListByIdsAsync([planA.Id, planB.Id, Guid.NewGuid()]);

            Assert.Equal(2, plans.Count);
            Assert.Contains(plans, p => p.Id == planA.Id);
            Assert.Contains(plans, p => p.Id == planB.Id);
        }
    }

    [Fact]
    public async Task UnitIdsAreStoredAsOrderedJsonAndRoundTrip()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            await service.CreateAsync(database.StudentId, VocabPlanActor.AsStudent(), "book-1", ["u2", "u1", "u3"], 20);
        }

        // 有序保存（不排序、不去重，保持调用方顺序）。
        Assert.Equal("[\"u2\",\"u1\",\"u3\"]", await database.ScalarAsync("SELECT unit_ids FROM vocab_plan"));

        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            var active = await service.GetStudentPlanAsync(database.StudentId);
            Assert.Equal(new List<string> { "u2", "u1", "u3" }, active!.UnitIds);
        }
    }

    [Fact]
    public async Task LatestTeacherUpdateAtReadsOnlyTeacherUpdateRowsOfThePlan()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await database.MigrateAndSeedStudentAsync();
        var other = await database.SeedStudentAsync();

        VocabPlanModel plan;
        VocabPlanModel otherPlan;
        await using (var context = database.CreateContext())
        {
            var service = CreateService(context);
            plan = await service.CreateAsync(database.StudentId, VocabPlanActor.AsTeacher(TeacherA), "book-1", null, 20);
            otherPlan = await service.CreateAsync(other, VocabPlanActor.AsStudent(), "book-1", null, 20);
            var adopted = await service.AdoptAsync(plan.Id, TeacherB, plan.Version);
            var released = await service.ReleaseAsync(adopted.Id, TeacherB, adopted.Version);
            plan = await service.UpdateAsync(released.Id, VocabPlanActor.AsStudent(), released.Version, null, null, 30);
            Assert.Null(await new VocabPlanChangeRepository(context).FindLatestTeacherUpdateAtAsync(plan.Id));

            plan = await service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA), plan.Version, null, null, 25);
            await Task.Delay(5);
            plan = await service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherB), plan.Version, "book-2", null, null);
            await Task.Delay(5);
            plan = await service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version, null, null, 35);
            // A teacher update on another plan must not leak into this plan's value.
            await Task.Delay(5);
            await service.UpdateAsync(otherPlan.Id, VocabPlanActor.AsTeacher(TeacherA), otherPlan.Version, null, null, 40);
        }

        var expected = await database.ScalarAsync(
            $"SELECT to_char(max(created_at) AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US') FROM vocab_plan_change WHERE plan_id = '{plan.Id}' AND actor_type = 2 AND action = 'update'");
        await using (var context = database.CreateContext())
        {
            var repository = new VocabPlanChangeRepository(context);
            var latest = await repository.FindLatestTeacherUpdateAtAsync(plan.Id);
            Assert.NotNull(latest);
            Assert.Equal(TimeSpan.Zero, latest!.Value.Offset);
            Assert.Equal(expected, latest.Value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff", System.Globalization.CultureInfo.InvariantCulture));
            Assert.True(latest < await repository.FindLatestTeacherUpdateAtAsync(otherPlan.Id));
            Assert.Null(await repository.FindLatestTeacherUpdateAtAsync(Guid.NewGuid()));

            using var canceled = new CancellationTokenSource();
            canceled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                repository.FindLatestTeacherUpdateAtAsync(plan.Id, canceled.Token));
        }
    }

    private static VocabularyPlanService CreateService(StudentDbContext context) => new(
        new VocabPlanRepository(context),
        new VocabPlanChangeRepository(context),
        new VocabPlanDayRepository(context),
        new FixedScopeReader(10),
        new UnitOfWork(context));

    private static async Task<(bool Succeeded, Exception? Error)> TryAsync(Func<Task> action)
    {
        try
        {
            await action();
            return (true, null);
        }
        catch (Exception error)
        {
            return (false, error);
        }
    }

    private sealed class FixedScopeReader(int wordCount) : IVocabularyPlanScopeReader
    {
        public Task<VocabularyPlanScope> ReadScopeAsync(IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken = default) =>
            Task.FromResult(new VocabularyPlanScope(wordCount));
    }

    /// <summary>模拟两个并发请求都已读过“无 Active”的前置检查（直接放行插入，撞部分唯一索引）。</summary>
    private sealed class PrecheckedPlanRepository(StudentDbContext context) : VocabPlanRepository(context)
    {
        public override Task<VocabPlanModel?> FindActiveByStudentAsync(Guid studentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<VocabPlanModel?>(null);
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
            var name = "student_vocab_plan_" + Guid.NewGuid().ToString("N");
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
            await ExecuteAsync($"INSERT INTO student_profile (id, name, grade, created_at, updated_at) VALUES ('{id}', 'vocab-plan-test', 3, now(), now())");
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
