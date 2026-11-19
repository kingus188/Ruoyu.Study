using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Ruoyu.Study.Student.Database;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>ADR-0027：vocab_notebook_item 只新增一张表；升级、启动补表与 Down 都不改变其他表的数据和结构。</summary>
[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyNotebookMigrationPostgresTests
{
    private const string Previous = "20261030000000_EndReviewOnlyVocabularyPlans";
    private const string Current = "20261101000000_AddVocabularyNotebook";

    [Fact]
    public async Task UpgradeStampedRepairAndDownOnlyTouchTheNotebookTable()
    {
        await using var fresh = await FreeReviewFixture.CreateAsync();
        await InitializeTwiceAsync(fresh);
        var shape = await ShapeAsync(fresh);
        var notebookShape = await NotebookShapeAsync(fresh);
        Assert.NotEqual("null", notebookShape);

        await using var legacy = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = legacy.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await legacy.SeedStudentAsync(legacy.StudentId);
        var before = await FactsAsync(legacy);
        var oldShape = await ShapeAsync(legacy);
        Assert.Equal("null", await NotebookShapeAsync(legacy));

        await using (var context = legacy.Context()) await context.Database.MigrateAsync();
        Assert.Equal(before, await FactsAsync(legacy));
        Assert.Equal(oldShape, await ShapeAsync(legacy));
        Assert.Equal(notebookShape, await NotebookShapeAsync(legacy));
        await InitializeTwiceAsync(legacy);
        Assert.Equal(before, await FactsAsync(legacy));
        Assert.Equal(shape, await ShapeAsync(legacy));
        Assert.Equal(notebookShape, await NotebookShapeAsync(legacy));

        // A database stamped with the migration but missing the table is repaired by startup.
        await legacy.ExecuteAsync("DROP TABLE vocab_notebook_family_source; DROP TABLE vocab_notebook_item");
        await InitializeTwiceAsync(legacy);
        Assert.Equal(notebookShape, await NotebookShapeAsync(legacy));
        Assert.Equal(before, await FactsAsync(legacy));
        Assert.Equal("1", await legacy.ScalarAsync($"SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='{Current}'"));

        // Down drops only the notebook, together with its items; startup convergence of other tables stays.
        await legacy.ExecuteAsync($"""
            INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{legacy.StudentId}','apple','苹果','apple',NULL,'苹果',2,NULL,NULL,NULL,'s',1,NULL,now(),now())
            """);
        await using (var context = legacy.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        Assert.Equal(before, await FactsAsync(legacy));
        Assert.Equal(shape, await ShapeAsync(legacy));
        Assert.Equal("null", await NotebookShapeAsync(legacy));
    }

    [Fact]
    public async Task StartupAloneUpgradesThePreviousReleaseDatabase()
    {
        await using var fresh = await FreeReviewFixture.CreateAsync();
        await InitializeTwiceAsync(fresh);
        await using var legacy = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = legacy.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await legacy.SeedStudentAsync(legacy.StudentId);
        var before = await FactsAsync(legacy);

        await InitializeTwiceAsync(legacy);

        Assert.Equal(before, await FactsAsync(legacy));
        Assert.Equal(await ShapeAsync(fresh), await ShapeAsync(legacy));
        Assert.Equal(await NotebookShapeAsync(fresh), await NotebookShapeAsync(legacy));
        Assert.Equal("1", await legacy.ScalarAsync($"SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='{Current}'"));
    }

    private static async Task InitializeTwiceAsync(FreeReviewFixture fixture)
    {
        await using var context = fixture.Context();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
    }

    private static async Task<string> FactsAsync(FreeReviewFixture fixture) =>
        await fixture.FingerprintAsync() + await fixture.ScalarAsync("SELECT jsonb_agg(to_jsonb(x) ORDER BY id)::text FROM student_profile x");

    // Every table except the notebook: columns, constraints and indexes.
    // Exclude the notebook and schema owned by later migrations, which comes and goes with the migration target.
    private static Task<string> ShapeAsync(FreeReviewFixture fixture) => fixture.ScalarAsync("""
        SELECT jsonb_build_array(
          (SELECT jsonb_agg(table_name||'|'||column_name||'|'||data_type||'|'||is_nullable||'|'||coalesce(column_default,'') ORDER BY table_name,ordinal_position)
            FROM information_schema.columns WHERE table_schema='public' AND table_name NOT IN ('vocab_notebook_item','vocab_notebook_family_source','login_quote','storage_reference_snapshot','learning_destination','learning_student_route','learning_delete_outbox')
                AND NOT (table_name='vocab_issued_question' AND column_name IN ('anchor_word','part_of_speech','relation_type',
                    'family_source_word','family_source_relation_type','family_source_direction'))),
          (SELECT jsonb_agg(conrelid::regclass::text||'|'||conname||'|'||pg_get_constraintdef(oid) ORDER BY conrelid::regclass::text,conname)
            FROM pg_constraint WHERE connamespace='public'::regnamespace AND conrelid<>0 AND conrelid::regclass::text NOT IN ('vocab_notebook_item','vocab_notebook_family_source','login_quote','storage_reference_snapshot','learning_destination','learning_student_route','learning_delete_outbox')
                AND NOT (conrelid='vocab_issued_question'::regclass AND conname IN ('CK_vocab_issued_question_answer_shape','CK_vocab_issued_question_family_hint'))),
          (SELECT jsonb_agg(indexdef ORDER BY indexname) FROM pg_indexes WHERE schemaname='public' AND tablename NOT IN ('vocab_notebook_item','vocab_notebook_family_source','login_quote','storage_reference_snapshot','learning_destination','learning_student_route','learning_delete_outbox')))::text
        """);

    private static Task<string> NotebookShapeAsync(FreeReviewFixture fixture) => fixture.ScalarAsync("""
        SELECT CASE WHEN to_regclass('vocab_notebook_item') IS NULL THEN 'null' ELSE jsonb_build_array(
          (SELECT jsonb_agg(column_name||'|'||data_type||'|'||is_nullable ORDER BY ordinal_position)
            FROM information_schema.columns WHERE table_schema='public' AND table_name='vocab_notebook_item'),
          (SELECT jsonb_agg(conname||'|'||pg_get_constraintdef(oid) ORDER BY conname)
            FROM pg_constraint WHERE conrelid=to_regclass('vocab_notebook_item')),
          (SELECT jsonb_agg(indexdef ORDER BY indexname) FROM pg_indexes WHERE tablename='vocab_notebook_item'))::text END
        """);
}
