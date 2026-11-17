using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// ADR-0027 revised notebook items: AddVocabularyNotebookRevision adds the original-text columns and checks through EF
/// or startup alone, repairs a stamped table missing them, keeps existing ready, pending and rejected rows without a
/// backfill, enforces the new checks, and Down refuses while revised rows exist.
/// </summary>
[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyNotebookRevisionMigrationPostgresTests
{
    private const string Previous = "20261103000000_AddVocabularyNotebookRejection";
    private const string Current = "20261103010000_AddVocabularyNotebookRevision";
    private const string Original = "original_word,original_part_of_speech,original_meaning";

    [Fact]
    public async Task EfUpgradeKeepsExistingItemsEnforcesTheChecksAndDownRefusesWhileRevisedItemsExist()
    {
        await using var fresh = await FreeReviewFixture.CreateAsync();
        await InitializeTwiceAsync(fresh);
        var shape = await NotebookShapeAsync(fresh);

        await using var legacy = await PreviousReleaseAsync();
        var oldShape = await NotebookShapeAsync(legacy);
        var before = await ItemsAsync(legacy);
        Assert.DoesNotContain("original_word", oldShape);

        await using (var context = legacy.Context()) await context.Database.MigrateAsync();
        Assert.Equal(shape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await ItemsAsync(legacy));
        Assert.Equal("3", await legacy.ScalarAsync(
            "SELECT count(*) FROM vocab_notebook_item WHERE original_word IS NULL AND original_part_of_speech IS NULL AND original_meaning IS NULL"));
        await InitializeTwiceAsync(legacy);
        Assert.Equal(shape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await ItemsAsync(legacy));

        // The new checks: only a ready item carries original text (word and meaning required) and may carry a note.
        var student = legacy.StudentId;
        await AssertViolationAsync(legacy, Insert(student, "w1", 2, Pending, null, "'w','n.','m'"));
        await AssertViolationAsync(legacy, Insert(student, "w2", 3, Pending, "'reason'", "'w',NULL,'m'"));
        await AssertViolationAsync(legacy, Insert(student, "w3", 1, Ready, null, "'w',NULL,NULL"));
        await AssertViolationAsync(legacy, Insert(student, "w4", 1, Ready, null, "NULL,'n.',NULL"));
        await AssertViolationAsync(legacy, Insert(student, "w5", 1, Ready, "'note'", null));
        await legacy.ExecuteAsync(Insert(student, "zeal", 1, Ready, "'改为常用释义'", "'zeal','n.','热情心'"));
        await legacy.ExecuteAsync(Insert(student, "calm", 1, Ready, null, "'calm',NULL,'平静的'"));
        var withRevised = await ItemsAsync(legacy);

        // Down refuses and changes nothing while revised rows exist.
        var refused = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await using var context = legacy.Context();
            await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        });
        Assert.Equal("P0001", refused.SqlState);
        Assert.Equal(shape, await NotebookShapeAsync(legacy));
        Assert.Equal(withRevised, await ItemsAsync(legacy));
        Assert.Equal("1", await legacy.ScalarAsync($"SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='{Current}'"));

        // Without revised rows Down restores the previous table and keeps the other rows.
        await legacy.ExecuteAsync("DELETE FROM vocab_notebook_item WHERE original_word IS NOT NULL");
        await using (var context = legacy.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        Assert.Equal(oldShape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await ItemsAsync(legacy));
        Assert.Equal("0", await legacy.ScalarAsync($"SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='{Current}'"));
    }

    [Fact]
    public async Task StartupAloneUpgradesThePreviousReleaseAndRepairsAStampedTableMissingTheColumns()
    {
        await using var fresh = await FreeReviewFixture.CreateAsync();
        await InitializeTwiceAsync(fresh);
        var shape = await NotebookShapeAsync(fresh);
        await using var legacy = await PreviousReleaseAsync();
        var before = await ItemsAsync(legacy);

        await InitializeTwiceAsync(legacy);

        Assert.Equal(shape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await ItemsAsync(legacy));
        Assert.Equal("1", await legacy.ScalarAsync($"SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='{Current}'"));

        // Stamped with this migration, but the columns and checks are as the previous release left them: startup converges again.
        await legacy.ExecuteAsync($"""
            ALTER TABLE vocab_notebook_item DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_original";
            ALTER TABLE vocab_notebook_item DROP CONSTRAINT IF EXISTS "CK_vocab_notebook_item_review_comment";
            ALTER TABLE vocab_notebook_item DROP COLUMN original_word, DROP COLUMN original_part_of_speech, DROP COLUMN original_meaning;
            ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_review_comment" CHECK ({VocabularyNotebookRejectionSchema.ReviewComment});
            """);
        Assert.NotEqual(shape, await NotebookShapeAsync(legacy));
        await InitializeTwiceAsync(legacy);
        Assert.Equal(shape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await ItemsAsync(legacy));

        // Columns present but the previous review_comment check restored: startup replaces only that check.
        await legacy.ExecuteAsync($"""
            ALTER TABLE vocab_notebook_item DROP CONSTRAINT "CK_vocab_notebook_item_review_comment";
            ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_review_comment" CHECK ({VocabularyNotebookRejectionSchema.ReviewComment});
            """);
        Assert.NotEqual(shape, await NotebookShapeAsync(legacy));
        await InitializeTwiceAsync(legacy);
        Assert.Equal(shape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await ItemsAsync(legacy));
    }

    private const string Ready = "'book','word','meaning',NULL";
    private const string Pending = "NULL,NULL,NULL,'sub'";

    // The database as the previous release left it, with one ready, one pending and one rejected item.
    private static async Task<FreeReviewFixture> PreviousReleaseAsync()
    {
        var legacy = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = legacy.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await legacy.SeedStudentAsync(legacy.StudentId);
        await legacy.ExecuteAsync(Insert(legacy.StudentId, "apple", 1, Ready, null, null));
        await legacy.ExecuteAsync(Insert(legacy.StudentId, "serendipity", 2, "NULL,NULL,NULL,'sub-p'", null, null));
        await legacy.ExecuteAsync(Insert(legacy.StudentId, "qwzx", 3, "NULL,NULL,NULL,'sub-r'", "'不是英文单词'", null));
        return legacy;
    }

    private static string Insert(Guid student, string word, int status, string location, string? comment, string? original) =>
        "INSERT INTO vocab_notebook_item (id,student_id,word_key,meaning_key,word,part_of_speech,meaning,status,book_id,word_id,meaning_id,submission_id," +
        "added_by,added_by_teacher_id,added_at,updated_at,review_comment" + (original is null ? "" : "," + Original) + ") VALUES " +
        $"('{Guid.NewGuid()}','{student}','{word}','m','{word}',NULL,'m',{status},{location},1,NULL,'2026-11-03T00:00:00Z','2026-11-03T00:00:00Z'," +
        (comment ?? "NULL") + (original is null ? "" : "," + original) + ")";

    private static async Task AssertViolationAsync(FreeReviewFixture fixture, string sql)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() => fixture.ExecuteAsync(sql));
        Assert.Equal("23514", error.SqlState);
    }

    private static async Task InitializeTwiceAsync(FreeReviewFixture fixture)
    {
        await using var context = fixture.Context();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
    }

    // The columns the previous release wrote; the original-text columns are checked separately.
    private static Task<string> ItemsAsync(FreeReviewFixture fixture) => fixture.ScalarAsync("""
        SELECT jsonb_agg(jsonb_build_array(id,student_id,word_key,meaning_key,word,part_of_speech,meaning,status,book_id,word_id,meaning_id,
          submission_id,added_by,added_by_teacher_id,added_at,updated_at,review_comment) ORDER BY word_key)::text FROM vocab_notebook_item
        """);

    private static Task<string> NotebookShapeAsync(FreeReviewFixture fixture) => fixture.ScalarAsync("""
        SELECT jsonb_build_array(
          (SELECT jsonb_agg(column_name||'|'||data_type||'|'||is_nullable ORDER BY ordinal_position)
            FROM information_schema.columns WHERE table_schema='public' AND table_name='vocab_notebook_item' AND left(column_name, 7) <> 'family_'),
          (SELECT jsonb_agg(conname||'|'||pg_get_constraintdef(oid) ORDER BY conname)
            FROM pg_constraint WHERE conrelid=to_regclass('vocab_notebook_item') AND conname NOT IN ('CK_vocab_notebook_item_family','CK_vocab_notebook_item_family_meaning_pair')),
          (SELECT jsonb_agg(indexdef ORDER BY indexname) FROM pg_indexes WHERE tablename='vocab_notebook_item' AND indexname <> 'IX_vocab_notebook_item_family_word'))::text
        """);
}
