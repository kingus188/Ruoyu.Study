using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyLinkedReviewPostgresTests
{
    private const string Previous = "20261115000000_AddVocabularyNotebookFamily";
    internal const string FormChoice = """
        {"type":"FormChoice","prompt":"go","relationType":"past_tense",
         "options":[{"text":"gone","isCorrect":false},{"text":"went","isCorrect":true},
         {"text":"going","isCorrect":false},{"text":"goes","isCorrect":false}]}
        """;
    internal const string RelationChoice = """
        {"type":"RelationChoice","prompt":"went","anchorWord":"go",
         "options":[{"text":"ing_form","isCorrect":false},{"text":"past_tense","isCorrect":true},
         {"text":"past_participle","isCorrect":false},{"text":"third_person_singular","isCorrect":false}]}
        """;
    internal const string FormFill = """
        {"type":"FormFill","prompt":"去了","anchorWord":"go","relationType":"past_tense",
         "pattern":["w",null,null,null],"answerWord":"went"}
        """;

    [Theory]
    [InlineData("FormChoice", false, "Correct", "Hard")]
    [InlineData("RelationChoice", false, "Correct", "Hard")]
    [InlineData("FormFill", false, "Correct", "Good")]
    [InlineData("FormChoice", true, "Unknown", "Again")]
    [InlineData("RelationChoice", true, "Unknown", "Again")]
    [InlineData("FormFill", true, "Unknown", "Again")]
    public async Task LinkedReviewsPersistAndScoreWithExistingAudioAndFirstAnswerRulesAsync(
        string type, bool unknown, string expectedResult, string expectedRating)
    {
        await using var fixture = await ReviewFixtureAsync(type);
        var question = await NextAsync(fixture);
        var id = question.GetProperty("id").GetGuid();
        Assert.Equal(type, question.GetProperty("direction").GetString());
        Assert.Equal(type != "FormChoice", question.TryGetProperty("anchorWord", out _));
        Assert.Equal(type != "RelationChoice", question.TryGetProperty("relationType", out _));
        Assert.Equal(type == "FormFill", question.TryGetProperty("pattern", out _));
        Assert.DoesNotContain("answerWord", question.GetRawText());
        Assert.DoesNotContain("correctOptionId", question.GetRawText());
        Assert.DoesNotContain("isCorrect", question.GetRawText());
        Assert.DoesNotContain("wordId", question.GetRawText());

        Assert.Equal(id, (await NextAsync(fixture)).GetProperty("id").GetGuid());
        var target = Assert.Single(fixture.Targets);
        Assert.Equal("review", target.GetProperty("mode").GetString());
        Assert.Equal("go-id", target.GetProperty("relation").GetProperty("sourceWordId").GetString());
        Assert.Equal("go-meaning", target.GetProperty("relation").GetProperty("sourceMeaningId").GetString());
        Assert.Equal("go-went-relation", target.GetProperty("relation").GetProperty("relationId").GetString());
        Assert.Equal("past_tense", target.GetProperty("relation").GetProperty("type").GetString());

        var audioSource = new Mock<IVocabularyAudioSource>();
        audioSource.Setup(source => source.GetAsync("went-id", "book-A", "went-meaning", "en-GB", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VocabAudio("en-GB", "missing", null, null));
        await using (var context = fixture.Context())
        {
            var audio = new VocabularyAudioService(new VocabIssuedQuestionRepository(context), audioSource.Object);
            if (type == "RelationChoice") Assert.Equal("missing", (await audio.GetAsync(id, fixture.StudentId, "en-GB")).Status);
            else await Assert.ThrowsAsync<VocabAudioLockedException>(() => audio.GetAsync(id, fixture.StudentId, "en-GB"));
        }

        var body = new Dictionary<string, object>
        {
            ["studentId"] = fixture.StudentId, ["elapsedMs"] = 10000, ["localDate"] = "2026-10-11", ["tzOffsetMinutes"] = 480,
        };
        if (unknown) body["unknown"] = true;
        else if (type == "FormFill") body["letters"] = new[] { "E", "n", "t" };
        else body["optionId"] = question.GetProperty("options")[1].GetProperty("optionId").GetGuid();
        var route = $"/api/vocabulary/questions/{id}/answer";
        var answers = await Task.WhenAll(fixture.Client.PostAsJsonAsync(route, body), fixture.Client.PostAsJsonAsync(route, body));
        foreach (var response in answers)
        {
            using (response)
            {
                response.EnsureSuccessStatusCode();
                var scored = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
                Assert.Equal(expectedResult, scored.GetProperty("result").GetString());
                Assert.Equal(expectedRating, scored.GetProperty("rating").GetString());
                if (type == "FormFill") Assert.Equal("went", scored.GetProperty("correctWord").GetString());
                else Assert.False(scored.TryGetProperty("correctWord", out _));
            }
        }

        Assert.Equal("1", await fixture.ScalarAsync($"SELECT count(*) FROM vocab_attempt WHERE issued_question_id='{id}'"));
        await using var read = fixture.Context();
        Assert.Equal("missing", (await new VocabularyAudioService(new VocabIssuedQuestionRepository(read), audioSource.Object)
            .GetAsync(id, fixture.StudentId, "en-GB")).Status);
        var stats = await new VocabularyErrorProneService(new VocabularyErrorProneRepository(read), fixture.Memory(read),
            Options.Create(new VocabularyErrorProneOptions { MinimumAttempts = 1, ErrorRateThreshold = 0.01 }), TimeProvider.System)
            .GetAsync(fixture.StudentId);
        if (unknown)
        {
            var row = Assert.Single(stats!.Items);
            Assert.Equal(("went", "去了"), (row.Word, row.Meaning));
            var counts = type switch { "FormChoice" => row.FormChoice, "RelationChoice" => row.RelationChoice, _ => row.FormFill };
            Assert.Equal(new VocabularyErrorProneItem.Direction(1, 1, 0), counts);
        }
        await fixture.ExecuteAsync("UPDATE vocab_memory_card SET due_at=now()-interval '1 minute'");
        var list = await new VocabularyWordListService(new VocabularyWordListRepository(read), fixture.Memory(read), TimeProvider.System)
            .GetAsync(fixture.StudentId, VocabularyWordList.DueView, null);
        Assert.Equal(type, Assert.Single(Assert.Single(list!.Items).Meanings).LatestLinkedQuestionType);
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_memory_card WHERE word_key='went' AND meaning_key='去了'"));
    }

    [Theory]
    [InlineData("removed")]
    [InlineData("incoming")]
    [InlineData("legacy")]
    public async Task UnusableSourceOmitsRelationFromFutureQuestionsAndRejectsLinkedPayloadAsync(string reason)
    {
        await using var fixture = await ReviewFixtureAsync("FormChoice", incoming: reason == "incoming");
        if (reason == "removed") await fixture.ExecuteAsync("DELETE FROM vocab_notebook_item");
        if (reason == "legacy")
            await fixture.ExecuteAsync("UPDATE vocab_notebook_item SET family_relation_id=NULL, family_source_meaning_id=NULL, family_source_book_id=NULL");
        var before = await fixture.FingerprintAsync();
        using var rejected = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, rejected.StatusCode);
        Assert.Equal(before, await fixture.FingerprintAsync());
        Assert.False(Assert.Single(fixture.Targets).TryGetProperty("relation", out _));
        fixture.CatalogData = null;
        var normal = await NextAsync(fixture);
        Assert.Equal("EnglishToChinese", normal.GetProperty("direction").GetString());
    }

    [Fact]
    public async Task NewQuestionKeepsSourceHintWithoutSendingRelationOrLeakingIdsAsync()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await fixture.PlanAsync(VocabPlanStatus.Active);
        await SeedNotebookAsync(fixture);
        fixture.CatalogEntries["went-id"] = ("book-A", "went-meaning");
        await fixture.StartHttpAsync(Notebook);
        var route = $"/api/vocabulary/students/{fixture.StudentId}/questions/next?localDate=2026-10-11&tzOffsetMinutes=480";
        using var response = await fixture.Client.PostAsJsonAsync(route, new { mode = "new" });
        response.EnsureSuccessStatusCode();
        var question = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("question");
        Assert.Equal("EnglishToChinese", question.GetProperty("direction").GetString());
        Assert.Equal("go", question.GetProperty("familySource").GetProperty("word").GetString());
        Assert.DoesNotContain("go-id", question.GetRawText());
        Assert.False(Assert.Single(fixture.Targets).TryGetProperty("relation", out _));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReviewPrefersTheSavedCatalogReferenceOverAnOlderSameSpellingRowAsync(bool savedReferenceExists)
    {
        await using var fixture = await ReviewFixtureAsync("FormFill");
        await fixture.ExecuteAsync("UPDATE vocab_issued_question SET word_id='historical-went', meaning_id='historical-meaning'");
        if (savedReferenceExists)
            fixture.CatalogEntries["went-id"] = ("book-A", "went-meaning");
        else
        {
            fixture.CatalogEntries.Remove("went-id");
            fixture.CatalogEntries["historical-went"] = ("book-A", "historical-meaning");
            fixture.CatalogData = null;
        }
        var question = await NextAsync(fixture);
        Assert.Equal(savedReferenceExists ? "FormFill" : "EnglishToChinese", question.GetProperty("direction").GetString());
        var requests = fixture.Targets.ToArray();
        Assert.Equal("went-id", requests[0].GetProperty("wordId").GetString());
        Assert.Equal("went-meaning", requests[0].GetProperty("meaningId").GetString());
        Assert.True(requests[0].TryGetProperty("relation", out _));
        if (savedReferenceExists)
            Assert.Single(requests);
        else
        {
            Assert.Equal(2, requests.Length);
            Assert.Equal("historical-went", requests[1].GetProperty("wordId").GetString());
            Assert.False(requests[1].TryGetProperty("relation", out _));
        }
    }

    [Fact]
    public async Task LearningCardSendsRelationOnlyWhenFallingBackToReviewModeAsync()
    {
        await using var fixture = await ReviewFixtureAsync("FormChoice");
        fixture.CatalogNewUnavailable = true;
        await fixture.ExecuteAsync($"UPDATE vocab_memory_card SET state={(int)MemoryCardState.Learning}");

        var question = await NextAsync(fixture);

        Assert.Equal("FormChoice", question.GetProperty("direction").GetString());
        Assert.Collection(fixture.Targets,
            target =>
            {
                Assert.Equal("new", target.GetProperty("mode").GetString());
                Assert.False(target.TryGetProperty("relation", out _));
            },
            target =>
            {
                Assert.Equal("review", target.GetProperty("mode").GetString());
                Assert.Equal("go-id", target.GetProperty("relation").GetProperty("sourceWordId").GetString());
            });
    }

    [Fact]
    public async Task WrongSpellingAndExpiredLinkedQuestionUseExistingAttemptRulesAsync()
    {
        await using var fixture = await ReviewFixtureAsync("FormFill");
        var question = await NextAsync(fixture);
        var id = question.GetProperty("id").GetGuid();
        var route = $"/api/vocabulary/questions/{id}/answer";
        using var wrong = await fixture.Client.PostAsJsonAsync(route, new
        {
            studentId = fixture.StudentId, letters = new[] { "x", "n", "t" }, elapsedMs = 11,
            localDate = "2026-10-11", tzOffsetMinutes = 480,
        });
        wrong.EnsureSuccessStatusCode();
        Assert.Equal("Wrong", (await wrong.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("result").GetString());
        await fixture.ExecuteAsync($"UPDATE vocab_memory_card SET state={(int)MemoryCardState.Review}, due_at=now()-interval '1 minute'");
        id = (await NextAsync(fixture)).GetProperty("id").GetGuid();
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET expires_at=now()-interval '1 second' WHERE id='{id}'");
        var before = await fixture.FingerprintAsync();
        using var expired = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{id}/answer", new
        {
            studentId = fixture.StudentId, unknown = true, elapsedMs = 1, localDate = "2026-10-11", tzOffsetMinutes = 480,
        });
        Assert.Equal(HttpStatusCode.Gone, expired.StatusCode);
        Assert.Equal(before, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task PreviousSchemaUpgradesWithoutHistoryChangesAndGuardsDownAsync()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = fixture.Context())
            await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await fixture.SeedStudentAsync(fixture.StudentId);
        var old = await fixture.QuestionAsync(null, answered: false, issued: fixture.Clock.GetUtcNow(), legacySchema: true);
        var before = await fixture.FingerprintAsync(includeLinkedReview: false);
        await using (var context = fixture.Context()) await context.Database.MigrateAsync();
        await fixture.ExecuteAsync("ALTER TABLE vocab_issued_question DROP COLUMN relation_type");
        await using (var context = fixture.Context())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            Assert.NotNull(await new VocabIssuedQuestionRepository(context).FindByIdAsync(old.Id));
        }
        Assert.Equal(before, await fixture.FingerprintAsync(includeLinkedReview: false));
        await fixture.StartHttpAsync(Notebook);
        using var scored = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{old.Id}/answer", new
        {
            studentId = fixture.StudentId, optionId = old.CorrectOptionId, elapsedMs = 10,
            localDate = "2026-10-11", tzOffsetMinutes = 480,
        });
        scored.EnsureSuccessStatusCode();
        Assert.Equal("Correct", (await scored.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("result").GetString());
        Assert.Empty(fixture.Targets);
        await SeedNotebookAsync(fixture);
        await using (var context = fixture.Context())
        {
            var guard = await Assert.ThrowsAsync<PostgresException>(() => context.Database.GetService<IMigrator>().MigrateAsync(Previous));
            Assert.Contains("Linked vocabulary review data prevents schema downgrade", guard.MessageText);
        }
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_notebook_item WHERE family_relation_type='past_tense'"));
    }

    private static async Task<FreeReviewFixture> ReviewFixtureAsync(string type, bool incoming = false)
    {
        var fixture = await FreeReviewFixture.CreateAsync();
        try
        {
            await fixture.CardAsync(word: "went", meaning: "去了");
            await fixture.QuestionAsync(null, word: "went", meaning: "去了", wordId: "went-id", meaningId: "went-meaning");
            await SeedNotebookAsync(fixture, incoming);
            fixture.CatalogData = type switch { "FormChoice" => FormChoice, "RelationChoice" => RelationChoice, _ => FormFill };
            await fixture.StartHttpAsync(Notebook);
            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync();
            throw;
        }
    }

    private static VocabularyNotebookService Notebook(StudentDbContext context) => new(new StudentProfileRepository(context),
        new VocabNotebookRepository(context), new MemoryCardRepository(context), Mock.Of<IVocabularyNotebookCatalog>(), new UnitOfWork(context));

    private static Task SeedNotebookAsync(FreeReviewFixture fixture, bool incoming = false) => fixture.ExecuteAsync($"""
        INSERT INTO vocab_notebook_item
          (id,student_id,word_key,meaning_key,word,meaning,status,book_id,word_id,meaning_id,added_by,added_at,updated_at,
           family_source_word_key,family_source_word,family_source_word_id,family_relation_type,family_direction,family_only,
           family_relation_id,family_source_meaning_id,family_source_book_id)
        VALUES (gen_random_uuid(),'{fixture.StudentId}','went','去了','went','去了',1,'book-A','went-id','went-meaning',1,now(),now(),
          'go','go','go-id','past_tense','{(incoming ? "incoming" : "outgoing")}',true,'go-went-relation','go-meaning','book-A')
        """);

    private static async Task<JsonElement> NextAsync(FreeReviewFixture fixture)
    {
        using var response = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("question");
    }
}
