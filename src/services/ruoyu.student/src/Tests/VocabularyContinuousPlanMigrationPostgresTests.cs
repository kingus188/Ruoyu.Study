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

/// <summary>
/// ADR-0019 continuous plans on PostgreSQL: existing book_id / unit_ids become one segment, the one-time
/// reactivation follows end-to-end scenario 27, repeated startup never reactivates again, the stats snapshot
/// reads the complete/reactivate gap (scenario 28), and Down refuses to drop multi-book scopes.
/// </summary>
[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyContinuousPlanMigrationPostgresTests
{
    private const string Previous = "20261016000000_AddVocabularyFillLetters";
    private const string Current = "20261024000000_AddVocabularyContinuousPlans";

    [Fact]
    public async Task MigrationConvertsScopesAndReactivatesOnlyLatestCompletedPlansWithoutActive()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        Guid s1 = Guid.NewGuid(), s2 = Guid.NewGuid(), s3 = Guid.NewGuid(), s4 = Guid.NewGuid();
        foreach (var student in new[] { s1, s2, s3, s4 }) await fixture.SeedStudentAsync(student);

        // S1: latest finished plan is Completed and no Active plan → reactivated (older Completed stays).
        var s1Old = await InsertAsync(fixture, s1, 2, "2026-09-01T00:00:00Z", "book-Z", null);
        var s1Plan = await InsertAsync(fixture, s1, 2, "2026-10-01T10:00:00Z", "book-A", """["u1","u2"]""", teacher: true);
        await CompleteChangeAsync(fixture, s1Plan, "2026-10-01T10:00:00Z");
        // S2: has an Active plan → its Completed plan stays Completed.
        await InsertAsync(fixture, s2, 1, "2026-10-05T00:00:00Z", "book-A", null);
        var s2Completed = await InsertAsync(fixture, s2, 2, "2026-10-02T00:00:00Z", "book-B", null);
        // S3: Completed first, then an Ended plan → not reactivated.
        var s3Completed = await InsertAsync(fixture, s3, 2, "2026-10-01T00:00:00Z", "book-A", null);
        await InsertAsync(fixture, s3, 3, "2026-10-03T00:00:00Z", "book-B", null);
        // S4: Ended first, then Completed → the Completed one is the latest finished plan.
        await InsertAsync(fixture, s4, 3, "2026-09-01T00:00:00Z", "book-A", null);
        var s4Completed = await InsertAsync(fixture, s4, 2, "2026-10-01T00:00:00Z", "book-B", null);

        await using (var context = fixture.Context()) await context.Database.MigrateAsync();

        Assert.Equal("1", await fixture.ScalarAsync($"SELECT status FROM vocab_plan WHERE id='{s1Plan}'"));
        Assert.Equal("1", await fixture.ScalarAsync($"SELECT version FROM vocab_plan WHERE id='{s1Plan}'"));
        Assert.Equal("2", await fixture.ScalarAsync($"SELECT status FROM vocab_plan WHERE id='{s1Old}'"));
        Assert.Equal("2", await fixture.ScalarAsync($"SELECT status FROM vocab_plan WHERE id='{s2Completed}'"));
        Assert.Equal("2", await fixture.ScalarAsync($"SELECT status FROM vocab_plan WHERE id='{s3Completed}'"));
        Assert.Equal("1", await fixture.ScalarAsync($"SELECT status FROM vocab_plan WHERE id='{s4Completed}'"));
        Assert.Equal("2", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_change WHERE action='reactivate'"));
        Assert.Equal("1|Completed|Active|Teacher", await fixture.ScalarAsync($"""
            SELECT actor_type || '|' || (before_values::json->>'status') || '|' || (after_values::json->>'status')
                || '|' || (after_values::json->>'controller')
            FROM vocab_plan_change WHERE plan_id='{s1Plan}' AND action='reactivate'
            """));
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan WHERE segments IS NULL"));

        await using (var context = fixture.Context())
        {
            var plan = (await new VocabPlanRepository(context).FindActiveByStudentAsync(s1))!;
            Assert.Equal(s1Plan, plan.Id);
            var segment = Assert.Single(plan.Segments);
            Assert.Equal("book-A", segment.BookId);
            Assert.Equal(["u1", "u2"], segment.UnitIds!);
            Assert.Equal("book-A", plan.BookId);
        }

        // Repeated startup keeps the one-time reactivation one-time (the S3 Completed plan stays Completed).
        await using (var a = fixture.Context()) await using (var b = fixture.Context())
            await Task.WhenAll(DatabaseInitializer.InitializeAsync(a, NullLoggerFactory.Instance), DatabaseInitializer.InitializeAsync(b, NullLoggerFactory.Instance));
        Assert.Equal("2", await fixture.ScalarAsync("SELECT count(*) FROM vocab_plan_change WHERE action='reactivate'"));
        Assert.Equal("2", await fixture.ScalarAsync($"SELECT status FROM vocab_plan WHERE id='{s3Completed}'"));
        Assert.Equal("1", await fixture.ScalarAsync($"SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='{Current}'"));

        // The stats snapshot reads the complete → reactivate gap of the reactivated plan only.
        await using (var context = fixture.Context())
        await using (var snapshot = await new VocabularyPlanStatsRepository(context).OpenAsync([s1Plan, s4Completed]))
        {
            var reactivation = Assert.Single(snapshot.Reactivations);
            Assert.Equal(s1Plan, reactivation.Key);
            Assert.Equal(DateTimeOffset.Parse("2026-10-01T10:00:00Z"), reactivation.Value.CompletedAt);
            Assert.True(reactivation.Value.ReactivatedAt > reactivation.Value.CompletedAt);
        }
    }

    [Fact]
    public async Task StampedDatabaseWithoutSegmentsIsRepairedByStartupWithoutReactivation()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var completed = await InsertAsync(fixture, fixture.StudentId, 2, "2026-10-01T00:00:00Z", "book-A", """["u3"]""", segments: true);
        await fixture.ExecuteAsync("""
            ALTER TABLE vocab_plan DROP COLUMN segments;
            ALTER TABLE vocab_plan_day DROP COLUMN new_words_exhausted;
            """);

        await using (var context = fixture.Context()) await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);

        Assert.Equal("""[{"bookId" : "book-A", "unitIds" : ["u3"]}]""", await fixture.ScalarAsync($"SELECT segments FROM vocab_plan WHERE id='{completed}'"));
        Assert.Equal("NO", await fixture.ScalarAsync("SELECT is_nullable FROM information_schema.columns WHERE table_name='vocab_plan' AND column_name='segments'"));
        Assert.Equal("false", await fixture.ScalarAsync("SELECT column_default FROM information_schema.columns WHERE table_name='vocab_plan_day' AND column_name='new_words_exhausted'"));
        // Startup repair only fixes the shape; the one-time reactivation belongs to the migration.
        Assert.Equal("2", await fixture.ScalarAsync($"SELECT status FROM vocab_plan WHERE id='{completed}'"));
    }

    [Fact]
    public async Task DownRefusesMultiBookScopesAndOtherwiseDropsOnlyNewColumns()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await InsertAsync(fixture, fixture.StudentId, 1, "2026-10-01T00:00:00Z", "book-A", null, segments: true);
        await fixture.ExecuteAsync($"""UPDATE vocab_plan SET segments='[{"{"}"bookId":"book-A","unitIds":null{"}"},{"{"}"bookId":"book-B","unitIds":null{"}"}]' WHERE id='{plan}'""");

        await using (var context = fixture.Context())
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => context.Database.GetService<IMigrator>().MigrateAsync(Previous));
            Assert.Equal("Multi-book vocabulary plans prevent schema downgrade.", error.MessageText);
        }
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE table_name='vocab_plan' AND column_name='segments'"));

        await fixture.ExecuteAsync($"""UPDATE vocab_plan SET segments='[{"{"}"bookId":"book-A","unitIds":null{"}"}]' WHERE id='{plan}'""");
        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE column_name IN ('segments','new_words_exhausted')"));
        Assert.Equal("book-A", await fixture.ScalarAsync($"SELECT book_id FROM vocab_plan WHERE id='{plan}'"));
    }

    private static async Task<Guid> InsertAsync(FreeReviewFixture fixture, Guid student, int status, string updatedAt,
        string book, string? unitIds, bool teacher = false, bool segments = false)
    {
        var id = Guid.NewGuid();
        var units = unitIds is null ? "NULL" : $"'{unitIds}'";
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_plan(id,student_id,book_id,unit_ids,daily_new_words,controller,controller_teacher_id,status,start_date,
                total_words,version,created_at,updated_at{(segments ? ",segments" : "")})
            VALUES ('{id}','{student}','{book}',{units},10,{(teacher ? 2 : 1)},{(teacher ? $"'{Guid.NewGuid()}'" : "NULL")},{status},
                '2026-08-01',30,0,'2026-08-01T00:00:00Z','{updatedAt}'{(segments ? $",'[{{\"bookId\":\"{book}\",\"unitIds\":{unitIds ?? "null"}}}]'" : "")});
            """);
        return id;
    }

    private static Task CompleteChangeAsync(FreeReviewFixture fixture, Guid plan, string at) => fixture.ExecuteAsync($"""
        INSERT INTO vocab_plan_change(id,plan_id,actor_type,action,before_values,after_values,created_at)
        VALUES ('{Guid.NewGuid()}','{plan}',1,'complete','{"{}"}','{"{}"}','{at}');
        """);
}
