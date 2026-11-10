using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Domain.Repositories;
using Xunit;
using Xunit.Abstractions;
using static Ruoyu.Study.Student.Domain.Tests.OverviewTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyWordListPostgresTests(ITestOutputHelper output)
{
    private static VocabularyWordListService Service(StudentDbContext context) =>
        new(new VocabularyWordListRepository(context), Memory(), new Clock());

    private static MemoryCardEntity Card(Guid student, string word, string meaning, double stability, DateTimeOffset due) => new()
    { StudentId = student, WordKey = word, MeaningKey = meaning, Stability = stability, Difficulty = 5, State = 2,
        DueAt = due, LastReviewedAt = Now.AddDays(-1), FirstLearnedAt = Now.AddDays(-40), Version = 1, Reps = 6, Lapses = 1 };

    private static VocabIssuedQuestionEntity Question(Guid student, string word, string meaning, string prompt, string answer, DateTimeOffset issued)
    {
        var correct = Guid.NewGuid();
        return new VocabIssuedQuestionEntity { Id = Guid.NewGuid(), StudentId = student, WordKey = word, MeaningKey = meaning,
            WordId = "private-word", MeaningId = "private-meaning", BookId = "book", Kind = 2, Direction = 1, Prompt = prompt,
            CorrectOptionId = correct, OptionsSnapshot = JsonSerializer.Serialize(new[] { new { optionId = correct, text = answer } }),
            IssuedAt = issued, ExpiresAt = issued.AddMinutes(30) };
    }

    [Fact]
    public async Task ReadsOnlyThisStudentsCardsWithLatestSnapshotTextAndWritesNothing()
    {
        await using var fixture = await ErrorProneDatabase.CreateAsync();
        var other = Guid.NewGuid();
        await fixture.ExecuteAsync($"INSERT INTO student_profile(id,name,grade,created_at,updated_at) VALUES ('{other}','other',3,now(),now())");
        await using (var seed = fixture.Context())
        {
            seed.MemoryCards.AddRange(
                Card(fixture.StudentId, "light", "lamp", 30, Now.AddDays(5)),
                Card(fixture.StudentId, "light", "heavy", 2, Now.AddDays(-1)),
                Card(fixture.StudentId, "apple", "fruit", 3, Now.AddDays(1)),
                Card(other, "secret", "m", 30, Now.AddDays(-1)));
            seed.VocabIssuedQuestions.AddRange(
                Question(fixture.StudentId, "light", "lamp", "light", "n. old", Now.AddDays(-9)),
                Question(fixture.StudentId, "light", "lamp", "light", "n. 灯", Now.AddDays(-2)),
                Question(fixture.StudentId, "light", "heavy", "light", "adj. 轻的", Now.AddDays(-2)),
                Question(fixture.StudentId, "light", "lamp", "light", "future", Now.AddDays(1)));
            await seed.SaveChangesAsync();
        }
        var before = await fixture.FingerprintAsync();
        await using var context = fixture.Context();
        var mastered = await Service(context).GetAsync(fixture.StudentId, VocabularyWordList.MasteredView, null);
        Assert.NotNull(mastered);
        Assert.Equal(new VocabularyWordList.CountsDto(1, 1), mastered.Counts);
        var light = Assert.Single(mastered.Items);
        Assert.Equal("light", light.Word);
        Assert.Equal(new[] { "n. 灯", "adj. 轻的" }, light.Meanings.Select(meaning => meaning.Meaning));
        Assert.Equal((6, 1), (light.Meanings[0].Reps, light.Meanings[0].Lapses));
        var due = await Service(context).GetAsync(fixture.StudentId, VocabularyWordList.DueView, null);
        Assert.NotNull(due);
        Assert.Equal("heavy", Assert.Single(Assert.Single(due.Items).Meanings).MeaningKey);
        Assert.Null(await Service(context).GetAsync(Guid.NewGuid(), VocabularyWordList.DueView, null));
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task ColdAndFiveWarmCompleteHttpWith5000Cards15000QuestionsStayUnder500ms()
    {
        await using var fixture = await ErrorProneDatabase.CreateAsync();
        // 5000 cards: 3000 mastered (stability 100), 2000 learning; 1500 due before the fixed clock. Three questions per card.
        await fixture.ExecuteAsync($$"""
            INSERT INTO vocab_memory_card(student_id,word_key,meaning_key,state,stability,difficulty,due_at,reps,lapses,last_reviewed_at,first_learned_at,version)
            SELECT '{{fixture.StudentId}}','word-'||lpad(i::text,4,'0'),'m',2,CASE WHEN i<=3000 THEN 100 ELSE 1 END,5,
                CASE WHEN i%10<3 THEN '2026-10-01'::timestamptz ELSE '2026-12-01'::timestamptz END,4,0,'2026-10-01'::timestamptz+(i||' seconds')::interval,'2026-09-01',1
            FROM generate_series(1,5000)i;
            INSERT INTO vocab_issued_question(id,student_id,plan_id,kind,word_key,meaning_key,word_id,meaning_id,book_id,direction,prompt,options_snapshot,correct_option_id,issued_at,expires_at)
            SELECT md5(i::text||'-'||j)::uuid,'{{fixture.StudentId}}',NULL,2,'word-'||lpad(i::text,4,'0'),'m','private-word','private-meaning','book',1,'Word '||i,
                '[{"optionId":"00000000-0000-0000-0000-000000000001","text":"meaning '||i||'"}]','00000000-0000-0000-0000-000000000001',('2026-09-0'||j)::timestamptz,'2026-09-30'
            FROM generate_series(1,5000)i CROSS JOIN generate_series(1,3)j;
            """);
        var before = await fixture.FingerprintAsync(); var counter = new Counter();
        await using var host = await WordListTestSupport.ApiHost.CreateAsync(services =>
        {
            services.AddScoped(_ => fixture.Context(counter)); services.AddScoped<IVocabularyWordListRepository, VocabularyWordListRepository>();
            services.AddSingleton(Memory()); services.AddSingleton<TimeProvider>(new Clock()); services.AddScoped<VocabularyWordListService>();
        });
        // Alternate the two views, a later page, a larger page and a search, as a phone scroll and search would.
        var requests = new (string Query, int Total, int Items)[]
        {
            ("view=mastered&page=1&size=30", 3000, 30), ("view=due&page=1&size=30", 1500, 30), ("view=mastered&page=7&size=30", 3000, 30),
            ("view=due&page=1&size=100", 1500, 100), ("view=mastered&q=WORD-012&page=1&size=30", 10, 10), ("view=due&page=50&size=30", 1500, 30),
        };
        var measurements = new List<double>();
        for (var i = 0; i < requests.Length; i++)
        {
            var (query, total, count) = requests[i];
            counter.Reset(); var watch = Stopwatch.StartNew();
            using var response = await host.Client.GetAsync($"/api/vocabulary/students/{fixture.StudentId}/words?{query}"); watch.Stop();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
            Assert.Equal(total, data.GetProperty("total").GetInt32());
            Assert.Equal(3000, data.GetProperty("counts").GetProperty("mastered").GetInt32());
            Assert.Equal(1500, data.GetProperty("counts").GetProperty("due").GetInt32());
            var items = data.GetProperty("items"); Assert.Equal(count, items.GetArrayLength());
            Assert.All(items.EnumerateArray(), item => Assert.False(item.GetProperty("snapshotIncomplete").GetBoolean()));
            output.WriteLine($"{(i == 0 ? "cold" : "warm")} {query}: full buffered HTTP={watch.Elapsed.TotalMilliseconds:F2}ms; SQL commands={counter.Commands}; SELECT={counter.Selects}; items={count}");
            // SET READ ONLY, the student check, all cards and one snapshot read for the page.
            Assert.Equal(4, counter.Commands); Assert.Equal(3, counter.Selects);
            measurements.Add(watch.Elapsed.TotalMilliseconds);
        }
        Assert.All(measurements, ms => Assert.True(ms < 500, $"Complete HTTP took {ms:F2}ms."));
        Assert.Equal(before, await fixture.FingerprintAsync());
        output.WriteLine($"CPU={Environment.ProcessorCount}; isolated PG15+Kestrel loopback; 5000 cards/3000 mastered/1500 due/15000 questions; no endpoint warmup; not production SLO.");
    }

    private sealed class Counter : DbCommandInterceptor
    {
        public int Commands { get; private set; }
        public int Selects { get; private set; }
        public void Reset() { Commands = 0; Selects = 0; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Commands++; Selects++; return ValueTask.FromResult(result); }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { Commands++; return ValueTask.FromResult(result); }
    }
}
