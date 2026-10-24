using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>The check-in repository reads all plans, completed plan days and reactivation facts of one student only, without writes.</summary>
[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyCheckInPostgresTests
{
    [Fact]
    public async Task ReadsOneStudentsPlansCompletedDatesAndReactivationWithoutWrites()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var other = Guid.NewGuid();
        await fixture.SeedStudentAsync(other);
        var ended = await fixture.PlanAsync(VocabPlanStatus.Ended);
        var active = await fixture.PlanAsync(VocabPlanStatus.Active, "book-B");
        var foreign = Guid.NewGuid();
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_plan(id,student_id,book_id,segments,daily_new_words,controller,status,start_date,total_words,version,created_at,updated_at)
            VALUES ('{foreign}','{other}','book-A','[{"{"}"bookId":"book-A","unitIds":null{"}"}]',5,1,1,'2026-10-01',10,0,now(),now());
            INSERT INTO vocab_plan_day(plan_id,local_date,new_words_target,new_words_learned,due_in_scope,reviewed_in_scope,completed_at,version,created_at,updated_at)
            VALUES ('{ended}','2026-10-05',5,5,'[]','[]',now(),0,now(),now()),
                   ('{active}','2026-10-05',5,5,'[]','[]',now(),0,now(),now()),
                   ('{active}','2026-10-06',5,5,'[]','[]',now(),0,now(),now()),
                   ('{active}','2026-10-07',5,1,'[]','[]',NULL,0,now(),now()),
                   ('{foreign}','2026-10-08',5,5,'[]','[]',now(),0,now(),now());
            INSERT INTO vocab_plan_change(id,plan_id,actor_type,action,created_at)
            VALUES ('{Guid.NewGuid()}','{active}',1,'complete','2026-10-02T10:00:00Z'),
                   ('{Guid.NewGuid()}','{active}',1,'reactivate','2026-10-04T10:00:00Z');
            """);
        var before = await fixture.FingerprintAsync();

        await using var context = fixture.Context();
        var history = await new VocabularyCheckInRepository(context).ReadAsync(fixture.StudentId);

        Assert.True(history.StudentExists);
        Assert.Equal(new[] { ended, active }.OrderBy(id => id), history.Plans.Select(p => p.PlanId).OrderBy(id => id));
        Assert.Equal(new[] { new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 6) }, history.CheckedInDates.OrderBy(d => d));
        var reactivation = history.Plans.Single(p => p.PlanId == active).Reactivation;
        Assert.Equal(DateTimeOffset.Parse("2026-10-02T10:00:00Z"), reactivation!.CompletedAt);
        Assert.Equal(DateTimeOffset.Parse("2026-10-04T10:00:00Z"), reactivation.ReactivatedAt);
        Assert.Null(history.Plans.Single(p => p.PlanId == ended).Reactivation);
        Assert.Equal(before, await fixture.FingerprintAsync());

        await using var missingContext = fixture.Context();
        Assert.False((await new VocabularyCheckInRepository(missingContext).ReadAsync(Guid.NewGuid())).StudentExists);
    }
}
