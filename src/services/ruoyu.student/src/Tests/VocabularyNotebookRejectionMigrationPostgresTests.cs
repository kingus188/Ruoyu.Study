using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// ADR-0027 rejected notebook items: AddVocabularyNotebookRejection adds review_comment and status 3 through EF or
/// startup alone, repairs a stamped table missing the column, keeps existing pending and ready rows, and Down refuses
/// while rejected rows exist. Later migrations (AddVocabularyNotebookRevision) are applied too and stepped back before
/// this migration's Down; their own Down is covered by their own tests.
/// </summary>
[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyNotebookRejectionMigrationPostgresTests
{
    private const string Previous = "20261101000000_AddVocabularyNotebook";
    private const string Current = "20261103000000_AddVocabularyNotebookRejection";

    [Fact]
    public async Task EfUpgradeKeepsExistingItemsAndDownRefusesWhileRejectedItemsExist()
    {
        await using var fresh = await FreeReviewFixture.CreateAsync();
        await InitializeTwiceAsync(fresh);
        var shape = await NotebookShapeAsync(fresh);

        await using var legacy = await PreviousReleaseAsync();
        var oldShape = await NotebookShapeAsync(legacy);
        var before = await ItemsAsync(legacy);
        Assert.DoesNotContain("review_comment", oldShape);

        await using (var context = legacy.Context()) await context.Database.MigrateAsync();
        Assert.Equal(shape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await ItemsAsync(legacy));
        Assert.Equal("2", await legacy.ScalarAsync("SELECT count(*) FROM vocab_notebook_item WHERE review_comment IS NULL"));
        await InitializeTwiceAsync(legacy);
        Assert.Equal(shape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await ItemsAsync(legacy));
        await using (var context = legacy.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Current);
        var currentShape = await NotebookShapeAsync(legacy);
        Assert.Contains("review_comment", currentShape);

        // A rejected row keeps its submission and reason; Down refuses and changes nothing.
        await legacy.ExecuteAsync(Insert(legacy.StudentId, "qwzx", 3, "NULL,NULL,NULL,'sub-r'", "'不是英文单词'"));
        var withRejected = await ItemsAsync(legacy);
        var refused = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await using var context = legacy.Context();
            await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        });
        Assert.Equal("P0001", refused.SqlState);
        Assert.Equal(currentShape, await NotebookShapeAsync(legacy));
        Assert.Equal(withRejected, await ItemsAsync(legacy));
        Assert.Equal("1", await legacy.ScalarAsync($"SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='{Current}'"));

        // Without rejected rows Down restores the previous table and keeps pending and ready rows.
        await legacy.ExecuteAsync("DELETE FROM vocab_notebook_item WHERE status = 3");
        await using (var context = legacy.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        Assert.Equal(oldShape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await ItemsAsync(legacy));
        Assert.Equal("0", await legacy.ScalarAsync($"SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='{Current}'"));
    }

    [Fact]
    public async Task StartupAloneUpgradesThePreviousReleaseAndRepairsAStampedTableMissingTheColumn()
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

        // Stamped with this migration, but the column and new checks are missing: startup converges again.
        await legacy.ExecuteAsync($"""
            ALTER TABLE vocab_notebook_item DROP COLUMN review_comment;
            ALTER TABLE vocab_notebook_item DROP CONSTRAINT "CK_vocab_notebook_item_location";
            ALTER TABLE vocab_notebook_item ADD CONSTRAINT "CK_vocab_notebook_item_location" CHECK ({VocabularyNotebookRejectionSchema.PreviousLocation});
            """);
        Assert.NotEqual(shape, await NotebookShapeAsync(legacy));
        await InitializeTwiceAsync(legacy);
        Assert.Equal(shape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await ItemsAsync(legacy));
    }

    // The database as the previous release left it, with one pending and one ready item.
    private static async Task<FreeReviewFixture> PreviousReleaseAsync()
    {
        var legacy = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = legacy.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await legacy.SeedStudentAsync(legacy.StudentId);
        await legacy.ExecuteAsync(Insert(legacy.StudentId, "serendipity", 2, "NULL,NULL,NULL,'sub-p'", null));
        await legacy.ExecuteAsync(Insert(legacy.StudentId, "apple", 1, "'book','word','meaning',NULL", null));
        return legacy;
    }

    private static string Insert(Guid student, string word, int status, string location, string? comment) =>
        "INSERT INTO vocab_notebook_item (id,student_id,word_key,meaning_key,word,part_of_speech,meaning,status,book_id,word_id,meaning_id,submission_id," +
        "added_by,added_by_teacher_id,added_at,updated_at" + (comment is null ? "" : ",review_comment") + ") VALUES " +
        $"('{Guid.NewGuid()}','{student}','{word}','m','{word}',NULL,'m',{status},{location},1,NULL,'2026-11-01T00:00:00Z','2026-11-01T00:00:00Z'" +
        (comment is null ? "" : "," + comment) + ")";

    private static async Task InitializeTwiceAsync(FreeReviewFixture fixture)
    {
        await using var context = fixture.Context();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
    }

    // The columns the previous release wrote; review_comment is checked separately.
    private static Task<string> ItemsAsync(FreeReviewFixture fixture) => fixture.ScalarAsync("""
        SELECT jsonb_agg(jsonb_build_array(id,student_id,word_key,meaning_key,word,part_of_speech,meaning,status,book_id,word_id,meaning_id,
          submission_id,added_by,added_by_teacher_id,added_at,updated_at) ORDER BY word_key)::text FROM vocab_notebook_item
        """);

    // Columns are compared by name: a repaired review_comment column is added after the later original-text columns.
    private static Task<string> NotebookShapeAsync(FreeReviewFixture fixture) => fixture.ScalarAsync("""
        SELECT jsonb_build_array(
          (SELECT jsonb_agg(column_name||'|'||data_type||'|'||is_nullable ORDER BY column_name)
            FROM information_schema.columns WHERE table_schema='public' AND table_name='vocab_notebook_item' AND left(column_name, 7) <> 'family_'),
          (SELECT jsonb_agg(conname||'|'||pg_get_constraintdef(oid) ORDER BY conname)
            FROM pg_constraint WHERE conrelid=to_regclass('vocab_notebook_item') AND conname NOT IN ('CK_vocab_notebook_item_family','CK_vocab_notebook_item_family_meaning_pair')),
          (SELECT jsonb_agg(indexdef ORDER BY indexname) FROM pg_indexes WHERE tablename='vocab_notebook_item' AND indexname <> 'IX_vocab_notebook_item_family_word'))::text
        """);
}
