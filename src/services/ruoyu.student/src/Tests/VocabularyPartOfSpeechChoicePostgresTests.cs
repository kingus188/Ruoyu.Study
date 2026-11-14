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
public sealed class VocabularyPartOfSpeechChoicePostgresTests
{
    private const string Previous = "20261107010000_DropStorageReferenceSnapshots";
    private const string Question = """
        {"type":"PartOfSpeechChoice","prompt":"快乐地","anchorWord":"happiness","partOfSpeech":"adverb",
         "options":[{"text":"happy","isCorrect":false},{"text":"happily","isCorrect":true},
         {"text":"cheerful","isCorrect":false},{"text":"sadly","isCorrect":false}]}
        """;

    [Fact]
    public async Task FreeReviewSavesReusesAndGradesTargetMeaningWithAudioAndStatistics()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await fixture.CardAsync(word: "happily", meaning: "快乐地");
        await fixture.QuestionAsync(null, word: "happily", meaning: "快乐地");
        fixture.CatalogData = Question;
        await fixture.StartHttpAsync();

        var question = await NextAsync(fixture);
        var id = question.GetProperty("id").GetGuid();
        Assert.Equal("happiness", question.GetProperty("anchorWord").GetString());
        Assert.Equal("adverb", question.GetProperty("partOfSpeech").GetString());
        Assert.Equal("PartOfSpeechChoice", question.GetProperty("direction").GetString());
        Assert.DoesNotContain("isCorrect", question.GetRawText());
        Assert.DoesNotContain("correctOptionId", question.GetRawText());
        Assert.DoesNotContain("answerWord", question.GetRawText());
        Assert.Equal(id, (await NextAsync(fixture)).GetProperty("id").GetGuid());
        Assert.Single(fixture.Targets);

        var audioSource = new Mock<IVocabularyAudioSource>();
        audioSource.Setup(source => source.GetAsync("word-A", "book-A", "meaning-A", "en-GB", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VocabAudio("en-GB", "missing", null, null));
        await using (var context = fixture.Context())
        {
            var audio = new VocabularyAudioService(new VocabIssuedQuestionRepository(context), audioSource.Object);
            await Assert.ThrowsAsync<VocabAudioLockedException>(() => audio.GetAsync(id, fixture.StudentId, "en-GB"));
            audioSource.VerifyNoOtherCalls();
        }

        var wrong = question.GetProperty("options")[0].GetProperty("optionId").GetGuid();
        using var answer = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{id}/answer", new
        {
            studentId = fixture.StudentId, optionId = wrong, elapsedMs = 100,
            localDate = "2026-10-11", tzOffsetMinutes = 480,
        });
        answer.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
        Assert.Equal("Wrong", body.RootElement.GetProperty("data").GetProperty("result").GetString());

        await using var read = fixture.Context();
        var result = await new VocabularyAudioService(new VocabIssuedQuestionRepository(read), audioSource.Object)
            .GetAsync(id, fixture.StudentId, "en-GB");
        Assert.Equal("missing", result.Status);
        var stats = await new VocabularyErrorProneService(new VocabularyErrorProneRepository(read), fixture.Memory(read),
            Options.Create(new VocabularyErrorProneOptions { MinimumAttempts = 1 }), TimeProvider.System).GetAsync(fixture.StudentId);
        var row = Assert.Single(stats!.Items);
        Assert.Equal("happily", row.Word);
        Assert.Equal("快乐地", row.Meaning);
        Assert.Equal(new VocabularyErrorProneItem.Direction(1, 1, 0), row.PartOfSpeechChoice);
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_memory_card WHERE word_key='happily' AND meaning_key='快乐地'"));
    }

    [Fact]
    public async Task MigrationRepairsStampedSchemaAndGuardsDownAfterFirstPartOfSpeechQuestion()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        var original = await fixture.QuestionAsync(null);
        await using (var context = fixture.Context())
            await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE table_name='vocab_issued_question' AND column_name='part_of_speech'"));

        await using (var context = fixture.Context()) await context.Database.MigrateAsync();
        await fixture.ExecuteAsync("""
            ALTER TABLE vocab_issued_question DROP COLUMN anchor_word, DROP COLUMN part_of_speech;
            """);
        await using (var context = fixture.Context())
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        await using (var context = fixture.Context())
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        var invalid = await Assert.ThrowsAsync<PostgresException>(() =>
            fixture.ExecuteAsync($"UPDATE vocab_issued_question SET direction=7 WHERE id='{original.Id}'"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, invalid.SqlState);
        await fixture.ExecuteAsync($"UPDATE vocab_issued_question SET direction=7, anchor_word='happiness',part_of_speech='adverb' WHERE id='{original.Id}'");
        await using (var context = fixture.Context())
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => context.Database.GetService<IMigrator>().MigrateAsync(Previous));
            Assert.Contains("Part-of-speech questions prevent schema downgrade", error.MessageText);
        }
        Assert.Equal("1", await fixture.ScalarAsync("SELECT count(*) FROM vocab_issued_question WHERE direction=7"));
    }

    private static async Task<JsonElement> NextAsync(FreeReviewFixture fixture)
    {
        using var response = await fixture.Client.PostAsJsonAsync(fixture.Next(), new { });
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("data").GetProperty("question").Clone();
    }
}
