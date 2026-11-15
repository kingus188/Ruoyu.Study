using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using Xunit.Abstractions;
using static Ruoyu.Study.Student.Domain.Tests.ErrorProneTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyErrorPronePostgresTests(ITestOutputHelper output)
{
    private static VocabularyErrorProneService Service(StudentDbContext context) => new(new VocabularyErrorProneRepository(context),
        OverviewTestSupport.Memory(), Options.Create(new VocabularyErrorProneOptions()), new OverviewTestSupport.Clock());
    private static MemoryCardEntity Card(Guid student, string word, string meaning = "m", double? stability = 1) => new()
    { StudentId = student, WordKey = word, MeaningKey = meaning, Stability = stability, Difficulty = 5, State = 2,
        DueAt = Now, LastReviewedAt = Now, FirstLearnedAt = Now, Version = 1, Reps = 5, Lapses = 99 };
    private static MemoryReviewLogEntity Log(Guid student, string word, DateTimeOffset time, int? before, int? after, string meaning = "m") => new()
    { StudentId = student, WordKey = word, MeaningKey = meaning, ReviewedAt = time, StateBefore = before, StateAfter = after,
        Rating = 1, StabilityAfter = 1, DifficultyAfter = 5, DueAfter = Now };
    private static void Answer(StudentDbContext db, Guid student, Guid? plan, string word, DateTimeOffset time, int result,
        int direction = 1, int kind = 1, string meaning = "m", string? snapshot = null, DateTimeOffset? issued = null)
    {
        var id = Guid.NewGuid(); var correct = Guid.NewGuid();
        db.VocabIssuedQuestions.Add(new VocabIssuedQuestionEntity { Id = id, StudentId = student, PlanId = plan, WordKey = word,
            MeaningKey = meaning, WordId = "private-word", MeaningId = "private-meaning", BookId = kind == 3 ? "other-book" : "book",
            Kind = kind, Direction = direction, Prompt = direction == 1 ? "Word " + word : "Meaning " + meaning,
            CorrectOptionId = direction == 3 ? null : correct,
            OptionsSnapshot = direction == 3 ? null : snapshot ?? JsonSerializer.Serialize(new[] { new { optionId = correct, text = direction == 1 ? "Meaning " + meaning : "Word " + word } }),
            AnchorWord = direction == 7 ? "private-anchor" : null, PartOfSpeech = direction == 7 ? "noun" : null,
            AnswerWord = direction == 3 ? "Word " + word : null, LetterPattern = direction == 3 ? "[null,\"x\"]" : null,
            IssuedAt = issued ?? time.AddSeconds(-1), ExpiresAt = time.AddMinutes(30), AnsweredAt = time });
        db.VocabAttempts.Add(new VocabAttemptEntity { IssuedQuestionId = id, Result = result, Rating = 1, ElapsedMs = 5,
            AnsweredAt = time, LocalDate = new DateOnly(1999, 1, 1), FilledLetters = direction == 3 && result != 3 ? "[\"private-filled-letter\"]" : null });
    }

    [Fact]
    public async Task RealAttemptsAndStatePairsRemainIndependentAcrossWindowDirectionsPlansAndOpaqueKeys()
    {
        await using var fixture = await ErrorProneDatabase.CreateAsync(); await fixture.AddPlanAsync();
        var other = Guid.NewGuid();
        await fixture.ExecuteAsync($"INSERT INTO student_profile(id,name,grade,created_at,updated_at) VALUES ('{other}','other',3,now(),now())");
        await using (var seed = fixture.Context())
        {
            var foreignPlan = Guid.NewGuid();
            seed.VocabPlans.Add(new VocabPlanEntity { Id = foreignPlan, StudentId = other, BookId = "foreign-book", Status = 3,
                DailyNewWords = 20, Controller = 1, StartDate = new DateOnly(2026, 10, 1), TotalWords = 1, Version = 1, CreatedAt = Now, UpdatedAt = Now });
            for (var i = 0; i < 3; i++) Answer(seed, other, foreignPlan, "word", Now.AddDays(-i), 2);
            seed.MemoryCards.AddRange(Card(fixture.StudentId,"word"), Card(fixture.StudentId,"word","other"),
                Card(fixture.StudentId,"a\nb","c"), Card(fixture.StudentId,"a","b\nc"), Card(fixture.StudentId,"forget-only"), Card(fixture.StudentId,"mastered",stability:21), Card(other,"word"));
            Answer(seed,fixture.StudentId,fixture.PlanId,"word",Now.AddDays(-30),1,kind:1);
            Answer(seed,fixture.StudentId,fixture.PlanId,"word",Now.AddDays(-10),2,2,2);
            Answer(seed,fixture.StudentId,fixture.PlanId,"word",Now,3,1,3);
            Answer(seed,fixture.StudentId,fixture.PlanId,"word",Now.AddDays(-31),2);
            Answer(seed,fixture.StudentId,fixture.PlanId,"word",Now.AddDays(1),2);
            Answer(seed,fixture.StudentId,fixture.PlanId,"word",Now.AddDays(-2),1,meaning:"other");
            for(var i=0;i<3;i++) Answer(seed,fixture.StudentId,fixture.PlanId,"a\nb",Now.AddDays(-i),2,meaning:"c");
            seed.MemoryReviewLogs.AddRange(Log(fixture.StudentId,"word",Now.AddDays(-31),2,2), Log(fixture.StudentId,"word",Now.AddDays(-30),2,3),
                Log(fixture.StudentId,"word",Now,2,3),Log(fixture.StudentId,"word",Now.AddDays(1),2,3),
                Log(fixture.StudentId,"forget-only",Now.AddDays(-2),2,3),Log(fixture.StudentId,"forget-only",Now.AddDays(-1),2,3),
                Log(fixture.StudentId,"mastered",Now.AddDays(-1),null,null),Log(other,"word",Now.AddDays(-1),null,null));
            await seed.SaveChangesAsync();
        }
        await fixture.ExecuteAsync($"UPDATE vocab_plan SET status = 3 WHERE id = '{fixture.PlanId}'");
        var fingerprint = await fixture.FingerprintAsync(); await using var context = fixture.Context();
        var result = await Service(context).GetAsync(fixture.StudentId); Assert.NotNull(result); Assert.Equal(3,result.Total);
        var word = result.Items.Single(x => x.WordKey=="word"); Assert.Equal(3,word.AttemptCount); Assert.Equal(2,word.ErrorCount); Assert.Equal(2,word.RecordedForgetCount); Assert.Equal(2,word.ForgetCount);
        Assert.Equal(2,word.EnglishToChinese.Attempts); Assert.Equal(1,word.EnglishToChinese.Errors); Assert.Equal(0.5,word.EnglishToChinese.CorrectRate);
        Assert.Equal(1,word.ChineseToEnglish.Attempts); Assert.Equal(1,word.ChineseToEnglish.Errors); Assert.Equal(0,word.ChineseToEnglish.CorrectRate);
        Assert.Equal(Now,word.LastAnsweredAt); Assert.Equal(Now.AddDays(-31),word.AnswerCoverageStart); Assert.Equal(Now.AddDays(-31),word.StateCoverageStart); Assert.False(word.SnapshotIncomplete);
        Assert.Equal(new[]{"high-error-rate","recorded-forgetting"},word.Reasons);
        Assert.True(result.HistoryInsufficient); Assert.Equal(1,result.UnknownStateLogCount); Assert.Equal(Now,result.StateCoverageStart);
        var forget = result.Items.Single(x=>x.WordKey=="forget-only"); Assert.Null(forget.LastAnsweredAt); Assert.Null(forget.ForgetCount); Assert.Equal(2,forget.RecordedForgetCount); Assert.True(forget.SnapshotIncomplete);
        Assert.Equal("a\nb",result.Items[0].WordKey); Assert.DoesNotContain(result.Items,x=>x.WordKey=="a" || x.MeaningKey=="other");
        Assert.Empty(context.ChangeTracker.Entries()); Assert.Null(context.Database.CurrentTransaction); Assert.Equal(fingerprint,await fixture.FingerprintAsync());
        var foreign = await Service(context).GetAsync(other); Assert.NotNull(foreign); var foreignItem = Assert.Single(foreign.Items);
        Assert.Equal(3, foreignItem.AttemptCount); Assert.Equal(3, foreignItem.ErrorCount); Assert.Equal(1, foreign.UnknownStateLogCount);
    }

    [Theory]
    [InlineData("old-unknown",-40,-31,-1,false)]
    [InlineData("recent-valid",-40,-2,-1,true)]
    [InlineData("rolling-null",-2,-31,-1,true)]
    [InlineData("same-time",-2,-2,-1,true)]
    [InlineData("no-after",-1,-31,-2,true)]
    [InlineData("future-unknown",1,-31,-1,false)]
    public async Task StateCoverageStartsStrictlyAfterLatestVisibleUnknown(string scenario,int unknownDay,int firstKnownDay,int secondKnownDay,bool insufficient)
    {
        await using var fixture=await ErrorProneDatabase.CreateAsync();
        await using(var seed=fixture.Context())
        {
            seed.MemoryCards.Add(Card(fixture.StudentId,scenario));
            seed.MemoryReviewLogs.AddRange(Log(fixture.StudentId,scenario,Now.AddDays(unknownDay),null,3),
                Log(fixture.StudentId,scenario,Now.AddDays(firstKnownDay),2,3),Log(fixture.StudentId,scenario,Now.AddDays(secondKnownDay),2,3)); await seed.SaveChangesAsync();
        }
        await using var context=fixture.Context(); var result=await Service(context).GetAsync(fixture.StudentId); Assert.NotNull(result);
        Assert.Equal(insufficient,result.HistoryInsufficient); Assert.Equal(unknownDay is >=-30 and <=0 ? 1 : 0,result.UnknownStateLogCount);
        var expected = new[]{firstKnownDay,secondKnownDay}.Where(day=>unknownDay>0 || day>unknownDay).Select(day=>(DateTimeOffset?)Now.AddDays(day)).Order().FirstOrDefault();
        Assert.Equal(expected,result.StateCoverageStart);
        if(firstKnownDay>=-30) { var item=Assert.Single(result.Items); Assert.Equal(2,item.RecordedForgetCount); Assert.Equal(insufficient,item.HistoryInsufficient); Assert.Equal(insufficient ? null : (long?)2,item.ForgetCount); }
        else Assert.Empty(result.Items);
    }

    [Fact]
    public async Task OnlyReviewToRelearningCountsAndInvalidOrPartialStatesStayUnknown()
    {
        await using var fixture=await ErrorProneDatabase.CreateAsync();
        var pairs=new (int? Before,int? After)[]{(1,1),(3,3),(2,2),(0,1),(2,3),(2,3),(null,3),(2,null),(-1,3),(2,4)};
        await using(var seed=fixture.Context())
        { seed.MemoryCards.Add(Card(fixture.StudentId,"card")); foreach(var pair in pairs) seed.MemoryReviewLogs.Add(Log(fixture.StudentId,"card",Now.AddDays(-1),pair.Before,pair.After)); await seed.SaveChangesAsync(); }
        await using var context=fixture.Context(); var result=await Service(context).GetAsync(fixture.StudentId); Assert.NotNull(result); var item=Assert.Single(result.Items);
        Assert.Equal(2,item.RecordedForgetCount); Assert.Null(item.ForgetCount); Assert.Equal(6,item.KnownStateLogCount); Assert.Equal(4,item.UnknownStateLogCount); Assert.Null(item.StateCoverageStart);
        Assert.Equal(6,result.KnownStateLogCount); Assert.Equal(4,result.UnknownStateLogCount);
    }

    [Fact]
    public async Task NoHistoryAndNoPlanAreSuccessfulEmptyAndOutOfPageMetadataRemainsGlobal()
    {
        await using var fixture=await ErrorProneDatabase.CreateAsync(); await using var context=fixture.Context();
        var empty=await Service(context).GetAsync(fixture.StudentId); Assert.NotNull(empty); Assert.Empty(empty.Items); Assert.Null(empty.StateCoverageStart); Assert.True(empty.HistoryInsufficient);
        Assert.Null(await Service(context).GetAsync(Guid.NewGuid())); Assert.Null(context.Database.CurrentTransaction);
        await using(var seed=fixture.Context()) { seed.MemoryCards.AddRange(Card(fixture.StudentId,"z"),Card(fixture.StudentId,"excluded",stability:100));
            seed.MemoryReviewLogs.AddRange(Log(fixture.StudentId,"z",Now.AddDays(-31),2,3),Log(fixture.StudentId,"z",Now.AddDays(-2),2,3),Log(fixture.StudentId,"z",Now.AddDays(-1),2,3),Log(fixture.StudentId,"excluded",Now,null,null));await seed.SaveChangesAsync(); }
        var page=await Service(context).GetAsync(fixture.StudentId,99,1); Assert.NotNull(page); Assert.Equal(1,page.Total);Assert.Empty(page.Items);Assert.Equal(1,page.UnknownStateLogCount);Assert.True(page.HistoryInsufficient);
    }

    [Fact]
    public async Task ConcurrentWriterCannotMixCardsAttemptsLogsOrGlobalCoverageAcrossOneResponse()
    {
        await using var fixture=await ErrorProneDatabase.CreateAsync(); await fixture.AddPlanAsync();
        await using(var seed=fixture.Context()) { seed.MemoryCards.Add(Card(fixture.StudentId,"card"));
            seed.MemoryReviewLogs.AddRange(Log(fixture.StudentId,"card",Now.AddDays(-31),2,2),Log(fixture.StudentId,"card",Now.AddDays(-2),2,3),Log(fixture.StudentId,"card",Now.AddDays(-1),2,3));await seed.SaveChangesAsync(); }
        var barrier=new Counter { PauseCards=true };await using var context=fixture.Context(barrier);var pending=Service(context).GetAsync(fixture.StudentId);
        await barrier.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await using(var writer=fixture.Context()) { var card=await writer.MemoryCards.SingleAsync();card.Stability=100;
            Answer(writer,fixture.StudentId,fixture.PlanId,"card",Now,2);writer.MemoryReviewLogs.Add(Log(fixture.StudentId,"card",Now,null,null));await writer.SaveChangesAsync(); }
        barrier.Resume.TrySetResult();var original=await pending;Assert.NotNull(original);var item=Assert.Single(original.Items);
        Assert.False(original.HistoryInsufficient);Assert.Equal(0,original.UnknownStateLogCount);Assert.Equal(0,item.AttemptCount);Assert.Equal(2,item.ForgetCount);
        await using var nextContext=fixture.Context();var next=await Service(nextContext).GetAsync(fixture.StudentId);Assert.NotNull(next);Assert.Empty(next.Items);Assert.True(next.HistoryInsufficient);Assert.Equal(1,next.UnknownStateLogCount);
    }

    [Fact]
    public async Task InFlightSqlAndHttpCancellationAndQueryFailureReleaseWithoutWrites()
    {
        await using var fixture=await ErrorProneDatabase.CreateAsync();var before=await fixture.FingerprintAsync();
        var delay=new Counter { DelayCards=true };await using var context=fixture.Context(delay);using var cancel=new CancellationTokenSource();
        var operation=Service(context).GetAsync(fixture.StudentId,cancellationToken:cancel.Token);await delay.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));var timer=Stopwatch.StartNew();cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>operation);Assert.True(timer.Elapsed<TimeSpan.FromSeconds(3));Assert.Null(context.Database.CurrentTransaction);Assert.Equal(1,await context.StudentProfiles.CountAsync());
        var fail=new Counter { FailCards=true };await using var failed=fixture.Context(fail);await Assert.ThrowsAsync<PostgresException>(()=>Service(failed).GetAsync(fixture.StudentId));Assert.Null(failed.Database.CurrentTransaction);
        var http=new Counter { DelayCards=true };await using var host=await ApiHost.CreateAsync(services=>Register(services,fixture,http));using var httpCancel=new CancellationTokenSource();
        var request=host.Client.GetAsync($"/api/vocabulary/students/{fixture.StudentId}/error-prone",httpCancel.Token);await http.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));httpCancel.Cancel();await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>request);
        await http.Finished.Task.WaitAsync(TimeSpan.FromSeconds(5));Assert.Equal(before,await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task LatestSavedSnapshotTieBreaksByIdAndDamagedLatestNeverGuessesOlderAnswer()
    {
        await using var fixture = await ErrorProneDatabase.CreateAsync(); await fixture.AddPlanAsync();
        await using (var seed = fixture.Context())
        {
            seed.MemoryCards.AddRange(Card(fixture.StudentId, "snapshot"), Card(fixture.StudentId, "damaged"));
            for (var j = 0; j < 3; j++)
            {
                Answer(seed, fixture.StudentId, fixture.PlanId, "snapshot", Now.AddDays(-j), 2, direction: 2);
                Answer(seed, fixture.StudentId, fixture.PlanId, "damaged", Now.AddDays(-j), 2);
            }
            await seed.SaveChangesAsync();
            var questions = await seed.VocabIssuedQuestions.Where(q => q.WordKey == "snapshot").OrderBy(q => q.IssuedAt).ToListAsync();
            foreach (var q in questions) { q.IssuedAt = Now; q.Prompt = "candidate " + q.Id; }
            var greatest = questions.OrderBy(q => q.Id).Last();
            greatest.OptionsSnapshot = JsonSerializer.Serialize(new[] { new { optionId = greatest.CorrectOptionId, text = "Chosen word" } });
            var damaged = await seed.VocabIssuedQuestions.Where(q => q.WordKey == "damaged").OrderByDescending(q => q.IssuedAt).FirstAsync();
            damaged.OptionsSnapshot = "{"; await seed.SaveChangesAsync();
        }
        var fingerprint = await fixture.FingerprintAsync();
        await using var context = fixture.Context(); var result = await Service(context).GetAsync(fixture.StudentId); Assert.NotNull(result);
        var snapshot = result.Items.Single(item => item.WordKey == "snapshot"); Assert.False(snapshot.SnapshotIncomplete); Assert.Equal("Chosen word", snapshot.Word);
        var latest = await context.VocabIssuedQuestions.Where(q => q.WordKey == "snapshot").OrderByDescending(q => q.IssuedAt).ThenByDescending(q => q.Id).FirstAsync();
        Assert.Equal(latest.Prompt, snapshot.Meaning); var corrupt = result.Items.Single(item => item.WordKey == "damaged"); Assert.True(corrupt.SnapshotIncomplete); Assert.Equal("damaged", corrupt.Word);
        Assert.Equal(fingerprint, await fixture.FingerprintAsync());
        await using (var readonlySnapshot = await new VocabularyErrorProneRepository(context).OpenAsync(fixture.StudentId))
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync("UPDATE vocab_memory_card SET lapses = lapses + 1"));
            Assert.Equal("25006", exception.SqlState);
        }
        Assert.Null(context.Database.CurrentTransaction); Assert.Equal(fingerprint, await fixture.FingerprintAsync());
    }

    [Theory]
    [InlineData("Saved fill word", "Saved fill meaning", false)]
    [InlineData("", "Saved fill meaning", true)]
    [InlineData("  ", "Saved fill meaning", true)]
    [InlineData("Saved fill word", "", true)]
    [InlineData("Saved fill word", "  ", true)]
    public async Task LatestFillLetterSnapshotUsesSavedDisplayOrKeyFallbackWithoutBreakingOtherHttpItems(string answerWord, string prompt, bool incomplete)
    {
        await using var fixture = await ErrorProneDatabase.CreateAsync(); await fixture.AddPlanAsync();
        await using (var seed = fixture.Context())
        {
            seed.MemoryCards.AddRange(Card(fixture.StudentId, "fill-word"), Card(fixture.StudentId, "choice-word"));
            for (var i = 0; i < 3; i++)
            {
                Answer(seed, fixture.StudentId, fixture.PlanId, "fill-word", Now.AddDays(-i - 1), 2);
                Answer(seed, fixture.StudentId, fixture.PlanId, "choice-word", Now.AddDays(-i - 1), 2);
            }
            seed.VocabIssuedQuestions.Add(new VocabIssuedQuestionEntity
            {
                Id = Guid.NewGuid(), StudentId = fixture.StudentId, PlanId = fixture.PlanId, Kind = 2, Direction = 3,
                WordKey = "fill-word", MeaningKey = "m", WordId = "private-word", MeaningId = "private-meaning", BookId = "book",
                Prompt = prompt, LetterPattern = "[\"f\",null]", AnswerWord = answerWord,
                IssuedAt = Now, ExpiresAt = Now.AddMinutes(30),
            });
            await seed.SaveChangesAsync();
        }
        var before = await fixture.FingerprintAsync();
        await using var host = await ApiHost.CreateAsync(services => Register(services, fixture, new Counter()));
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{fixture.StudentId}/error-prone");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var items = json.GetProperty("data").GetProperty("items").EnumerateArray().ToArray(); Assert.Equal(2, items.Length);
        var fill = items.Single(item => item.GetProperty("wordKey").GetString() == "fill-word");
        Assert.Equal(incomplete, fill.GetProperty("snapshotIncomplete").GetBoolean());
        Assert.Equal(incomplete ? "fill-word" : answerWord, fill.GetProperty("word").GetString());
        Assert.Equal(incomplete ? "m" : prompt, fill.GetProperty("meaning").GetString());
        Assert.Equal(0, fill.GetProperty("fillLetters").GetProperty("attempts").GetInt64());
        Assert.Equal(JsonValueKind.Null, fill.GetProperty("fillLetters").GetProperty("correctRate").ValueKind);
        var choice = items.Single(item => item.GetProperty("wordKey").GetString() == "choice-word");
        Assert.False(choice.GetProperty("snapshotIncomplete").GetBoolean()); Assert.Equal("Word choice-word", choice.GetProperty("word").GetString());
        Assert.DoesNotContain("answerWord", json.ToString()); Assert.DoesNotContain("letterPattern", json.ToString());
        Assert.DoesNotContain("correctOptionId", json.ToString()); Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task AllQuestionTypesHaveExactCountsRatesAndSafeHttpFieldsWithoutChangingEligibilityOrHistory()
    {
        await using var fixture = await ErrorProneDatabase.CreateAsync(); await fixture.AddPlanAsync();
        await using (var seed = fixture.Context())
        {
            seed.MemoryCards.Add(Card(fixture.StudentId, "mixed"));
            var results = new[] { new[] { 1, 2, 1 }, new[] { 3, 2, 1 }, new[] { 1, 2, 3 } };
            for (var direction = 1; direction <= 3; direction++)
                for (var i = 0; i < 3; i++)
                    Answer(seed, fixture.StudentId, direction == 3 ? null : fixture.PlanId, "mixed",
                        Now.AddDays(-i - 1), results[direction - 1][i], direction, kind: 2);
            for (var i = 0; i < 3; i++)
                Answer(seed, fixture.StudentId, null, "mixed", Now.AddDays(-i - 1), results[0][i], direction: 7, kind: 2);
            Answer(seed, fixture.StudentId, null, "mixed", Now.AddDays(-31), 2, direction: 3, kind: 2);
            Answer(seed, fixture.StudentId, null, "mixed", Now.AddDays(1), 2, direction: 3, kind: 2);
            await seed.SaveChangesAsync();
        }
        var before = await fixture.FingerprintAsync();
        await using var host = await ApiHost.CreateAsync(services => Register(services, fixture, new Counter()));
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{fixture.StudentId}/error-prone");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        var data = JsonDocument.Parse(text).RootElement.GetProperty("data");
        Assert.Equal(1, data.GetProperty("total").GetInt32());
        var item = Assert.Single(data.GetProperty("items").EnumerateArray());
        Assert.Equal(12, item.GetProperty("attemptCount").GetInt64()); Assert.Equal(6, item.GetProperty("errorCount").GetInt64());
        Assert.Equal(0.5, item.GetProperty("errorRate").GetDouble());
        long attempts = 0, errors = 0;
        foreach (var (name, expectedErrors) in new[] { ("englishToChinese", 1), ("chineseToEnglish", 2), ("fillLetters", 2), ("partOfSpeechChoice", 1) })
        {
            var counts = item.GetProperty(name);
            Assert.Equal(new[] { "attempts", "correctRate", "errors" }, counts.EnumerateObject().Select(p => p.Name).Order().ToArray());
            Assert.Equal(3, counts.GetProperty("attempts").GetInt64()); Assert.Equal(expectedErrors, counts.GetProperty("errors").GetInt64());
            Assert.Equal((3d - expectedErrors) / 3, counts.GetProperty("correctRate").GetDouble());
            attempts += counts.GetProperty("attempts").GetInt64(); errors += counts.GetProperty("errors").GetInt64();
        }
        Assert.Equal(item.GetProperty("attemptCount").GetInt64(), attempts); Assert.Equal(item.GetProperty("errorCount").GetInt64(), errors);
        Assert.Equal(Now.AddDays(-1), item.GetProperty("lastAnsweredAt").GetDateTimeOffset());
        Assert.Equal(Now.AddDays(-31), item.GetProperty("answerCoverageStart").GetDateTimeOffset());
        Assert.Equal(new[] { "high-error-rate" }, item.GetProperty("reasons").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(new[] { "answerCoverageStart", "attemptCount", "chineseToEnglish", "englishToChinese", "errorCount", "errorRate", "fillLetters", "forgetCount", "formChoice", "formFill", "historyInsufficient", "knownStateLogCount", "lastAnsweredAt", "meaning", "meaningKey", "partOfSpeechChoice", "reasons", "recordedForgetCount", "relationChoice", "snapshotIncomplete", "stateCoverageStart", "unknownStateLogCount", "word", "wordKey" },
            item.EnumerateObject().Select(p => p.Name).Order().ToArray());
        foreach (var privateField in new[] { "pattern", "letterPattern", "filledLetters", "answerWord", "correctWord", "optionId", "correctOption", "selectedOption", "options", "isCorrect", "private-filled-letter", "private-word", "private-meaning", "private-anchor" })
            Assert.DoesNotContain(privateField, text);
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task ColdAndFiveWarmCompleteHttpWith5000Cards20000LogsAnd15000AttemptsStayUnder500ms()
    {
        await using var fixture=await ErrorProneDatabase.CreateAsync();await fixture.AddPlanAsync();
        await fixture.ExecuteAsync($$"""
            INSERT INTO vocab_memory_card(student_id,word_key,meaning_key,state,stability,difficulty,due_at,reps,lapses,last_reviewed_at,first_learned_at,version)
            SELECT '{{fixture.StudentId}}','word-'||i,'m',2,CASE WHEN i<=4000 THEN 1 ELSE 100 END,5,'2026-10-11',4,0,'2026-10-11','2026-09-01',1 FROM generate_series(1,5000)i;
            INSERT INTO vocab_review_log(student_id,word_key,meaning_key,rating,reviewed_at,state_before,state_after,stability_after,difficulty_after,due_after,elapsed_days)
            SELECT '{{fixture.StudentId}}','word-'||i,'m',1,CASE WHEN j=1 THEN '2026-09-01'::timestamptz ELSE '2026-10-01'::timestamptz END,2,CASE WHEN j<=2 THEN 2 ELSE 3 END,1,5,'2026-10-11',1 FROM generate_series(1,5000)i CROSS JOIN generate_series(1,4)j;
            INSERT INTO vocab_issued_question(id,student_id,plan_id,kind,word_key,meaning_key,word_id,meaning_id,book_id,direction,prompt,options_snapshot,correct_option_id,issued_at,expires_at,answered_at)
            SELECT md5(i::text||'-'||j)::uuid,'{{fixture.StudentId}}','{{fixture.PlanId}}',j,'word-'||i,'m','private-word','private-meaning','book',CASE WHEN j=2 THEN 2 ELSE 1 END,CASE WHEN j=2 THEN 'Meaning' ELSE 'Word '||i END,
                '[{"optionId":"00000000-0000-0000-0000-000000000001","text":"answer"}]','00000000-0000-0000-0000-000000000001','2026-10-01','2026-10-02','2026-10-01' FROM generate_series(1,5000)i CROSS JOIN generate_series(1,3)j;
            INSERT INTO vocab_attempt(issued_question_id,result,selected_option_id,elapsed_ms,rating,answered_at,local_date)
            SELECT id,CASE WHEN kind=1 THEN 1 ELSE 2 END,NULL,10,1,'2026-10-01','2026-10-01' FROM vocab_issued_question;
            """);
        var before=await fixture.FingerprintAsync();var counter=new Counter();await using var host=await ApiHost.CreateAsync(services=>Register(services,fixture,counter));
        var measurements = new List<double>();
        for(var i=0;i<6;i++)
        {
            counter.Reset();var watch=Stopwatch.StartNew();using var response=await host.Client.GetAsync($"/api/vocabulary/students/{fixture.StudentId}/error-prone?page=1&size={(i%2==0 ? 20 : 100)}");watch.Stop();
            var validation=Stopwatch.StartNew();var json=await response.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(HttpStatusCode.OK,response.StatusCode);var data=json.GetProperty("data");
            Assert.Equal(4000,data.GetProperty("total").GetInt32());Assert.False(data.GetProperty("historyInsufficient").GetBoolean());Assert.Equal(15000,data.GetProperty("knownStateLogCount").GetInt64());
            var items=data.GetProperty("items");Assert.Equal(i%2==0 ? 20 : 100,items.GetArrayLength());Assert.Equal("word-1",items[0].GetProperty("wordKey").GetString());
            Assert.All(items.EnumerateArray(),item=>{Assert.Equal(3,item.GetProperty("attemptCount").GetInt32());Assert.Equal(2,item.GetProperty("errorCount").GetInt32());Assert.Equal(2,item.GetProperty("forgetCount").GetInt32());Assert.False(item.GetProperty("snapshotIncomplete").GetBoolean());});
            validation.Stop();output.WriteLine($"{(i==0 ? "cold" : "warm")} full buffered HTTP={watch.Elapsed.TotalMilliseconds:F2}ms; consumer JSON/assertions={validation.Elapsed.TotalMilliseconds:F2}ms; SQL commands={counter.Commands}; SELECT={counter.Selects}; SQL durations={string.Join(",", counter.Durations)}; page size={items.GetArrayLength()}; total=4000; cards=5000; logs=20000; attempts/questions=15000");
            Assert.Equal(5,counter.Commands);Assert.Equal(4,counter.Selects);measurements.Add(watch.Elapsed.TotalMilliseconds);
        }
        Assert.All(measurements, ms => Assert.True(ms < 500, $"Complete HTTP took {ms:F2}ms."));
        Assert.Equal(before,await fixture.FingerprintAsync());output.WriteLine($"CPU={Environment.ProcessorCount}; framework={System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}; isolated PG15+Kestrel loopback; 4000 eligible/1000 Mastered; every card 4 logs/3 mixed-direction mixed-kind answers; no endpoint warmup; not production SLO.");
    }
    private static void Register(IServiceCollection services,ErrorProneDatabase fixture,Counter counter)
    { services.AddScoped(_=>fixture.Context(counter));services.AddScoped<IVocabularyErrorProneRepository,VocabularyErrorProneRepository>();
        services.AddSingleton(OverviewTestSupport.Memory());services.AddSingleton<TimeProvider>(new OverviewTestSupport.Clock());services.AddSingleton(Options.Create(new VocabularyErrorProneOptions()));services.AddScoped<VocabularyErrorProneService>(); }
    private sealed class Counter : DbCommandInterceptor
    {
        public int Commands {get;private set;} public int Selects {get;private set;}
        public bool PauseCards {get;init;}public bool DelayCards {get;init;}public bool FailCards {get;init;}
        public TaskCompletionSource Started {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Finished {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<string> Durations { get; } = [];
        public void Reset(){Commands=0;Selects=0;Durations.Clear();}
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        { Durations.Add(eventData.Duration.TotalMilliseconds.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)); return ValueTask.FromResult(result); }
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default)
        {
            Commands++;Selects++;
            if(command.CommandText.Contains("WITH logs AS (",StringComparison.Ordinal))
            {
                if(PauseCards){Started.TrySetResult();await Resume.Task.WaitAsync(cancellationToken);} if(DelayCards){command.CommandText="SELECT pg_sleep(30); "+command.CommandText;Started.TrySetResult();} if(FailCards)command.CommandText="SELECT 1/0"; }
            return result;
        }
        public override Task CommandFailedAsync(DbCommand command,CommandErrorEventData eventData,CancellationToken cancellationToken=default){Finished.TrySetResult();return Task.CompletedTask;}
        public override Task CommandCanceledAsync(DbCommand command,CommandEndEventData eventData,CancellationToken cancellationToken=default){Finished.TrySetResult();return Task.CompletedTask;}
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<int> result,CancellationToken cancellationToken=default){Commands++;return ValueTask.FromResult(result);}
    }
}
