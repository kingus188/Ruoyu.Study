using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Domain.Models;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyFreeReviewMigrationPostgresTests
{
    private const string Previous = "20261011030000_AddVocabularyReviewState";

    [Fact]
    public async Task StartupKeepsRetiredVocabularyTablesAbsentAndRepairsOtherTables()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await fixture.ExecuteAsync("""
            CREATE TABLE learning_history_retirement (singleton boolean PRIMARY KEY);
            DROP TABLE vocab_attempt, vocab_issued_question, vocab_memory_card, vocab_review_log,
                vocab_plan_change, vocab_plan_day, vocab_plan, vocab_notebook_family_source,
                vocab_notebook_item, vocab_plan_legacy_history, student_open_subjects;
            """);
        await using var context = fixture.Context();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        Assert.Equal("0", await fixture.ScalarAsync(
            "SELECT count(*) FROM pg_tables WHERE schemaname='public' AND left(tablename,6)='vocab_'"));
        Assert.Equal("1", await fixture.ScalarAsync(
            "SELECT count(*) FROM pg_tables WHERE schemaname='public' AND tablename='student_open_subjects'"));
    }

    [Fact]
    public async Task LegacyUpgradeAndEmptyControlledDownPreserveAllExistingFacts()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await fixture.SeedStudentAsync(fixture.StudentId);
        var plan = await fixture.LegacyPlanAsync(VocabPlanStatus.Ended); await fixture.CardAsync(firstPlan: plan);
        // Use the actual legacy columns; current EF entities also contain later migrations' fields.
        var questionId = Guid.NewGuid();
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_issued_question(id,student_id,plan_id,kind,word_key,meaning_key,word_id,meaning_id,book_id,
                direction,prompt,options_snapshot,correct_option_id,issued_at,expires_at,answered_at)
            VALUES ('{questionId}','{fixture.StudentId}','{plan}',2,'take a','meaning','word','meaning','book',1,'take a',
                '[]','00000000-0000-0000-0000-000000000001',now(),now()+interval '30 minutes',now());
            INSERT INTO vocab_attempt(issued_question_id,result,elapsed_ms,rating,answered_at,local_date)
            VALUES ('{questionId}',3,100,1,now(),'2026-10-11');
            """);
        var before = await fixture.FingerprintAsync(includeFillLetters: false);
        await using (var context = fixture.Context()) await context.Database.MigrateAsync();
        Assert.Equal(before, await fixture.FingerprintAsync(includeFillLetters: false)); Assert.Equal("YES", await NullableAsync(fixture));
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM pg_constraint WHERE conname='CK_vocab_issued_question_free_review'"));
        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        Assert.Equal(before, await fixture.FingerprintAsync(includeFillLetters: false)); Assert.Equal("NO", await NullableAsync(fixture));
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM pg_constraint WHERE conname='CK_vocab_issued_question_free_review'"));
        await using (var context = fixture.Context()) await context.Database.MigrateAsync();
        Assert.Equal(before, await fixture.FingerprintAsync(includeFillLetters: false));
    }

    [Fact]
    public async Task FreshEmptyStampedNotNullAndMissingTablesConvergeWithConcurrentStartup()
    {
        await using var fresh = await FreeReviewFixture.CreateAsync(); var shape = await ShapeAsync(fresh);
        await using var empty = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = empty.Context()) await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        Assert.Equal(shape, await ShapeAsync(empty));
        await fresh.ExecuteAsync("ALTER TABLE vocab_issued_question DROP CONSTRAINT \"CK_vocab_issued_question_free_review\"; ALTER TABLE vocab_issued_question ALTER COLUMN plan_id SET NOT NULL;");
        await using (var a = fresh.Context()) await using (var b = fresh.Context())
            await Task.WhenAll(DatabaseInitializer.InitializeAsync(a, NullLoggerFactory.Instance), DatabaseInitializer.InitializeAsync(b, NullLoggerFactory.Instance));
        Assert.Equal(shape, await ShapeAsync(fresh));
        await fresh.ExecuteAsync("DROP TABLE vocab_attempt; DROP TABLE vocab_issued_question;");
        await using (var context = fresh.Context())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        }
        Assert.Equal(shape, await ShapeAsync(fresh));
    }

    [Fact]
    public async Task DatabaseCheckForeignKeysAndCascadesEnforceFreeReviewOwnership()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); var plan = await fixture.PlanAsync(VocabPlanStatus.Ended);
        await fixture.CardAsync(firstPlan: plan);
        var q = await fixture.QuestionAsync(null, answered: false, issued: DateTimeOffset.UtcNow);
        await using (var context = fixture.Context()) await fixture.Service(context).AnswerAsync(q.Id, fixture.StudentId, null, true, 100, FreeReviewFixture.Day);
        var before = await fixture.FingerprintAsync();
        var check = await Assert.ThrowsAsync<PostgresException>(() => fixture.ExecuteAsync($"UPDATE vocab_issued_question SET kind=1 WHERE id='{q.Id}'")); Assert.Equal("23514", check.SqlState);
        check = await Assert.ThrowsAsync<PostgresException>(() => fixture.ExecuteAsync($"UPDATE vocab_issued_question SET kind=3 WHERE id='{q.Id}'")); Assert.Equal("23514", check.SqlState);
        var fk = await Assert.ThrowsAsync<PostgresException>(() => fixture.ExecuteAsync($"UPDATE vocab_issued_question SET plan_id='{Guid.NewGuid()}' WHERE id='{q.Id}'")); Assert.Equal("23503", fk.SqlState);
        Assert.Equal(before, await fixture.FingerprintAsync());
        await fixture.QuestionAsync(plan, word: "planned", meaning: "m");
        await fixture.ExecuteAsync($"DELETE FROM vocab_plan WHERE id='{plan}'");
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_issued_question")); Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_attempt"));
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_memory_card")); Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_review_log"));
        await fixture.ExecuteAsync($"DELETE FROM student_profile WHERE id='{fixture.StudentId}'");
        foreach (var table in new[] { "vocab_issued_question", "vocab_attempt", "vocab_memory_card", "vocab_review_log", "vocab_plan", "vocab_plan_day", "vocab_plan_change" })
            Assert.Equal("0", await fixture.ScalarAsync($"SELECT count(*) FROM {table}"));
    }

    [Fact]
    public async Task DownWithNullRefusesAndRetainsDataSchemaAndHistory()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(); await fixture.CardAsync();
        var q = await fixture.QuestionAsync(null, answered: false, issued: DateTimeOffset.UtcNow);
        await using (var context = fixture.Context()) await fixture.Service(context).AnswerAsync(q.Id, fixture.StudentId, null, true, 100, FreeReviewFixture.Day);
        // Isolate this older migration: later independent Down migrations commit before its guard runs.
        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync("20261011040000_AddVocabularyFreeReviews");
        var before = await fixture.FingerprintAsync(); var shape = await ShapeAsync(fixture);
        var history = await fixture.ScalarAsync("SELECT jsonb_agg(\"MigrationId\" ORDER BY \"MigrationId\")::text FROM \"__EFMigrationsHistory\"");
        await using (var context = fixture.Context())
        {
            var failure = await Assert.ThrowsAsync<PostgresException>(() => context.Database.GetService<IMigrator>().MigrateAsync(Previous));
            Assert.Equal("Free review questions prevent schema downgrade.", failure.MessageText);
        }
        Assert.Equal(before, await fixture.FingerprintAsync()); Assert.Equal(shape, await ShapeAsync(fixture));
        Assert.Equal(history, await fixture.ScalarAsync("SELECT jsonb_agg(\"MigrationId\" ORDER BY \"MigrationId\")::text FROM \"__EFMigrationsHistory\""));
    }

    private static Task<string> NullableAsync(FreeReviewFixture fixture) => fixture.ScalarAsync("SELECT is_nullable FROM information_schema.columns WHERE table_name='vocab_issued_question' AND column_name='plan_id'");
    private static Task<string> ShapeAsync(FreeReviewFixture fixture) => fixture.ScalarAsync("""
        SELECT jsonb_build_array(
         (SELECT jsonb_agg(column_name || '|' || data_type || '|' || is_nullable ORDER BY ordinal_position) FROM information_schema.columns WHERE table_name='vocab_issued_question'),
         (SELECT jsonb_agg(conname || '|' || pg_get_constraintdef(oid) ORDER BY conname) FROM pg_constraint WHERE conrelid='vocab_issued_question'::regclass))::text
        """);
}
