using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using static Ruoyu.Study.Student.Domain.Tests.OverviewTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyConsolidationPostgresTests
{
    private static string Script()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "PROJECT.md")))
                return File.ReadAllText(Path.Combine(directory.FullName, "script/ops/consolidate-vocabulary-plans.sql"));
        throw new InvalidOperationException("Repository root was not found.");
    }

    private static async Task SeedDayAsync(FreeReviewFixture fixture, Guid plan, string date, int learned, bool completed)
    {
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_plan_day(plan_id,local_date,new_words_target,new_words_learned,due_in_scope,reviewed_in_scope,
              completed_at,version,created_at,updated_at)
            VALUES('{plan}','{date}',5,{learned},'[]','[]',{(completed ? $"'{date}T12:00:00Z'" : "NULL")},0,now(),now());
            """);
    }

    private static async Task<string> CalendarAsync(FreeReviewFixture fixture)
    {
        await using var db = fixture.Context();
        var service = new VocabularyCheckInService(new VocabularyCheckInRepository(db), new CalendarClock());
        return JsonSerializer.Serialize(await service.GetAsync(fixture.StudentId, new(2026, 10, 16), new(2026, 10, 28)));
    }

    private static async Task<int?> CheckInCountAsync(FreeReviewFixture fixture, Guid plan)
    {
        await using var db = fixture.Context();
        var service = new VocabularyPlanStatsService(new VocabularyPlanStatsRepository(db), new Scope(), new CalendarClock());
        return Assert.Single(await service.GetAsync([plan])).CheckInDays;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConsolidationPreservesCalendarSettingsOriginsAndQuestionsAndIsRepeatableAsync(bool collision)
    {
        await using var f = await FreeReviewFixture.CreateAsync();
        var old = await f.PlanAsync(VocabPlanStatus.Completed);
        var current = await f.PlanAsync(VocabPlanStatus.Active, "book-B");
        await f.ExecuteAsync($"""
            UPDATE vocab_plan SET created_at='2026-10-16T01:00:00Z',updated_at='2026-10-20T10:00:00Z',start_date='2026-10-16' WHERE id='{old}';
            UPDATE vocab_plan SET created_at='2026-10-{(collision ? "16" : "23")}T11:00:00Z',start_date='2026-10-{(collision ? "16" : "23")}' WHERE id='{current}';
            """);
        await SeedDayAsync(f, old, collision ? "2026-10-16" : "2026-10-17", 5, true);
        if (collision) await SeedDayAsync(f, current, "2026-10-16", 0, false);
        await SeedDayAsync(f, current, "2026-10-23", 5, true);
        await f.CardAsync(firstPlan: old);
        var question = await f.QuestionAsync(old);
        var calendar = await CalendarAsync(f);
        var settings = await f.ScalarAsync($"SELECT to_jsonb(p)::text FROM vocab_plan p WHERE id='{current}'");

        await f.ExecuteAsync(Script());
        Assert.Equal(calendar, await CalendarAsync(f));
        Assert.Equal(settings, await f.ScalarAsync($"SELECT to_jsonb(p)::text FROM vocab_plan p WHERE id='{current}'"));
        Assert.Equal("0", await f.ScalarAsync($"SELECT count(*) FROM vocab_plan WHERE id='{old}'"));
        Assert.Equal(current.ToString(), await f.ScalarAsync($"SELECT plan_id FROM vocab_issued_question WHERE id='{question.Id}'"));
        Assert.Equal(old.ToString(), await f.ScalarAsync("SELECT first_learned_plan_id FROM vocab_memory_card"));
        Assert.Equal("1", await f.ScalarAsync($"SELECT count(*) FROM vocab_plan_legacy_history WHERE source_plan_id='{old}' AND target_plan_id='{current}'"));
        Assert.Equal(2, await CheckInCountAsync(f, current));
        var facts = await f.FingerprintAsync();
        await f.ExecuteAsync(Script());
        Assert.Equal(facts, await f.FingerprintAsync());
        Assert.Equal(calendar, await CalendarAsync(f));

        await using var db = f.Context();
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.GetService<IMigrator>().MigrateAsync("20261028000000_AddLegacyListeningCalendar"));
        Assert.Equal("Consolidated vocabulary history prevents schema downgrade.", error.MessageText);
    }

    [Theory]
    [InlineData(VocabPlanStatus.Completed)]
    [InlineData(VocabPlanStatus.Ended)]
    public async Task OnlyLegacySettingsCreateOneCurrentRoutineAndLeaveStudentsWithoutPlansAloneAsync(VocabPlanStatus status)
    {
        await using var f = await FreeReviewFixture.CreateAsync();
        var old = await f.PlanAsync(status);
        var other = Guid.NewGuid();
        await f.SeedStudentAsync(other);
        await f.ExecuteAsync($"UPDATE vocab_plan SET created_at='2026-10-16T01:00:00Z',updated_at='2026-10-20T01:00:00Z' WHERE id='{old}'");
        await SeedDayAsync(f, old, "2026-10-17", 5, true);
        await f.ExecuteAsync(Script());
        Assert.Equal("1", await f.ScalarAsync($"SELECT count(*) FROM vocab_plan WHERE student_id='{f.StudentId}' AND status=1 AND book_id='book-A' AND daily_new_words=5"));
        Assert.Equal("0", await f.ScalarAsync($"SELECT count(*) FROM vocab_plan WHERE student_id='{other}'"));
        var calendar = JsonDocument.Parse(await CalendarAsync(f)).RootElement;
        Assert.Equal(1, calendar.GetProperty("TotalCheckInDays").GetInt32());
        Assert.Equal("2026-10-16", calendar.GetProperty("FirstPlanDate").GetString());
        var current = Guid.Parse(await f.ScalarAsync($"SELECT id FROM vocab_plan WHERE student_id='{f.StudentId}' AND status=1"));
        Assert.Equal(1, await CheckInCountAsync(f, current));
    }

    [Fact]
    public async Task AmbiguousProgressRollsBackTheEntireConsolidationAsync()
    {
        await using var f = await FreeReviewFixture.CreateAsync();
        var old = await f.PlanAsync(VocabPlanStatus.Completed);
        var current = await f.PlanAsync(VocabPlanStatus.Active);
        await SeedDayAsync(f, old, "2026-10-16", 5, true);
        await SeedDayAsync(f, current, "2026-10-16", 3, false);
        var before = await f.FingerprintAsync();
        var error = await Assert.ThrowsAsync<PostgresException>(() => f.ExecuteAsync(Script()));
        Assert.Contains("Conflicting historical progress", error.MessageText);
        Assert.Equal(before, await f.FingerprintAsync());
        Assert.Equal("0", await f.ScalarAsync("SELECT count(*) FROM vocab_plan_legacy_history"));
    }

    private sealed class CalendarClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 10, 28, 4, 0, 0, TimeSpan.Zero);
    }
}
