using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

[Collection(FreeReviewCollection.Name)]
public sealed class VocabularyNotebookSourcesPostgresTests
{
    private const string Previous = "20261116020000_AddVocabularyFamilyMeaningPair";
    private static readonly VocabNotebookActor Student = VocabNotebookActor.AsStudent();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartupAutomaticallyBackfillsLegacySourcesAndPreservesAllExistingFactsAsync(bool stamped)
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var db = fixture.Context()) await db.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await fixture.SeedStudentAsync(fixture.StudentId);
        await fixture.CardAsync(word: "ease");
        await fixture.QuestionAsync(null, word: "ease");
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_notebook_item
              (id,student_id,word_key,meaning_key,word,meaning,status,book_id,word_id,meaning_id,added_by,added_at,updated_at,
               family_source_word_key,family_source_word,family_source_word_id,family_relation_type,family_direction,
               family_only,family_relation_id,family_source_book_id,family_source_meaning_id)
            VALUES (gen_random_uuid(),'{fixture.StudentId}','eased','缓解','eased','缓解',1,'book-A','eased-id','eased-meaning',1,
              '2026-11-15T00:00:00Z','2026-11-15T00:00:00Z','ease','ease','ease-id','past_tense','outgoing',true,
              'past','book-A','ease-meaning'),
              (gen_random_uuid(),'{fixture.StudentId}','easing','正在缓解','easing','正在缓解',1,'book-A','easing-id','ing-meaning',1,
              '2026-11-15T00:00:00Z','2026-11-15T00:00:00Z','ease','ease','ease-id','ing_form','outgoing',false,
              NULL,NULL,NULL)
            """);
        var notebook = await fixture.ScalarAsync("SELECT jsonb_agg(to_jsonb(n) ORDER BY id)::text FROM vocab_notebook_item n");
        var learning = await fixture.FingerprintAsync();
        if (stamped)
            await fixture.ExecuteAsync("INSERT INTO \"__EFMigrationsHistory\" VALUES ('20261117000000_AddVocabularyNotebookSources','10.0.13')");
        await using (var db = fixture.Context())
        {
            await DatabaseInitializer.InitializeAsync(db, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(db, NullLoggerFactory.Instance);
            Assert.False(db.Database.HasPendingModelChanges());
        }
        Assert.Equal(notebook, await fixture.ScalarAsync("SELECT jsonb_agg(to_jsonb(n) ORDER BY id)::text FROM vocab_notebook_item n"));
        Assert.Equal(learning, await fixture.FingerprintAsync());
        await using (var db = fixture.Context())
        {
            var rows = await new VocabNotebookRepository(db).ListAsync(fixture.StudentId);
            Assert.Equal(2, rows.Count);
            var past = Assert.Single(rows.Single(row => row.WordKey == "eased").FamilySources);
            Assert.True(past.HasMeaningPair);
            Assert.Equal(new("eased-id", "book-A", "eased-meaning"), past.Target);
            Assert.False(Assert.Single(rows.Single(row => row.WordKey == "easing").FamilySources).HasMeaningPair);
            Assert.Equal("2", await fixture.ScalarAsync("SELECT count(*)::text FROM vocab_notebook_family_source"));
            var refused = await Assert.ThrowsAsync<PostgresException>(() => db.Database.GetService<IMigrator>().MigrateAsync(Previous));
            Assert.Contains("Notebook family sources prevent schema downgrade", refused.MessageText);
        }
        Assert.Equal(notebook, await fixture.ScalarAsync("SELECT jsonb_agg(to_jsonb(n) ORDER BY id)::text FROM vocab_notebook_item n"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SameSpellingFormsMergeWithoutLosingRelationsInOneBatchOrConcurrentlyAsync(bool concurrent)
    {
        await using var fixture = await SourceAsync();
        await using var first = fixture.Context();
        await using var second = fixture.Context();
        var catalog = Catalog();
        var a = Family(fixture, first, catalog);
        var b = Family(fixture, second, catalog);
        var learning = await fixture.FingerprintAsync();
        IReadOnlyList<VocabularyFamilyAddResult> results;
        if (concurrent)
            results = (await Task.WhenAll(a.AddAsync(fixture.StudentId, Student, "ease", [new("past", "eased-meaning")], default),
                b.AddAsync(fixture.StudentId, Student, "ease", [new("participle", "eased-meaning")], default))).SelectMany(batch => batch).ToArray();
        else
            results = await a.AddAsync(fixture.StudentId, Student, "ease", [new("past", "eased-meaning"), new("participle", "eased-meaning")], default);
        Assert.Equal(["added", "linked"], results.Select(result => result.Status).Order());
        var candidates = await a.CandidatesAsync(fixture.StudentId, Student, "ease", default);
        Assert.All(candidates.WordForms, row => Assert.All(row.Meanings, meaning => Assert.False(meaning.CanSelect)));
        var repeated = await b.AddAsync(fixture.StudentId, Student, "ease", [new("past", "eased-meaning"), new("participle", "eased-meaning")], default);
        Assert.All(repeated, result => Assert.Equal("in-notebook", result.Status));
        var item = Assert.Single(await new VocabNotebookRepository(first).ListAsync(fixture.StudentId));
        Assert.Equal(["past_participle", "past_tense"], item.FamilySources.Select(source => source.RelationType).Order());
        Assert.Equal(learning, await fixture.FingerprintAsync());
        var observed = new HashSet<string>();
        for (var i = 0; i < 100; i++)
            observed.Add((await Notebook(first).ReadVerifiedFamilyAsync(fixture.StudentId, item.Key, default))!.Value.Source.RelationType);
        Assert.Equal(2, observed.Count);
        await Notebook(first).RemoveAsync(fixture.StudentId, Student, item.Id);
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*)::text FROM vocab_notebook_family_source"));
        Assert.Equal(learning, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task LearnedMeaningAcceptsBothRelationsWithoutResettingItsCardAsync()
    {
        await using var fixture = await SourceAsync();
        await fixture.CardAsync(word: "eased", meaning: "缓解");
        var learning = await fixture.FingerprintAsync();
        await using var db = fixture.Context();
        var service = Family(fixture, db, Catalog());
        var candidates = await service.CandidatesAsync(fixture.StudentId, Student, "ease", default);
        Assert.All(candidates.WordForms, row => Assert.True(Assert.Single(row.Meanings).CanSelect));
        await service.AddAsync(fixture.StudentId, Student, "ease", [new("past", "eased-meaning")], default);
        await service.AddAsync(fixture.StudentId, VocabNotebookActor.AsTeacher(Guid.NewGuid()), "ease", [new("participle", "eased-meaning")], default);
        var row = Assert.Single(await new VocabNotebookRepository(db).ListAsync(fixture.StudentId));
        Assert.Equal(VocabNotebookActorType.Teacher, row.AddedBy);
        Assert.Equal(2, row.FamilySources.Count);
        Assert.Equal(learning, await fixture.FingerprintAsync());
    }

    [Fact]
    public async Task VerifiedSourcesUpgradeIndependentlyAndKeepTheirOwnCatalogTargetsAsync()
    {
        await using var fixture = await SourceAsync();
        await fixture.ExecuteAsync($"""
            INSERT INTO vocab_notebook_item
              (id,student_id,word_key,meaning_key,word,meaning,status,book_id,word_id,meaning_id,added_by,added_at,updated_at)
            VALUES (gen_random_uuid(),'{fixture.StudentId}','eased','缓解','eased','缓解',1,'old-book','old-eased','old-meaning',1,
              '2026-11-10T00:00:00Z','2026-11-10T00:00:00Z')
            """);
        await using var db = fixture.Context();
        var selections = new VocabularyFamilySelection[] { new("past", "eased-meaning"), new("participle", "participle-meaning") };
        await Family(fixture, db, Catalog(verified: false, differentTarget: true))
            .AddAsync(fixture.StudentId, Student, "ease", selections, default);
        var verified = Family(fixture, db, Catalog(differentTarget: true));
        var results = await verified.AddAsync(fixture.StudentId, Student, "ease", selections, default);
        Assert.All(results, result => Assert.Equal("linked", result.Status));
        var row = Assert.Single(await new VocabNotebookRepository(db).ListAsync(fixture.StudentId));
        Assert.False(row.FamilyOnly);
        Assert.Equal(new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero), row.AddedAt);
        Assert.Equal("old-book", row.BookId);
        Assert.Equal(2, row.FamilySources.Count);
        Assert.All(row.FamilySources, source => Assert.True(source.HasMeaningPair));
        Assert.Equal("2", await fixture.ScalarAsync("SELECT count(*)::text FROM vocab_notebook_family_source"));
        for (var i = 0; i < 20; i++)
        {
            var selected = (await Notebook(db).ReadVerifiedFamilyAsync(fixture.StudentId, row.Key, default))!.Value;
            Assert.Equal(selected.Source.Target!.BookId, selected.Location.BookId);
            Assert.Equal(selected.Source.Target.MeaningId, selected.Location.Entry.MeaningId);
        }
        var teacher = VocabNotebookActor.AsTeacher(Guid.NewGuid());
        var repeated = await verified.AddAsync(fixture.StudentId, teacher, "ease", selections, default);
        Assert.All(repeated, result => Assert.Equal("in-notebook", result.Status));
        row = Assert.Single(await new VocabNotebookRepository(db).ListAsync(fixture.StudentId));
        Assert.Equal(teacher.TeacherId, row.AddedByTeacherId);
    }

    [Fact]
    public async Task RecreatedCatalogRelationRefreshesItsIdWithoutDuplicatingTheStoredIdentityAsync()
    {
        await using var fixture = await SourceAsync();
        await using var db = fixture.Context();
        await Family(fixture, db, Catalog()).AddAsync(fixture.StudentId, Student, "ease", [new("past", "eased-meaning")], default);
        var sourceId = await fixture.ScalarAsync("SELECT id::text FROM vocab_notebook_family_source");
        var result = await Family(fixture, db, Catalog(suffix: "-new"))
            .AddAsync(fixture.StudentId, Student, "ease", [new("past-new", "eased-meaning")], default);
        Assert.Equal("linked", Assert.Single(result).Status);
        var item = Assert.Single(await new VocabNotebookRepository(db).ListAsync(fixture.StudentId));
        Assert.Equal("past-new", Assert.Single(item.FamilySources).RelationId);
        Assert.Equal(sourceId, await fixture.ScalarAsync("SELECT id::text FROM vocab_notebook_family_source"));
    }

    private static async Task<FreeReviewFixture> SourceAsync()
    {
        var fixture = await FreeReviewFixture.CreateAsync();
        await fixture.CardAsync(word: "ease", meaning: "减轻");
        await fixture.QuestionAsync(null, word: "ease", meaning: "减轻", wordId: "ease-id", meaningId: "ease-meaning");
        await fixture.ExecuteAsync("UPDATE vocab_memory_card SET stability=30");
        return fixture;
    }

    private static IVocabularyFamilyCatalog Catalog(bool verified = true, bool differentTarget = false, string suffix = "")
    {
        var target = new VocabCatalogMeaning("eased-id", "eased", "eased", null, null, "book-A", "Test", "eased-meaning", "v.", "缓解", "缓解");
        var participle = differentTarget ? target with { BookId = "book-B", WordId = "other-eased", MeaningId = "participle-meaning" } : target;
        IReadOnlyList<VocabularyFamilyMeaningPair> Pairs(VocabCatalogMeaning meaning) => verified
            ? [new(new("ease-id", "book-A", "ease-meaning"), new(meaning.WordId, meaning.BookId, meaning.MeaningId))] : [];
        IReadOnlyList<VocabularyFamilyRelation> relations = [
            new("past" + suffix, "past_tense", "outgoing", null, "eased", "eased", [target], Pairs(target)),
            new("participle" + suffix, "past_participle", "outgoing", null, "eased", "eased", [participle], Pairs(participle))];
        var catalog = new Mock<IVocabularyFamilyCatalog>(MockBehavior.Strict);
        catalog.Setup(client => client.GetFamilyAsync("ease-id", It.IsAny<CancellationToken>())).ReturnsAsync(relations);
        return catalog.Object;
    }

    private static VocabularyFamilyService Family(FreeReviewFixture f, StudentDbContext db, IVocabularyFamilyCatalog catalog) =>
        new(new VocabularyWordListRepository(db), new VocabNotebookRepository(db), catalog, f.Memory(db), Notebook(db), TimeProvider.System);

    private static VocabularyNotebookService Notebook(StudentDbContext db) => new(new StudentProfileRepository(db), new VocabNotebookRepository(db),
        new MemoryCardRepository(db), Mock.Of<IVocabularyNotebookCatalog>(), new UnitOfWork(db));
}
