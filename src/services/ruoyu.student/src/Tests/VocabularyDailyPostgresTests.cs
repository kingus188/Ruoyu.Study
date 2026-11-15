using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4V 每日学习的数据库级行为（PostgreSQL）：并发作答只评分一次（attempt 唯一约束）、
/// 学生删除级联删除三张新表。需要 STUDENT_SCAN_TEST_CONNECTION
/// （与其他 Student PostgreSQL 套件相同的专用 PG15 管理员连接串，随机名库自清理）。
/// </summary>
public sealed class VocabularyDailyPostgresTests
{
    private static readonly DateOnly Day = new(2026, 10, 11);

    [Fact]
    public async Task ConcurrentAnswersScoreExactlyOnce()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        var (studentId, planId, question) = await database.SeedPlanWithQuestionAsync();

        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();
        var serviceA = database.CreateLearningService(contextA);
        var serviceB = database.CreateLearningService(contextB);

        var answerA = serviceA.AnswerAsync(question.Id, studentId, question.CorrectOptionId, unknown: false, 500, Day);
        var answerB = serviceB.AnswerAsync(question.Id, studentId, question.CorrectOptionId, unknown: false, 600, Day);
        var results = await Task.WhenAll(answerA, answerB);

        // 两次提交都返回首次判分结果；attempt、卡、日志各只有一条。
        Assert.Equal(results[0].Rating, results[1].Rating);
        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_memory_card"));
        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
        Assert.Equal("1", await database.ScalarAsync("SELECT reps FROM vocab_memory_card"));
        Assert.Equal("0|1", await database.ScalarAsync("SELECT state_before || '|' || state_after FROM vocab_review_log"));
    }

    [Fact]
    public async Task ConcurrentMeaningsAcrossDatesCountTheWordOnTheLastAnswer()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var planId = await fixture.PlanAsync(VocabPlanStatus.Active);
        var first = await fixture.QuestionAsync(planId, word: "start", meaning: "start-verb", meaningId: "verb", answered: false);
        var second = await fixture.QuestionAsync(planId, word: "start", meaning: "start-noun", meaningId: "noun", answered: false);
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET kind={(int)VocabQuestionKind.New}");
        var nextDay = Day.AddDays(1);
        await using (var context = fixture.Context())
        {
            var service = fixture.Service(context);
            await service.GetTodayAsync(fixture.StudentId, Day);
            await service.GetTodayAsync(fixture.StudentId, nextDay);
        }

        await using var contextA = fixture.Context();
        await using var contextB = fixture.Context();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var unitA = new PauseBeforeCommit(new UnitOfWork(contextA));
        var answerA = fixture.Service(contextA, unitA).AnswerAsync(
            first.Id, fixture.StudentId, first.CorrectOptionId, false, 500, Day, timeout.Token);
        await unitA.Ready.Task.WaitAsync(timeout.Token);
        var answerB = fixture.Service(contextB).AnswerAsync(
            second.Id, fixture.StudentId, second.CorrectOptionId, false, 500, nextDay, timeout.Token);
        try
        {
            const string waitingForWordLock = """
                SELECT EXISTS (
                    SELECT FROM pg_locks WHERE locktype = 'advisory' AND NOT granted
                    AND database = (SELECT oid FROM pg_database WHERE datname = current_database()))
                """;
            // Keep the first answer invisible until the second reaches the shared lock or completes.
            while (!answerB.IsCompleted && !bool.Parse(await fixture.ScalarAsync(waitingForWordLock)))
                await Task.Delay(20, timeout.Token);
        }
        finally
        {
            unitA.Continue.TrySetResult();
            await Task.WhenAll(answerA, answerB);
        }

        Assert.Equal("2", await fixture.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
        Assert.Equal("0,1", await fixture.ScalarAsync(
            "SELECT string_agg(new_words_learned::text, ',' ORDER BY local_date) FROM vocab_plan_day"));
    }

    private sealed class PauseBeforeCommit(IUnitOfWork inner) : IUnitOfWork
    {
        public TaskCompletionSource Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => inner.SaveChangesAsync(cancellationToken);
        public void DiscardChanges() => inner.DiscardChanges();

        public Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default) =>
            inner.InTransactionAsync(async () =>
            {
                var result = await work();
                Ready.TrySetResult();
                await Continue.Task.WaitAsync(cancellationToken);
                return result;
            }, cancellationToken);
    }

    [Fact]
    public async Task ConcurrentDayMaterializationKeepsSingleRow()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        var (studentId, planId, _) = await database.SeedPlanWithQuestionAsync();

        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();
        var serviceA = database.CreateLearningService(contextA);
        var serviceB = database.CreateLearningService(contextB);

        var todayA = serviceA.GetTodayAsync(studentId, Day);
        var todayB = serviceB.GetTodayAsync(studentId, Day);
        var snapshots = await Task.WhenAll(todayA, todayB);

        Assert.Equal(snapshots[0].NewWordsTarget, snapshots[1].NewWordsTarget);
        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
    }

    [Fact]
    public async Task DeletingStudentCascadesToAllThreeTables()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        var (studentId, planId, question) = await database.SeedPlanWithQuestionAsync();
        await database.SeedDayAndAnswerAsync(studentId, question);

        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_issued_question"));
        Assert.Equal("1", await database.ScalarAsync("SELECT count(*) FROM vocab_attempt"));

        await database.ExecuteAsync($"DELETE FROM student_profile WHERE id = '{studentId}'");

        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_plan"));
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_issued_question"));
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
        Assert.Equal("0", await database.ScalarAsync("SELECT count(*) FROM vocab_memory_card"));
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
            var name = "student_vocab_daily_" + Guid.NewGuid().ToString("N");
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
            context.StudentProfiles.Add(new Database.Entities.StudentProfileEntity
            {
                Id = Seed.StudentId,
                Name = "vocab-daily-tester",
                Grade = 7,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            await context.SaveChangesAsync();
        }

        public async Task<(Guid StudentId, Guid PlanId, VocabIssuedQuestionModel Question)> SeedPlanWithQuestionAsync()
        {
            await MigrateAndSeedStudentAsync();
            await using var context = CreateContext();
            var now = DateTimeOffset.UtcNow;
            var plan = new VocabPlanModel
            {
                Id = Guid.NewGuid(),
                StudentId = Seed.StudentId,
                BookId = "book-1",
                UnitIds = null,
                DailyNewWords = 5,
                Controller = VocabPlanController.Student,
                ControllerTeacherId = null,
                Status = VocabPlanStatus.Active,
                StartDate = DateOnly.FromDateTime(now.UtcDateTime),
                TotalWords = 5,
                Version = 0,
                CreatedAt = now,
                UpdatedAt = now,
            };
            var question = new VocabIssuedQuestionModel
            {
                Id = Guid.NewGuid(),
                StudentId = Seed.StudentId,
                PlanId = plan.Id,
                Kind = VocabQuestionKind.New,
                WordKey = "apple",
                MeaningKey = "苹果",
                WordId = "wid-apple",
                MeaningId = "mid-apple",
                BookId = "book-1",
                UnitId = null,
                Direction = VocabQuestionDirection.EnglishToChinese,
                Prompt = "apple",
                Options =
                [
                    new VocabQuestionOption(Guid.NewGuid(), "苹果"),
                    new VocabQuestionOption(Guid.NewGuid(), "香蕉"),
                    new VocabQuestionOption(Guid.NewGuid(), "梨"),
                    new VocabQuestionOption(Guid.NewGuid(), "橙"),
                ],
                CorrectOptionId = Guid.Empty,
                IssuedAt = now,
                ExpiresAt = now.AddMinutes(30),
            };
            question.CorrectOptionId = question.Options[0].OptionId;

            var planRepository = new VocabPlanRepository(context);
            await planRepository.AddAsync(plan);
            await new VocabIssuedQuestionRepository(context).AddRangeAsync([question]);
            await new UnitOfWork(context).SaveChangesAsync();
            return (Seed.StudentId, plan.Id, question);
        }

        public async Task SeedDayAndAnswerAsync(Guid studentId, VocabIssuedQuestionModel question)
        {
            await using var context = CreateContext();
            var service = CreateLearningService(context);
            await service.AnswerAsync(question.Id, studentId, question.CorrectOptionId, unknown: false, 200, Day);
        }

        public VocabularyLearningService CreateLearningService(StudentDbContext context)
        {
            var unitOfWork = new UnitOfWork(context);
            var memoryService = new VocabularyMemoryService(
                new MemoryCardRepository(context),
                new MemoryReviewLogRepository(context),
                unitOfWork,
                Microsoft.Extensions.Options.Options.Create(new VocabularyFsrsOptions()));
            var planService = new VocabularyPlanService(
                new VocabPlanRepository(context),
                new VocabPlanChangeRepository(context),
                new VocabPlanDayRepository(context),
                new EmptyScopeReader(),
                unitOfWork);
            return new VocabularyLearningService(
                new StudentProfileRepository(context),
                new VocabPlanRepository(context),
                new VocabPlanDayRepository(context),
                new VocabIssuedQuestionRepository(context),
                new VocabAttemptRepository(context),
                new MemoryCardRepository(context),
                memoryService,
                planService,
                new EmptyScopeReader(),
                new NullGenerator(),
                unitOfWork,
                Microsoft.Extensions.Options.Options.Create(new VocabularyLearningOptions()));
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
            return (await command.ExecuteScalarAsync())!.ToString()!;
        }

        public async ValueTask DisposeAsync()
        {
            NpgsqlConnection.ClearAllPools();
            await using var connection = new NpgsqlConnection(_admin);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP DATABASE \"{_name}\" WITH (FORCE)", connection);
            await command.ExecuteNonQueryAsync();
        }

        private static class Seed
        {
            public static readonly Guid StudentId = Guid.NewGuid();
        }

        private sealed class EmptyScopeReader : IVocabularyScopeEntryReader, IVocabularyPlanScopeReader
        {
            Task<IReadOnlyList<VocabularyScopeEntry>> IVocabularyScopeEntryReader.ReadOrderedScopeEntriesAsync(
                string bookId, IReadOnlyList<string>? unitIds, CancellationToken cancellationToken) =>
                Task.FromResult<IReadOnlyList<VocabularyScopeEntry>>([]);

            Task<VocabularyPlanScope> IVocabularyPlanScopeReader.ReadScopeAsync(
                IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken) =>
                Task.FromResult(new VocabularyPlanScope(5));
        }

        private sealed class NullGenerator : IVocabularyQuestionGenerator
        {
            public Task<VocabGeneratedQuestion?> CreateAsync(VocabQuestionSpec spec, CancellationToken cancellationToken = default) =>
                Task.FromResult<VocabGeneratedQuestion?>(null);
        }
    }
}
