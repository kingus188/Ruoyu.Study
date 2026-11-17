using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyNotebookFamilyPostgresTests
{
    private const string Previous = "20261114000000_AddVocabularyPartOfSpeechChoice";
    private static readonly VocabNotebookActor Student = VocabNotebookActor.AsStudent();
    private static readonly VocabNotebookActor Teacher = VocabNotebookActor.AsTeacher(Guid.NewGuid());

    [Fact]
    public async Task UpgradePreservesOldNotebookAndLearningFactsAndRepairsStampedColumnsAsync()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = fixture.Context())
            await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await fixture.SeedStudentAsync(fixture.StudentId);
        await InsertManualAsync(fixture);
        await fixture.CardAsync(word: "happy");
        await fixture.QuestionAsync(null, word: "happy", legacySchema: true);
        var previous = await fixture.ScalarAsync(OriginalItemSql);
        var learning = await fixture.FingerprintAsync(includeLinkedReview: false);

        await using (var context = fixture.Context()) await context.Database.MigrateAsync();
        await fixture.ExecuteAsync("ALTER TABLE vocab_notebook_item DROP COLUMN family_source_word;");
        await using (var context = fixture.Context())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        }
        Assert.Equal(previous, await fixture.ScalarAsync(OriginalItemSql));
        Assert.Equal(learning, await fixture.FingerprintAsync(includeLinkedReview: false));
        var invalid = await Assert.ThrowsAsync<PostgresException>(() =>
            fixture.ExecuteAsync("UPDATE vocab_notebook_item SET family_only=true"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, invalid.SqlState);
        await fixture.ExecuteAsync("""
            UPDATE vocab_notebook_item SET family_source_word_key='happy', family_source_word='happy',
              family_source_word_id='happy-id', family_relation_type='derived_noun', family_direction='outgoing'
            """);
        await using (var context = fixture.Context())
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => context.Database.GetService<IMigrator>().MigrateAsync(Previous));
            Assert.Contains("Word-family notebook items prevent schema downgrade", error.MessageText);
        }
        Assert.Equal(previous, await fixture.ScalarAsync(OriginalItemSql));
    }

    [Fact]
    public async Task CandidateThresholdFamilyMergeAndDuplicateWritesUseExistingNotebookKeyAsync()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await fixture.CardAsync(word: "happy", meaning: "快乐");
        await fixture.QuestionAsync(null, word: "happy", meaning: "快乐", wordId: "happy-id", meaningId: "happy-meaning");
        await fixture.ExecuteAsync("UPDATE vocab_issued_question SET prompt='happy'");
        await fixture.CardAsync(word: "happily", meaning: "快乐地");
        var originalId = await InsertManualAsync(fixture);
        var nouns = Relation("noun", "derived_noun", "outgoing", "happiness", ("meaning-a", "幸福"), ("meaning-b", "快乐")) with
        {
            MeaningPairs = [new(new("happy-id", "book-A", "happy-meaning"), new("happiness-id", "book-A", "meaning-a"))]
        };
        var adverbs = Relation("adverb", "derived_adverb", "outgoing", "happily", ("meaning-c", "快乐地"));
        var baseWords = Relation("root", "derived_adjective", "incoming", "delight", ("meaning-d", "使高兴"));
        var forms = Relation("form", "comparative", "outgoing", "happier", ("meaning-e", "更快乐的"));
        var extra = Relation("extra", "derived_noun", "outgoing", "joy", ("meaning-f", "喜悦"), ("meaning-g", "高兴"));
        IReadOnlyList<VocabularyFamilyRelation> relations = [nouns, adverbs, baseWords, forms, extra];
        var catalog = new Mock<IVocabularyFamilyCatalog>(MockBehavior.Strict);
        catalog.Setup(client => client.GetFamilyAsync("happy-id", It.IsAny<CancellationToken>())).ReturnsAsync(relations);
        catalog.Setup(client => client.LookupFamiliesAsync(It.Is<IReadOnlyList<string>>(ids => ids.Count == 1 && ids[0] == "happy-id"),
            It.IsAny<CancellationToken>())).ReturnsAsync(new Dictionary<string, IReadOnlyList<VocabularyFamilyRelation>> { ["happy-id"] = relations });

        await using var context = fixture.Context();
        var service = Family(fixture, context, catalog.Object);
        await Assert.ThrowsAsync<VocabularyFamilySourceForbiddenException>(() =>
            service.CandidatesAsync(fixture.StudentId, Student, "happy", default));
        Assert.Equal(0, (await service.SourcesAsync(fixture.StudentId, Teacher, "unrelated", 1, 20, default)).Total);
        await fixture.ExecuteAsync("UPDATE vocab_memory_card SET stability=10 WHERE word_key='happy'");
        var rows = await service.SourcesAsync(fixture.StudentId, Student, "HAP", 1, 20, default);
        var source = Assert.Single(rows.Items);
        Assert.Equal(("happy", 5), (source.Word, source.AddableCount));
        catalog.Verify(client => client.LookupFamiliesAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()), Times.Once);
        var candidates = await service.CandidatesAsync(fixture.StudentId, Student, "happy", default);
        Assert.Equal("addable", Assert.Single(candidates.WordForms).Status);
        Assert.Equal("learned", candidates.DerivedWords.Single(row => row.RelationId == "adverb").Status);
        var existing = candidates.DerivedWords.Single(row => row.RelationId == "noun");
        Assert.Equal("in-notebook", existing.Status);
        Assert.True(existing.Meanings[0].CanSelect);
        Assert.Equal("meaning-a", existing.PreselectedMeaningId);
        Assert.Null(Assert.Single(candidates.WordForms).PreselectedMeaningId);
        Assert.Equal("incoming", candidates.DerivedWords.Single(row => row.RelationId == "root").Direction);

        var results = await service.AddAsync(fixture.StudentId, Student, "happy",
            [new("noun", "meaning-a"), new("root", "meaning-d"), new("adverb", "meaning-c"), new("form", "meaning-e"),
             new("noun", "foreign"), new("foreign", "meaning-a")], default);
        Assert.Equal(["linked", "added", "added", "added", "invalid-meaning", "invalid-relation"], results.Select(result => result.Status));

        await using var concurrent = fixture.Context();
        var other = Family(fixture, concurrent, catalog.Object);
        var simultaneous = await Task.WhenAll(service.AddAsync(fixture.StudentId, Student, "happy", [new("extra", "meaning-f")], default),
            other.AddAsync(fixture.StudentId, Student, "happy", [new("extra", "meaning-g")], default));
        Assert.Equal(["added", "added"], simultaneous.Select(entries => Assert.Single(entries).Status).Order());
        var notebook = await new VocabNotebookRepository(context).ListAsync(fixture.StudentId);
        Assert.Equal(6, notebook.Count);
        var manual = notebook.Single(item => item.WordKey == "happiness");
        Assert.Equal(originalId, manual.Id);
        Assert.Equal(new DateTimeOffset(2026, 10, 11, 0, 0, 0, TimeSpan.Zero), manual.AddedAt);
        Assert.False(manual.FamilyOnly);
        Assert.Equal("happy-id", manual.FamilySource?.WordId);
        Assert.Equal("happy-meaning", manual.FamilySource?.MeaningId);
        Assert.Equal("noun", manual.FamilySource?.RelationId);
        Assert.True(notebook.Single(item => item.WordKey == "delight").FamilyOnly);
        Assert.Equal("incoming", notebook.Single(item => item.WordKey == "delight").FamilySource?.Direction);
        Assert.Equal(2, await context.MemoryCards.CountAsync());

        await using var host = await WordListTestSupport.ApiHost.CreateAsync(services =>
        {
            services.AddScoped(_ => fixture.Context());
            services.AddScoped(provider => Family(fixture, provider.GetRequiredService<StudentDbContext>(), catalog.Object));
        }, app => app.MapVocabularyFamilyHttpEndpoints());
        var route = $"/api/vocabulary/students/{fixture.StudentId}/word-family";
        using var denied = await host.Client.GetAsync($"{route}/candidates?actor=student&wordKey=happily");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var duplicate = await host.Client.PostAsJsonAsync($"{route}/items",
            new { actor = new { type = "student" }, sourceWordKey = "happy", items = new[] { new { relationId = "noun", meaningId = "meaning-a" } } });
        duplicate.EnsureSuccessStatusCode();
        var result = await duplicate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("in-notebook", result.GetProperty("data").GetProperty("items")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task SourcesOnlyPageWordsWithSelectableRelatedMeaningsAsync()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var sourceWords = new[] { "quick", "happy", "closed", "plain" }
            .Concat(Enumerable.Range(1, 98).Select(index => $"filler-{index}"));
        foreach (var word in sourceWords)
        {
            await fixture.CardAsync(word: word);
            await fixture.QuestionAsync(null, word: word, wordId: word + "-id");
        }
        await fixture.ExecuteAsync("""
            UPDATE vocab_memory_card SET stability=30, last_reviewed_at=last_reviewed_at - CASE word_key
                WHEN 'happy' THEN interval '1 day' WHEN 'quick' THEN interval '2 days' ELSE interval '0 days' END
            """);
        await fixture.CardAsync(word: "quickly");
        // A learned target stays eligible until this particular relationship has been recorded.
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_notebook_item
              (id,student_id,word_key,meaning_key,word,meaning,status,book_id,word_id,meaning_id,added_by,added_at,updated_at,
               family_source_word_key,family_source_word,family_source_word_id,family_relation_type,family_direction,family_only)
            VALUES (gen_random_uuid(),'{fixture.StudentId}','quickly','快速地','quickly','快速地',1,'book-A','quickly-id',
              'learned-meaning',1,now(),now(),'closed','closed','closed-id','derived_adverb','outgoing',true)
            """);
        await InsertManualAsync(fixture);
        var families = new Dictionary<string, IReadOnlyList<VocabularyFamilyRelation>>
        {
            ["plain-id"] = [],
            ["closed-id"] = [
                Relation("self", "past_tense", "outgoing", "closed", ("self-meaning", "关闭")),
                Relation("missing", "ing_form", "outgoing", "closing"),
                Relation("learned", "derived_adverb", "outgoing", "quickly", ("learned-meaning", "快速地")),
            ],
            ["happy-id"] = [Relation("noun", "derived_noun", "outgoing", "happiness", ("meaning-a", "幸福"))],
            ["quick-id"] = [
                Relation("adjective", "comparative", "outgoing", "quicker", ("meaning-b", "更快的")),
                Relation("adverb", "comparative", "outgoing", "quicker", ("meaning-c", "更快地")),
            ],
        };
        var secondLookupStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lookupCount = 0;
        var catalog = new Mock<IVocabularyFamilyCatalog>(MockBehavior.Strict);
        catalog.Setup(client => client.LookupFamiliesAsync(It.Is<IReadOnlyList<string>>(ids => ids.Count > 0 && ids.Count <= 100),
                It.IsAny<CancellationToken>()))
            .Returns(async (IReadOnlyList<string> ids, CancellationToken token) =>
            {
                if (Interlocked.Increment(ref lookupCount) == 1)
                    await secondLookupStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
                else
                    secondLookupStarted.TrySetResult();
                return ids.ToDictionary(id => id, id => families.GetValueOrDefault(id) ?? []);
            });
        catalog.Setup(client => client.GetFamilyAsync("happy-id", It.IsAny<CancellationToken>())).ReturnsAsync(families["happy-id"]);

        await using var context = fixture.Context();
        var service = Family(fixture, context, catalog.Object);
        var first = await service.SourcesAsync(fixture.StudentId, Student, null, 1, 1, default);
        var second = await service.SourcesAsync(fixture.StudentId, Teacher, null, 2, 1, default);
        Assert.Equal(2, first.Total);
        Assert.Equal(2, second.Total);
        Assert.Equal(("happy", 1), Summary(Assert.Single(first.Items)));
        Assert.Equal(("quick", 1), Summary(Assert.Single(second.Items)));

        var search = await service.SourcesAsync(fixture.StudentId, Student, "PLAIN", 1, 20, default);
        Assert.Equal(0, search.Total);
        Assert.Empty(search.Items);

        var linked = await service.AddAsync(fixture.StudentId, Student, "happy", [new("noun", "meaning-a")], default);
        Assert.Equal("linked", Assert.Single(linked).Status);
        var remaining = await service.SourcesAsync(fixture.StudentId, Student, null, 1, 1, default);
        Assert.Equal(1, remaining.Total);
        Assert.Equal(("quick", 1), Summary(Assert.Single(remaining.Items)));

        static (string, int) Summary(VocabularyFamilySourceSummary row) => (row.WordKey, row.AddableCount);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 6)]
    public async Task DailyAndExtraRostersKeepManualPriorityAndCapFamilyWordsAsync(bool scopeHasNewWords, int familyCount)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.ExecuteAsync($"UPDATE vocab_plan SET daily_new_words=10 WHERE id='{plan}'");
        await InsertManualAsync(fixture);
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_notebook_item
              (id,student_id,word_key,meaning_key,word,meaning,status,book_id,word_id,meaning_id,added_by,added_at,updated_at,
               family_source_word_key,family_source_word,family_source_word_id,family_relation_type,family_direction,family_only)
            SELECT gen_random_uuid(),'{fixture.StudentId}','family-'||n,'定义','family-'||n,'定义',1,'book-A','family-'||n,
              'family-meaning-'||n,1,now(),now(),'happy','happy','happy-id',
              CASE WHEN n % 2 = 0 THEN 'comparative' ELSE 'derived_noun' END,'outgoing',true
            FROM generate_series(1,6) n
            """);
        if (scopeHasNewWords)
            for (var i = 0; i < 12; i++) fixture.ScopeEntries.Add(new($"scope-{i}", $"scope-{i}", $"meaning-{i}", "定义", null));
        fixture.CatalogEntries["happiness-id"] = ("book-A", "meaning-a");
        for (var i = 1; i <= 6; i++) fixture.CatalogEntries[$"family-{i}"] = ("book-A", $"family-meaning-{i}");
        foreach (var entry in fixture.ScopeEntries) fixture.CatalogEntries[entry.WordId] = ("book-A", entry.MeaningId);

        await using var context = fixture.Context();
        var notebook = Notebook(context);
        var learning = fixture.Service(context, notebookSource: notebook);
        await learning.GetTodayAsync(fixture.StudentId, FreeReviewFixture.Day);
        var days = new VocabPlanDayRepository(context);
        var frozen = (await days.FindAsync(plan, FreeReviewFixture.Day))!.Tasks!;
        Assert.Equal("happiness", frozen.NewWords.First().WordKey);
        Assert.Equal(familyCount, frozen.NewWords.Count(row => row.WordKey.StartsWith("family-", StringComparison.Ordinal)));
        Assert.Equal(scopeHasNewWords ? 6 : 0, frozen.NewWords.Count(row => row.WordKey.StartsWith("scope-", StringComparison.Ordinal)));

        await fixture.ExecuteAsync($"UPDATE vocab_plan_day SET completed_at=now() WHERE plan_id='{plan}'");
        await fixture.StartHttpAsync();
        await using var extraContext = fixture.Context();
        var extra = fixture.Service(extraContext, notebookSource: Notebook(extraContext));
        await extra.GetNextAsync(fixture.StudentId, VocabQuestionMode.Extra, FreeReviewFixture.Day);
        var after = (await new VocabPlanDayRepository(extraContext).FindAsync(plan, FreeReviewFixture.Day))!.Tasks!;
        Assert.Equal(frozen.NewWords, after.NewWords);
        var batch = Assert.Single(after.ExtraBatches);
        Assert.Equal("happiness", batch.Words.First().WordKey);
        Assert.Equal(familyCount, batch.Words.Count(row => row.WordKey.StartsWith("family-", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(VocabQuestionMode.New)]
    [InlineData(VocabQuestionMode.Extra)]
    public async Task UnavailableFamilyWordsAreReplacedBeyondTheOriginalRosterAsync(VocabQuestionMode mode)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.CardAsync(word: "go", meaning: "去");
        await fixture.QuestionAsync(null, word: "go", meaning: "去", wordId: "go-id", meaningId: "go-meaning");
        await InsertFormsAsync(fixture, 6);
        fixture.CatalogEntries["form-6"] = ("book-A", "meaning-6");
        await fixture.StartHttpAsync();

        await using (var context = fixture.Context())
            await fixture.Service(context, notebookSource: Notebook(context)).GetTodayAsync(fixture.StudentId, FreeReviewFixture.Day);
        if (mode == VocabQuestionMode.Extra)
            await fixture.ExecuteAsync($"UPDATE vocab_plan_day SET completed_at=now() WHERE plan_id='{plan}'");

        VocabIssuedQuestionModel question;
        await using (var context = fixture.Context())
        {
            var next = await fixture.Service(context, notebookSource: Notebook(context))
                .GetNextAsync(fixture.StudentId, mode, FreeReviewFixture.Day);
            question = Assert.IsType<VocabIssuedQuestionModel>(next.Question);
            Assert.Equal("form-6", question.WordKey);
            var day = (await new VocabPlanDayRepository(context).FindAsync(plan, FreeReviewFixture.Day))!;
            Assert.False(day.NewWordsExhausted);
            Assert.Equal(5, day.Tasks!.UnavailableNewMeanings.Count);
        }

        await using (var context = fixture.Context())
        {
            var learning = fixture.Service(context, notebookSource: Notebook(context));
            var replay = await learning.GetNextAsync(fixture.StudentId, mode, FreeReviewFixture.Day);
            Assert.Equal(question.Id, replay.Question?.Id);
            await learning.AnswerAsync(question.Id, fixture.StudentId, question.CorrectOptionId, false, 100, FreeReviewFixture.Day);
            var done = await learning.GetNextAsync(fixture.StudentId, mode, FreeReviewFixture.Day);
            Assert.Equal(mode == VocabQuestionMode.Extra ? "extra-batch-completed" : "daily-learning-completed", done.DoneReason);
            if (mode == VocabQuestionMode.Extra)
            {
                Assert.Equal(1, done.ExtraBatch?.Completed);
                Assert.Equal(1, done.ExtraBatch?.Required);
            }
        }
        Assert.Equal(Enumerable.Range(1, 6).Select(index => $"form-{index}"),
            fixture.Targets.Select(target => target.GetProperty("wordId").GetString()));
    }

    [Fact]
    public async Task ReplacementCountsPreviouslyLearnedFamilyWordsAgainstTheSameQuotaAsync()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.ExecuteAsync($"UPDATE vocab_plan SET daily_new_words=3 WHERE id='{plan}'");
        await InsertFormsAsync(fixture, 2);
        fixture.CatalogEntries["form-1"] = ("book-A", "meaning-1");
        fixture.CatalogEntries["form-2"] = ("book-A", "meaning-2");
        for (var index = 1; index <= 4; index++)
        {
            var key = $"scope-{index}";
            fixture.ScopeEntries.Add(new(key, key, $"scope-meaning-{index}", "定义", null));
            if (index >= 3) fixture.CatalogEntries[key] = ("book-A", $"scope-meaning-{index}");
        }
        await fixture.StartHttpAsync();
        var expected = new[] { "form-1", "scope-3", "scope-4" };
        foreach (var key in expected)
        {
            await using var context = fixture.Context();
            var learning = fixture.Service(context, notebookSource: Notebook(context));
            var next = await learning.GetNextAsync(fixture.StudentId, VocabQuestionMode.New, FreeReviewFixture.Day);
            var question = Assert.IsType<VocabIssuedQuestionModel>(next.Question);
            Assert.Equal(key, question.WordKey);
            await learning.AnswerAsync(question.Id, fixture.StudentId, question.CorrectOptionId, false, 100, FreeReviewFixture.Day);
        }
        Assert.DoesNotContain(fixture.Targets, target => target.GetProperty("wordId").GetString() == "form-2");
    }

    [Fact]
    public async Task AddingNotebookWordsAfterExhaustionReopensExtraLearningWithoutChangingCheckInAsync()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var plan = await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.CardAsync(word: "go", meaning: "去");
        await fixture.QuestionAsync(null, word: "go", meaning: "去", wordId: "go-id", meaningId: "go-meaning");
        await fixture.StartHttpAsync();
        await using (var context = fixture.Context())
        {
            var learning = fixture.Service(context, notebookSource: Notebook(context));
            Assert.True((await learning.GetTodayAsync(fixture.StudentId, FreeReviewFixture.Day)).NewWordsExhausted);
            var review = (await learning.GetNextAsync(fixture.StudentId, VocabQuestionMode.Review, FreeReviewFixture.Day)).Question!;
            await learning.AnswerAsync(review.Id, fixture.StudentId, review.CorrectOptionId, false, 100, FreeReviewFixture.Day);
        }
        await InsertFormsAsync(fixture, 1);
        fixture.CatalogEntries["form-1"] = ("book-A", "meaning-1");

        await using (var context = fixture.Context())
        {
            var learning = fixture.Service(context, notebookSource: Notebook(context));
            var before = await learning.GetTodayAsync(fixture.StudentId, FreeReviewFixture.Day);
            Assert.NotNull(before.CompletedAt);
            Assert.False(before.NewWordsExhausted);
            var next = await learning.GetNextAsync(fixture.StudentId, VocabQuestionMode.Extra, FreeReviewFixture.Day);
            Assert.Equal("form-1", next.Question?.WordKey);
            Assert.Equal(before.CompletedAt, (await learning.GetTodayAsync(fixture.StudentId, FreeReviewFixture.Day)).CompletedAt);
        }
    }

    private static Task InsertFormsAsync(FreeReviewFixture fixture, int count) => fixture.ExecuteAsync($"""
        INSERT INTO vocab_notebook_item
          (id,student_id,word_key,meaning_key,word,meaning,status,book_id,word_id,meaning_id,added_by,added_at,updated_at,
           family_source_word_key,family_source_word,family_source_word_id,family_relation_type,family_direction,family_only)
        SELECT gen_random_uuid(),'{fixture.StudentId}','form-'||n,'定义','form-'||n,'定义',1,'book-A','form-'||n,
          'meaning-'||n,1,now()+n*interval '1 second',now(),'go','go','go-id','past_tense','outgoing',true
        FROM generate_series(1,{count}) n
        """);

    private static VocabularyFamilyService Family(FreeReviewFixture fixture, StudentDbContext context, IVocabularyFamilyCatalog catalog) =>
        new(new VocabularyWordListRepository(context), new VocabNotebookRepository(context), catalog, fixture.Memory(context),
            Notebook(context), TimeProvider.System);

    private static VocabularyNotebookService Notebook(StudentDbContext context)
    {
        var catalog = new Mock<IVocabularyNotebookCatalog>(MockBehavior.Strict);
        return new(new StudentProfileRepository(context), new VocabNotebookRepository(context), new MemoryCardRepository(context),
            catalog.Object, new UnitOfWork(context));
    }

    private static VocabularyFamilyRelation Relation(string id, string type, string direction, string word,
        params (string MeaningId, string Definition)[] meanings) =>
        new(id, type, direction, null, word, word, meanings.Select(meaning =>
            new VocabCatalogMeaning(word + "-id", word, word, null, null, "book-A", "Test book",
                meaning.MeaningId, "n.", meaning.Definition, meaning.Definition)).ToArray(), []);

    private static async Task<Guid> InsertManualAsync(FreeReviewFixture fixture)
    {
        var id = Guid.NewGuid();
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_notebook_item
              (id,student_id,word_key,meaning_key,word,meaning,status,book_id,word_id,meaning_id,added_by,added_at,updated_at)
            VALUES ('{id}','{fixture.StudentId}','happiness','幸福','happiness','幸福',1,'book-A','happiness-id','meaning-a',1,
              '2026-10-11T00:00:00Z','2026-10-11T00:00:00Z')
            """);
        return id;
    }

    private const string OriginalItemSql = """
        SELECT jsonb_agg(jsonb_build_array(id,student_id,word_key,meaning_key,word,part_of_speech,meaning,status,book_id,word_id,
          meaning_id,submission_id,added_by,added_by_teacher_id,added_at,review_comment,original_word))::text FROM vocab_notebook_item
        """;
}
