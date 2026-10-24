using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyFillLettersMigrationPostgresTests
{
    private const string Previous = "20261011040000_AddVocabularyFreeReviews";
    private const string Current = "20261016000000_AddVocabularyFillLetters";

    [Fact]
    public async Task FreshLegacyStampedRepairAndRepeatedInitializerPreserveExistingBytesAndConverge()
    {
        await using var fresh = await FreeReviewFixture.CreateAsync();
        var shape = await ShapeAsync(fresh);
        await using var empty = await FreeReviewFixture.CreateAsync(migrate: false);
        await InitializeTwiceAsync(empty);
        Assert.Equal(shape, await ShapeAsync(empty));
        await using var legacy = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = legacy.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await legacy.SeedStudentAsync(legacy.StudentId);
        await SeedLegacyAsync(legacy);
        var before = await LegacyFactsAsync(legacy);
        var oldShape = await ShapeAsync(legacy);
        await using (var context = legacy.Context()) await context.Database.MigrateAsync();
        Assert.Equal(before, await LegacyFactsAsync(legacy)); Assert.Equal(shape, await ShapeAsync(legacy));
        await InitializeTwiceAsync(legacy);
        Assert.Equal(before, await LegacyFactsAsync(legacy)); Assert.Equal(shape, await ShapeAsync(legacy));
        await using (var context = legacy.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        Assert.Equal(before, await LegacyFactsAsync(legacy)); Assert.Equal(oldShape, await ShapeAsync(legacy));
        await using (var context = legacy.Context()) await context.Database.MigrateAsync();
        // An already stamped deployment with old columns must still be repaired by startup.
        await legacy.ExecuteAsync("""
            ALTER TABLE vocab_issued_question DROP CONSTRAINT "CK_vocab_issued_question_answer_shape";
            ALTER TABLE vocab_issued_question DROP COLUMN letter_pattern, DROP COLUMN answer_word;
            ALTER TABLE vocab_issued_question ALTER COLUMN options_snapshot SET NOT NULL, ALTER COLUMN correct_option_id SET NOT NULL;
            ALTER TABLE vocab_attempt DROP COLUMN filled_letters;
            """);
        await using (var a = legacy.Context()) await using (var b = legacy.Context())
            await Task.WhenAll(DatabaseInitializer.InitializeAsync(a, NullLoggerFactory.Instance), DatabaseInitializer.InitializeAsync(b, NullLoggerFactory.Instance));
        Assert.Equal(before, await LegacyFactsAsync(legacy)); Assert.Equal(shape, await ShapeAsync(legacy));
        Assert.Equal("1", await legacy.ScalarAsync($"SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='{Current}'"));
    }

    [Fact]
    public async Task StartupWithoutFeatureConfigurationPreservesAnsweredExpiredLettersAcrossRepeatedInitialization()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(migrate: false);
        await InitializeTwiceAsync(fixture);
        Assert.Contains(Current, await HistoryAsync(fixture));
        await fixture.SeedStudentAsync(fixture.StudentId);
        var id = Guid.NewGuid();
        await fixture.ExecuteAsync(FillInsert(fixture.StudentId, id));
        await fixture.ExecuteAsync($"""
            UPDATE vocab_issued_question SET issued_at=now()-interval '2 days',
                expires_at=now()-interval '1 day',answered_at=now()-interval '47 hours' WHERE id='{id}';
            INSERT INTO vocab_attempt(issued_question_id,result,filled_letters,elapsed_ms,rating,answered_at,local_date)
            SELECT id,2,'["O","x"]',15001,1,answered_at,'2026-10-16' FROM vocab_issued_question WHERE id='{id}';
            """);
        var before = await fixture.FingerprintAsync();
        var shape = await ShapeAsync(fixture);
        var history = await HistoryAsync(fixture);
        await InitializeTwiceAsync(fixture);
        await using (var a = fixture.Context()) await using (var b = fixture.Context())
            await Task.WhenAll(DatabaseInitializer.InitializeAsync(a, NullLoggerFactory.Instance), DatabaseInitializer.InitializeAsync(b, NullLoggerFactory.Instance));
        Assert.Equal(before, await fixture.FingerprintAsync());
        Assert.Equal(shape, await ShapeAsync(fixture));
        Assert.Equal(history, await HistoryAsync(fixture));
        await using var context = fixture.Context();
        var question = await new VocabIssuedQuestionRepository(context).FindByIdAsync(id);
        Assert.NotNull(question);
        Assert.Equal(VocabQuestionDirection.FillLetters, question.Direction);
        Assert.Equal("word", question.AnswerWord);
        Assert.Equal(new string?[] { "w", null, "r", null }, question.LetterPattern);
        Assert.NotNull(question.AnsweredAt);
        Assert.True(question.ExpiresAt < DateTimeOffset.UtcNow);
        var attempt = await new VocabAttemptRepository(context).FindByQuestionIdAsync(id);
        Assert.NotNull(attempt);
        Assert.Equal(new[] { "O", "x" }, attempt.FilledLetters);
        Assert.Equal(VocabAttemptResult.Wrong, attempt.Result);
    }

    [Fact]
    public async Task CheckRejectsEveryCrossedNullShapeAndUnknownDirection()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var question = await fixture.QuestionAsync(null);
        for (var direction = 0; direction <= 4; direction++)
        for (var mask = 0; mask < 16; mask++)
        {
            var options = (mask & 1) != 0 ? "'[]'" : "NULL";
            var correct = (mask & 2) != 0 ? "'00000000-0000-0000-0000-000000000001'" : "NULL";
            var pattern = (mask & 4) != 0 ? "'[\"a\",null]'" : "NULL";
            var word = (mask & 8) != 0 ? "'aB'" : "NULL";
            var sql = $"UPDATE vocab_issued_question SET direction={direction},options_snapshot={options},correct_option_id={correct},letter_pattern={pattern},answer_word={word} WHERE id='{question.Id}'";
            var valid = (direction is 1 or 2 && mask == 3) || (direction == 3 && mask == 12);
            if (valid) await fixture.ExecuteAsync(sql);
            else
            {
                var before = await fixture.FingerprintAsync();
                var error = await Assert.ThrowsAsync<PostgresException>(() => fixture.ExecuteAsync(sql));
                Assert.Equal("23514", error.SqlState); Assert.Equal("CK_vocab_issued_question_answer_shape", error.ConstraintName);
                Assert.Equal(before, await fixture.FingerprintAsync());
            }
        }
    }

    [Fact]
    public async Task DownWithLettersPreservesAllDataSchemaAndMigrationHistoryAtomically()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        // Start from this migration as the newest applied one; later migrations have their own Down tests.
        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Current);
        var id = Guid.NewGuid(); await fixture.ExecuteAsync(FillInsert(fixture.StudentId, id));
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_attempt(issued_question_id,result,filled_letters,elapsed_ms,rating,answered_at,local_date)
            VALUES ('{id}',2,'["A","c"]',50,1,now(),'2026-10-16');
            """);
        var before = await fixture.FingerprintAsync(); var shape = await ShapeAsync(fixture); var history = await HistoryAsync(fixture);
        await using (var context = fixture.Context())
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => context.Database.GetService<IMigrator>().MigrateAsync(Previous));
            Assert.Equal("Fill-letter questions prevent schema downgrade.", error.MessageText);
        }
        Assert.Equal(before, await fixture.FingerprintAsync()); Assert.Equal(shape, await ShapeAsync(fixture)); Assert.Equal(history, await HistoryAsync(fixture));
    }

    [Fact]
    public async Task WriterCommittingBeforeDownLockIsObservedByTheGuard()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await using var writer = fixture.Context(); await using var transaction = await writer.Database.BeginTransactionAsync();
        await writer.Database.ExecuteSqlRawAsync(FillInsert(fixture.StudentId, Guid.NewGuid()));
        await using var down = fixture.Context(); await down.Database.OpenConnectionAsync();
        var pid = ((NpgsqlConnection)down.Database.GetDbConnection()).ProcessID;
        var operation = down.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await WaitForBlockedAsync(fixture, pid);
        await transaction.CommitAsync();
        var error = await Assert.ThrowsAsync<PostgresException>(() => operation);
        Assert.Equal("Fill-letter questions prevent schema downgrade.", error.MessageText);
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_issued_question WHERE direction=3"));
        Assert.Contains(Current, await HistoryAsync(fixture));
    }

    [Fact]
    public async Task DownLockPreventsNewLettersFromSlippingPastTheGuard()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await using var down = fixture.Context(); await using var transaction = await down.Database.BeginTransactionAsync();
        // Run the exact migration command while holding its transaction open, so the competing INSERT is observable.
        await down.Database.ExecuteSqlRawAsync(VocabularyFillLettersSchema.Down);
        await using var writer = fixture.Context(); await writer.Database.OpenConnectionAsync();
        var pid = ((NpgsqlConnection)writer.Database.GetDbConnection()).ProcessID;
        var insert = writer.Database.ExecuteSqlRawAsync(FillInsert(fixture.StudentId, Guid.NewGuid()));
        await WaitForBlockedAsync(fixture, pid); await transaction.CommitAsync();
        var error = await Assert.ThrowsAsync<PostgresException>(() => insert);
        Assert.Equal("42703", error.SqlState); // New fields disappeared before the writer could access the table.
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_issued_question"));
        Assert.Equal("NO", await fixture.ScalarAsync("SELECT is_nullable FROM information_schema.columns WHERE table_name='vocab_issued_question' AND column_name='correct_option_id'"));
    }

    private static async Task WaitForBlockedAsync(FreeReviewFixture fixture, int pid)
    {
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(5))
        {
            if (await fixture.ScalarAsync($"SELECT cardinality(pg_blocking_pids({pid}))") != "0") return;
            await Task.Delay(10);
        }
        Assert.Fail("The competing database command did not wait for the table lock.");
    }

    private static string FillInsert(Guid studentId, Guid id) => $"""
        INSERT INTO vocab_issued_question(id,student_id,kind,word_key,meaning_key,word_id,meaning_id,book_id,direction,prompt,
            options_snapshot,correct_option_id,letter_pattern,answer_word,issued_at,expires_at)
        VALUES ('{id}','{studentId}',2,'word','meaning','private-word','private-meaning','book',3,'meaning',
            NULL,NULL,'["w",null,"r",null]','word',now(),now()+interval '30 minutes');
        """;

    private static Task SeedLegacyAsync(FreeReviewFixture fixture) => fixture.ExecuteAsync($$"""
        INSERT INTO vocab_issued_question(id,student_id,kind,word_key,meaning_key,word_id,meaning_id,book_id,direction,prompt,
            options_snapshot,correct_option_id,issued_at,expires_at,answered_at)
        VALUES ('00000000-0000-0000-0000-000000000002','{{fixture.StudentId}}',2,'WORD ','Meaning','private-word','private-meaning','book',1,'Word  ',
            ' [ { "optionId": "00000000000000000000000000000001", "text": "Meaning \\n" } ] ',
            '00000000-0000-0000-0000-000000000001',now(),now()+interval '30 minutes',now());
        INSERT INTO vocab_attempt(issued_question_id,result,selected_option_id,elapsed_ms,rating,answered_at,local_date)
        VALUES ('00000000-0000-0000-0000-000000000002',1,'00000000-0000-0000-0000-000000000001',123,3,now(),'2026-10-16');
        """);

    private static async Task InitializeTwiceAsync(FreeReviewFixture fixture)
    {
        await using var context = fixture.Context();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
    }

    private static Task<string> LegacyFactsAsync(FreeReviewFixture fixture) => fixture.FingerprintAsync(includeFillLetters: false);
    private static Task<string> HistoryAsync(FreeReviewFixture fixture) => fixture.ScalarAsync("SELECT jsonb_agg(\"MigrationId\" ORDER BY \"MigrationId\")::text FROM \"__EFMigrationsHistory\"");
    private static Task<string> ShapeAsync(FreeReviewFixture fixture) => fixture.ScalarAsync("""
        SELECT jsonb_build_array(
          (SELECT jsonb_agg(table_name||'|'||column_name||'|'||data_type||'|'||is_nullable ORDER BY table_name,ordinal_position)
            FROM information_schema.columns WHERE table_name IN ('vocab_issued_question','vocab_attempt')),
          (SELECT jsonb_agg(conname||'|'||pg_get_constraintdef(oid) ORDER BY conname)
            FROM pg_constraint WHERE conrelid IN ('vocab_issued_question'::regclass,'vocab_attempt'::regclass)))::text
        """);
}
