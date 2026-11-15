using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyDailyTasksPostgresTests
{
    private const string Previous = "20261025000000_AddTextbookListeningSessions";

    [Fact]
    public async Task ConcurrentDailyVisitsWithoutActivePlanCreateNothing()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await fixture.StartHttpAsync();
        var path = $"/api/vocabulary/students/{fixture.StudentId}/today?localDate=2026-10-11&tzOffsetMinutes=480";
        var responses = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => fixture.Client.GetAsync(path)));
        foreach (var response in responses)
        {
            using (response)
            {
                Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
                var error = await response.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("VOCAB_PLAN_NOT_FOUND", error.GetProperty("code").GetString());
            }
        }
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan"));
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_day"));
    }

    [Fact]
    public async Task UpgradeEndsReviewOnlyRoutinesOnceAndKeepsHistory()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        for (var index = 0; index < 4; index++)
        {
            await fixture.CardAsync($"word-{index}", "meaning", plan, due: DateTimeOffset.UtcNow.AddDays(index + 1));
            await fixture.QuestionAsync(plan, word: $"word-{index}", meaning: "meaning", wordId: $"word-{index}", meaningId: $"meaning-{index}");
        }
        var legacyStudent = Guid.NewGuid();
        await fixture.SeedStudentAsync(legacyStudent);
        var legacy = Guid.NewGuid();
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_plan_day(plan_id,local_date,new_words_target,new_words_learned,due_in_scope,reviewed_in_scope,
                completed_at,new_words_exhausted,version,created_at,updated_at)
            VALUES ('{plan}','2026-10-10',2,2,'[]','[]','2026-10-10T12:00:00Z',true,4,now(),now());
            UPDATE vocab_plan SET segments='[]', book_id='', unit_ids=NULL, total_words=0, daily_new_words=2, controller=2,
                controller_teacher_id='{Guid.NewGuid()}' WHERE id='{plan}';
            INSERT INTO vocab_plan(id,student_id,book_id,segments,daily_new_words,controller,status,start_date,total_words,version,created_at,updated_at)
            VALUES ('{legacy}','{legacyStudent}','book-legacy','[]',5,1,1,'2026-10-01',10,0,now(),now());
            """);
        const string history = """
            SELECT jsonb_build_object(
              'cards',(SELECT jsonb_agg(to_jsonb(c) ORDER BY word_key) FROM vocab_memory_card c),
              'pastDays',(SELECT jsonb_agg(to_jsonb(d)) FROM vocab_plan_day d WHERE local_date='2026-10-10'),
              'questions',(SELECT jsonb_agg(to_jsonb(q) ORDER BY id) FROM vocab_issued_question q))::text
            """;
        var before = await fixture.ScalarAsync(history);
        await using (var context = fixture.Context())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            var ended = (await new VocabPlanRepository(context).FindByIdAsync(plan))!;
            Assert.Equal(VocabPlanStatus.Ended, ended.Status);
            Assert.Equal(VocabPlanController.Teacher, ended.Controller);
            Assert.Empty(ended.Segments);
            var kept = (await new VocabPlanRepository(context).FindByIdAsync(legacy))!;
            Assert.Equal(VocabPlanStatus.Active, kept.Status);
            Assert.Equal(["book-legacy"], kept.Segments.Select(segment => segment.BookId));
        }
        Assert.Equal("1", await fixture.ScalarAsync($"SELECT version FROM vocab_plan WHERE id='{plan}'"));
        Assert.Equal("1", await fixture.ScalarAsync($"""
            SELECT count(*) FROM vocab_plan_change WHERE plan_id='{plan}' AND action='end' AND actor_type=1
              AND before_values::jsonb->>'status'='Active' AND after_values::jsonb->>'status'='Ended'
              AND after_values::jsonb->>'controller'='Teacher'
            """));
        Assert.Equal("0", await fixture.ScalarAsync($"SELECT count(*) FROM vocab_plan_change WHERE plan_id='{legacy}'"));
        Assert.Equal(before, await fixture.ScalarAsync(history));
        await fixture.StartHttpAsync();
        using var response = await fixture.Client.GetAsync($"/api/vocabulary/students/{fixture.StudentId}/today?localDate=2026-10-11&tzOffsetMinutes=480");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
        using var reviews = await fixture.Client.GetAsync(fixture.Reviews());
        reviews.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task ConcurrentIssuanceAndDuplicateAnswersKeepOneQuestionAndOneProgressIncrement()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.ExecuteAsync($"UPDATE vocab_plan SET daily_new_words=2 WHERE id='{plan}'");
        for (var i = 0; i < 8; i++)
        {
            await fixture.CardAsync($"word-{i}", "meaning", plan, due: DateTimeOffset.UtcNow.AddDays(-2).AddMinutes(i));
            await fixture.QuestionAsync(plan, word: $"word-{i}", meaning: "meaning", wordId: $"word-{i}", meaningId: $"meaning-{i}");
        }
        await fixture.StartHttpAsync();
        var path = $"/api/vocabulary/students/{fixture.StudentId}/questions/next?localDate=2026-10-11&tzOffsetMinutes=480";
        var replies = await Task.WhenAll(fixture.Client.PostAsJsonAsync(path, new { mode = "new" }), fixture.Client.PostAsJsonAsync(path, new { mode = "new" }));
        var ids = new List<Guid>();
        foreach (var reply in replies)
        {
            reply.EnsureSuccessStatusCode();
            var json = await reply.Content.ReadFromJsonAsync<JsonElement>();
            ids.Add(json.GetProperty("data").GetProperty("question").GetProperty("id").GetGuid());
            reply.Dispose();
        }
        Assert.Equal(ids[0], ids[1]);
        var body = new { studentId = fixture.StudentId, unknown = true, elapsedMs = 100, localDate = "2026-10-11", tzOffsetMinutes = 480 };
        var answers = await Task.WhenAll(
            fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{ids[0]}/answer", body),
            fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{ids[0]}/answer", body));
        foreach (var answer in answers) { answer.EnsureSuccessStatusCode(); answer.Dispose(); }
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
        await using var context = fixture.Context();
        var day = (await new VocabPlanDayRepository(context).FindAsync(plan, FreeReviewFixture.Day))!;
        Assert.Equal(0, day.NewWordsLearned);
        Assert.Equal(2, VocabDailyTasks.WordCount(day.DueInScope));
        Assert.Equal(2, VocabDailyTasks.WordCount(day.Tasks!.FillReviews));
        Assert.Single(day.Tasks.FillReviewed);
        Assert.Single(day.Tasks.QuestionIds);

        var paths = new[] { "new", "review" };
        var nextIds = new List<Guid>();
        foreach (var mode in paths)
        {
            using var next = await fixture.Client.PostAsJsonAsync(path, new { mode });
            next.EnsureSuccessStatusCode();
            var json = await next.Content.ReadFromJsonAsync<JsonElement>();
            nextIds.Add(json.GetProperty("data").GetProperty("question").GetProperty("id").GetGuid());
        }
        var parallel = await Task.WhenAll(nextIds.Select(id => fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{id}/answer", body)));
        foreach (var answer in parallel) { answer.EnsureSuccessStatusCode(); answer.Dispose(); }
        await using var fresh = fixture.Context();
        var merged = (await new VocabPlanDayRepository(fresh).FindAsync(plan, FreeReviewFixture.Day))!;
        Assert.Equal(2, merged.Tasks!.FillReviewed.Count);
        Assert.Single(merged.ReviewedInScope);
        Assert.Null(merged.CompletedAt);
        using var today = await fixture.Client.GetAsync($"/api/vocabulary/students/{fixture.StudentId}/today?localDate=2026-10-11&tzOffsetMinutes=480");
        today.EnsureSuccessStatusCode();
        var snapshot = (await today.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(2, snapshot.GetProperty("learning").GetProperty("fillReviewCompleted").GetInt32());
        Assert.Equal(0, snapshot.GetProperty("newWords").GetProperty("learned").GetInt32());
        Assert.Equal(1, snapshot.GetProperty("review").GetProperty("inScopeCompleted").GetInt32());
    }

    [Fact]
    public async Task MigrationPreservesLegacyFactsAndStartupRepairsMissingColumn()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await fixture.SeedStudentAsync(fixture.StudentId);
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_plan_day(plan_id,local_date,new_words_target,new_words_learned,due_in_scope,reviewed_in_scope,
                completed_at,new_words_exhausted,version,created_at,updated_at)
            VALUES ('{plan}','2026-10-11',20,3,'[]','[]','2026-10-11T12:00:00Z',true,4,now(),now());
            """);
        var facts = await fixture.ScalarAsync("SELECT to_jsonb(x)::text FROM vocab_plan_day x");
        await using (var context = fixture.Context()) await context.Database.MigrateAsync();
        Assert.Equal("YES", await fixture.ScalarAsync("SELECT is_nullable FROM information_schema.columns WHERE table_name='vocab_plan_day' AND column_name='daily_tasks'"));
        Assert.Equal(facts, await fixture.ScalarAsync("SELECT (to_jsonb(x)-'daily_tasks')::text FROM vocab_plan_day x"));
        await fixture.ExecuteAsync("ALTER TABLE vocab_plan_day DROP COLUMN daily_tasks");
        await using (var context = fixture.Context())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            Assert.Null((await new VocabPlanDayRepository(context).FindAsync(plan, FreeReviewFixture.Day))!.Tasks);
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(37)]
    [InlineData(55)]
    public async Task ExistingProgressFillsBothGroupsWithoutRepeatingWorkOrChangingMemoryHistory(int alreadyReviewed)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await fixture.SeedStudentAsync(fixture.StudentId);
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.ExecuteAsync($"UPDATE vocab_plan SET daily_new_words=20 WHERE id='{plan}'");
        var due = new List<CardKey>();
        for (var i = 0; i < 70; i++)
        {
            var word = $"old-{i}";
            due.Add(new(word, "meaning"));
            await fixture.CardAsync(word, "meaning", plan,
                due: i < alreadyReviewed ? DateTimeOffset.UtcNow.AddDays(1) : DateTimeOffset.UtcNow.AddDays(-2).AddMinutes(i));
            var question = await fixture.QuestionAsync(plan, word: word, meaning: "meaning", wordId: word, meaningId: $"meaning-{i}",
                legacySchema: true);
            if (i < alreadyReviewed)
            {
                await using var context = fixture.Context();
                await new VocabAttemptRepository(context).AddAsync(new VocabAttemptModel
                {
                    IssuedQuestionId = question.Id, Result = VocabAttemptResult.Correct, Rating = ReviewRating.Good,
                    SelectedOptionId = question.CorrectOptionId, ElapsedMs = 100,
                    AnsweredAt = question.AnsweredAt!.Value, LocalDate = FreeReviewFixture.Day,
                });
                await context.SaveChangesAsync();
            }
        }
        for (var i = 0; i < 3; i++) await fixture.CardAsync($"new-{i}", "meaning", plan, due: DateTimeOffset.UtcNow.AddDays(1));
        var dueJson = JsonSerializer.Serialize(due.Select(key => new { w = key.WordKey, m = key.MeaningKey }));
        var reviewedJson = JsonSerializer.Serialize(due.Take(alreadyReviewed).Select(key => new { w = key.WordKey, m = key.MeaningKey }));
        await using (var context = fixture.Context())
            await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO vocab_plan_day(plan_id,local_date,new_words_target,new_words_learned,due_in_scope,reviewed_in_scope,
                    completed_at,new_words_exhausted,version,created_at,updated_at)
                VALUES ({plan},{FreeReviewFixture.Day},20,3,{dueJson},{reviewedJson},NULL,true,0,{DateTimeOffset.UtcNow},{DateTimeOffset.UtcNow})
                """);
        var history = await fixture.ScalarAsync(HistorySql);
        await using (var context = fixture.Context()) await context.Database.MigrateAsync();
        await using (var context = fixture.Context())
        {
            var today = await fixture.Service(context).GetTodayAsync(fixture.StudentId, FreeReviewFixture.Day);
            Assert.Equal(3, today.NewWordsLearned);
            Assert.Equal(20, today.ReviewRequired);
            Assert.Equal(Math.Min(20, alreadyReviewed), today.ReviewCompleted);
            Assert.Equal(17, today.FillReviewRequired);
            Assert.Equal(Math.Clamp(alreadyReviewed - 20, 0, 17), today.FillReviewCompleted);
            Assert.Equal(alreadyReviewed >= 37, today.CompletedAt is not null);
            var saved = (await new VocabPlanDayRepository(context).FindAsync(plan, FreeReviewFixture.Day))!;
            Assert.Equal(alreadyReviewed, saved.ReviewedInScope.Count);
        }
        Assert.Equal(history, await fixture.ScalarAsync(HistorySql));
        if (alreadyReviewed >= 37)
        {
            await using var context = fixture.Context();
            Assert.Null((await fixture.Service(context).GetNextAsync(fixture.StudentId, VocabQuestionMode.New, FreeReviewFixture.Day)).Question);
            Assert.Null((await fixture.Service(context).GetNextAsync(fixture.StudentId, VocabQuestionMode.Review, FreeReviewFixture.Day)).Question);
        }
        Assert.Equal(history, await fixture.ScalarAsync(HistorySql));
    }

    [Fact]
    public async Task BlockedColumnAdditionFailsWithinLockBudgetAndCanBeRetriedWithoutChangingHistory()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await using (var blocker = fixture.Context())
        await using (var transaction = await blocker.Database.BeginTransactionAsync())
        {
            await blocker.Database.ExecuteSqlRawAsync("LOCK TABLE vocab_plan_day IN ACCESS SHARE MODE");
            await using var upgrading = fixture.Context();
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => upgrading.Database.MigrateAsync());
            var error = Assert.IsType<PostgresException>(failure.InnerException);
            Assert.Equal(PostgresErrorCodes.LockNotAvailable, error.SqlState);
            Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE table_name='vocab_plan_day' AND column_name='daily_tasks'"));
            Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='20261026000000_AddVocabularyDailyTasks'"));
            await transaction.RollbackAsync();
        }
        await using (var context = fixture.Context()) await context.Database.MigrateAsync();
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE table_name='vocab_plan_day' AND column_name='daily_tasks'"));
    }

    [Fact]
    public async Task CompleteBackupRestoresDailyAssignmentsCardsAndHistoryBeforeRepeatedStartup()
    {
        await using var original = await SourceSnapshotFixture.CreateAsync();
        var student = Guid.NewGuid();
        var plan = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await original.SqlAsync($"""
            INSERT INTO student_profile(id,name,grade,created_at,updated_at) VALUES ('{student}','Migration learner',7,now(),now());
            INSERT INTO vocab_plan(id,student_id,book_id,daily_new_words,controller,status,start_date,total_words,version,created_at,updated_at,segments)
            VALUES ('{plan}','{student}','book-A',2,1,1,'2026-10-11',3,0,now(),now(),'[{"{"}"bookId":"book-A","unitIds":null{"}"}]');
            """);
        await using (var context = original.Context())
        {
            var memory = new VocabularyMemoryService(new MemoryCardRepository(context), new MemoryReviewLogRepository(context),
                new UnitOfWork(context), Options.Create(new VocabularyFsrsOptions()));
            await memory.RecordAsync(student, "fill", "meaning", ReviewRating.Good, now, plan);
            await new VocabPlanDayRepository(context).AddAsync(new VocabPlanDayModel
            {
                PlanId = plan, LocalDate = FreeReviewFixture.Day, NewWordsTarget = 2, NewWordsLearned = 1,
                DueInScope = [new("review", "meaning")],
                Tasks = new VocabDailyTasks
                {
                    NewRequired = 1, LearnedWords = ["learned"], FillReviews = [new("fill", "meaning")],
                    FillReviewed = [new("fill", "meaning")],
                    NewWords = [new("book-A", null, "word-A", "learned", "meaning-A", "meaning")],
                },
                CreatedAt = now, UpdatedAt = now,
            });
            await context.SaveChangesAsync();
        }
        var before = await original.ScalarAsync<string>(BackupFactsSql);
        var dump = await original.BackupAsync();
        await using var restored = await SourceSnapshotFixture.CreateAsync(initialize: false);
        await restored.RestoreAsync(dump);
        Assert.Equal(before, await restored.ScalarAsync<string>(BackupFactsSql));
        await using (var context = restored.Context())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            var day = (await new VocabPlanDayRepository(context).FindAsync(plan, FreeReviewFixture.Day))!;
            Assert.Single(day.Tasks!.FillReviewed);
            Assert.Equal("book-A", Assert.Single(day.Tasks.NewWords).BookId);
        }
        Assert.Equal(before, await restored.ScalarAsync<string>(BackupFactsSql));
    }

    private const string HistorySql = """
        SELECT jsonb_build_array(
          (SELECT jsonb_agg((to_jsonb(x) - 'anchor_word' - 'part_of_speech' - 'relation_type' - 'family_source_word' - 'family_source_relation_type' - 'family_source_direction') ORDER BY id) FROM vocab_issued_question x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY issued_question_id) FROM vocab_attempt x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY student_id,word_key,meaning_key) FROM vocab_memory_card x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY id) FROM vocab_review_log x))::text
        """;

    private const string BackupFactsSql = """
        SELECT jsonb_build_array(
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY plan_id,local_date) FROM vocab_plan_day x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY student_id,word_key,meaning_key) FROM vocab_memory_card x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY id) FROM vocab_review_log x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY "MigrationId") FROM "__EFMigrationsHistory" x))::text
        """;

    [Fact]
    public async Task ExtraBatchConcurrentStartsRetriesAndLegacyDayProgressRemainStable()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.ExecuteAsync($"UPDATE vocab_plan SET daily_new_words=2 WHERE id='{plan}'");
        var checkedIn = DateTimeOffset.UtcNow.AddMinutes(-5);
        await using (var context = fixture.Context())
        {
            await new VocabPlanDayRepository(context).AddAsync(new VocabPlanDayModel
            {
                PlanId = plan, LocalDate = FreeReviewFixture.Day, NewWordsTarget = 2, NewWordsLearned = 2,
                CompletedAt = checkedIn, CreatedAt = checkedIn, UpdatedAt = checkedIn,
            });
            await context.SaveChangesAsync();
        }
        for (var i = 0; i < 8; i++)
        {
            var word = $"new-extra-{i}";
            fixture.ScopeEntries.Add(new(word, word, "meaning", "meaning", null));
            fixture.CatalogEntries[word] = ("book-A", "meaning");
        }
        await fixture.StartHttpAsync();
        var path = $"/api/vocabulary/students/{fixture.StudentId}/questions/next?localDate=2026-10-11&tzOffsetMinutes=480";
        Guid requestA = Guid.NewGuid(), requestB = Guid.NewGuid();
        var responses = await Task.WhenAll(fixture.Client.PostAsJsonAsync(path, new { mode = "extra", extraBatchId = requestA }),
            fixture.Client.PostAsJsonAsync(path, new { mode = "extra", extraBatchId = requestB }));
        var first = (await responses[0].Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        var second = (await responses[1].Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        foreach (var response in responses) { response.EnsureSuccessStatusCode(); response.Dispose(); }
        Assert.Equal(first.GetProperty("extraBatch").GetProperty("id").GetGuid(), second.GetProperty("extraBatch").GetProperty("id").GetGuid());
        var current = first.GetProperty("question").GetProperty("id").GetGuid();
        Assert.Equal(current, second.GetProperty("question").GetProperty("id").GetGuid());
        var answer = new { studentId = fixture.StudentId, unknown = true, elapsedMs = 100, localDate = "2026-10-11", tzOffsetMinutes = 480 };
        for (var learned = 0; learned < 2; learned++)
        {
            using var submitted = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{current}/answer", answer);
            submitted.EnsureSuccessStatusCode();
            using var next = await fixture.Client.PostAsJsonAsync(path, new { mode = "extra", extraBatchId = requestA });
            next.EnsureSuccessStatusCode();
            var data = (await next.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
            Assert.Equal(learned + 1, data.GetProperty("extraBatch").GetProperty("completed").GetInt32());
            if (learned == 0) current = data.GetProperty("question").GetProperty("id").GetGuid();
            else Assert.Equal("extra-batch-completed", data.GetProperty("reason").GetString());
        }
        using var replay = await fixture.Client.PostAsJsonAsync(path, new { mode = "extra", extraBatchId = requestB });
        replay.EnsureSuccessStatusCode();
        Assert.Equal("done", (await replay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("status").GetString());
        await using (var context = fixture.Context())
        {
            var day = (await new VocabPlanDayRepository(context).FindAsync(plan, FreeReviewFixture.Day))!;
            Assert.True(day.Tasks!.LegacyDay);
            Assert.Single(day.Tasks.ExtraBatches);
            Assert.Equal(4, day.NewWordsLearned);
            Assert.Equal(checkedIn.ToUnixTimeMilliseconds(), day.CompletedAt!.Value.ToUnixTimeMilliseconds());
        }
        Assert.Equal("2", await fixture.ScalarAsync("SELECT count(*) FROM vocab_issued_question"));
        Assert.Equal("2", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
    }

    [Fact]
    public async Task DownPreservesSavedDailyListsAndRefusesToDropThem()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        await using (var context = fixture.Context())
        {
            await new VocabPlanDayRepository(context).AddAsync(new VocabPlanDayModel
            {
                PlanId = plan, LocalDate = FreeReviewFixture.Day, NewWordsTarget = 20,
                Tasks = new VocabDailyTasks { NewRequired = 3, LearnedWords = ["saved"] },
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            });
            await context.SaveChangesAsync();
        }
        var before = await fixture.PlanFactsAsync();
        await using (var context = fixture.Context())
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => context.Database.GetService<IMigrator>().MigrateAsync(Previous));
            Assert.Equal("Saved daily vocabulary tasks prevent schema downgrade.", error.MessageText);
        }
        Assert.Equal(before, await fixture.PlanFactsAsync());
    }
}
