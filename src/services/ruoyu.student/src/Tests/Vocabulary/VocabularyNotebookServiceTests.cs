using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// ADR-0027 学生生词本：引用已有释义、投稿、审核结果同步、删除权限，以及生词本条目
/// 先于 Plan Scope 成为当日新词（InMemory，伪造 Lexarbor 端口）。
/// </summary>
public sealed class VocabularyNotebookServiceTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 11, 1);

    private readonly StudentDbContext _dbContext;
    private readonly StubCatalog _catalog = new();
    private readonly VocabularyNotebookService _service;
    private readonly Guid _studentId = Guid.NewGuid();
    private readonly Guid _teacherId = Guid.NewGuid();

    public VocabularyNotebookServiceTests()
    {
        _dbContext = new StudentDbContext(new DbContextOptionsBuilder<StudentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _dbContext.Database.EnsureCreated();
        _dbContext.StudentProfiles.Add(new StudentProfileEntity { Id = _studentId, Name = "s" });
        _dbContext.SaveChanges();
        _service = new VocabularyNotebookService(
            new StudentProfileRepository(_dbContext),
            new VocabNotebookRepository(_dbContext),
            new MemoryCardRepository(_dbContext),
            _catalog,
            new UnitOfWork(_dbContext));
    }

    public void Dispose() => _dbContext.Dispose();

    private VocabNotebookActor Teacher => VocabNotebookActor.AsTeacher(_teacherId);

    [Fact]
    public async Task AddExisting_ReferencesTheCatalogMeaning_AndRejectsUnknownMeanings()
    {
        _catalog.Meanings.Add(Meaning("apple", "苹果"));

        var entry = await _service.AddExistingAsync(_studentId, VocabNotebookActor.AsStudent(), "apple", "mid-apple");

        Assert.Equal(VocabNotebookItemStatus.Ready, entry.Item.Status);
        Assert.Equal(("book-1", "wid-apple", "mid-apple"), (entry.Item.BookId, entry.Item.WordId, entry.Item.MeaningId));
        Assert.Equal(new CardKey("apple", "苹果"), entry.Item.Key);
        Assert.False(entry.Learned);
        await Assert.ThrowsAsync<VocabNotebookMeaningNotFoundException>(
            () => _service.AddExistingAsync(_studentId, VocabNotebookActor.AsStudent(), "apple", "missing"));
        await Assert.ThrowsAsync<VocabStudentNotFoundException>(
            () => _service.AddExistingAsync(Guid.NewGuid(), VocabNotebookActor.AsStudent(), "apple", "mid-apple"));
    }

    [Fact]
    public async Task ReAdding_MergesByCardKey_AndATeacherTakesOverTheItem()
    {
        _catalog.Meanings.Add(Meaning("apple", "苹果"));
        var first = await _service.AddExistingAsync(_studentId, VocabNotebookActor.AsStudent(), "apple", "mid-apple");

        var second = await _service.AddExistingAsync(_studentId, Teacher, "apple", "mid-apple");

        Assert.Equal(first.Item.Id, second.Item.Id);
        Assert.Equal(VocabNotebookActorType.Teacher, second.Item.AddedBy);
        Assert.Single(await _service.ListAsync(_studentId));
        await Assert.ThrowsAsync<VocabNotebookRemovalForbiddenException>(
            () => _service.RemoveAsync(_studentId, VocabNotebookActor.AsStudent(), first.Item.Id));
        await _service.RemoveAsync(_studentId, Teacher, first.Item.Id);
        Assert.Empty(await _service.ListAsync(_studentId));
    }

    [Fact]
    public async Task Submissions_FollowTheReviewResult()
    {
        var kept = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现");
        var changed = await _service.SubmitAsync(_studentId, Teacher, "zeal", null, "热情心");
        var rejected = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "qwzx", null, "乱码");
        Assert.All([kept, changed, rejected], entry => Assert.Equal(VocabNotebookItemStatus.Pending, entry.Item.Status));

        _catalog.Approve(kept.Item.SubmissionId!, "意外发现");
        _catalog.Approve(changed.Item.SubmissionId!, "热情");
        _catalog.Reject(rejected.Item.SubmissionId!);
        var items = (await _service.ListAsync(_studentId)).Select(entry => entry.Item).ToList();

        Assert.Equal(2, items.Count);
        var keptItem = Assert.Single(items, item => item.WordKey == "serendipity");
        Assert.Equal((VocabNotebookItemStatus.Ready, "意外发现", kept.Item.Id), (keptItem.Status, keptItem.MeaningKey, keptItem.Id));
        var changedItem = Assert.Single(items, item => item.WordKey == "zeal");
        Assert.Equal(("热情", VocabNotebookActorType.Teacher), (changedItem.MeaningKey, changedItem.AddedBy));
        Assert.Equal("book-s", changedItem.BookId);
    }

    [Fact]
    public async Task ReviewSync_IsBestEffort()
    {
        var pending = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现");
        _catalog.Unavailable = true;

        var items = await _service.ListAsync(_studentId);

        Assert.Equal(pending.Item.Id, Assert.Single(items).Item.Id);
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => _service.SearchAsync("apple"));
    }

    [Fact]
    public async Task Validation_RejectsMissingOrOversizedText()
    {
        await Assert.ThrowsAsync<VocabNotebookInvalidException>(
            () => _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), " ", null, "x"));
        await Assert.ThrowsAsync<VocabNotebookInvalidException>(
            () => _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "word", null, new string('x', 501)));
        await Assert.ThrowsAsync<VocabNotebookInvalidException>(() => _service.SearchAsync(""));
    }

    [Fact]
    public async Task NotebookMeanings_ComeBeforeThePlanScope_AndPendingOnesUseTheSubmission()
    {
        _catalog.Meanings.Add(Meaning("apple", "苹果"));
        var scopeReader = new ScopeReader([new("wid-w1", "w1", "mid-w1", "m1", null), new("wid-w2", "w2", "mid-w2", "m2", null)]);
        var generator = new Generator();
        var planService = new VocabularyPlanService(
            new VocabPlanRepository(_dbContext), new VocabPlanChangeRepository(_dbContext), new VocabPlanDayRepository(_dbContext),
            new PlanScopeReader(), new UnitOfWork(_dbContext));
        var memory = new VocabularyMemoryService(new MemoryCardRepository(_dbContext), new MemoryReviewLogRepository(_dbContext),
            new UnitOfWork(_dbContext), Options.Create(new VocabularyFsrsOptions()));
        var learning = new VocabularyLearningService(
            new StudentProfileRepository(_dbContext), new VocabPlanRepository(_dbContext), new VocabPlanDayRepository(_dbContext),
            new VocabIssuedQuestionRepository(_dbContext), new VocabAttemptRepository(_dbContext), new MemoryCardRepository(_dbContext),
            memory, planService, scopeReader, generator, new UnitOfWork(_dbContext),
            Options.Create(new VocabularyLearningOptions()), pickIndex: _ => 0, notebookSource: _service);
        await planService.CreateAsync(_studentId, VocabPlanActor.AsStudent(), "book-1", null, 2);
        await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现");
        await _service.AddExistingAsync(_studentId, Teacher, "apple", "mid-apple");

        var today = await learning.GetTodayAsync(_studentId, Day);
        var first = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, Day)).Question!;

        Assert.Equal(2, today.NewWordsTarget);
        Assert.Equal(("serendipity", VocabNotebook.SubmissionBookId), (first.WordKey, first.BookId));
        Assert.Equal(VocabNotebook.SubmissionBookId, generator.Requests[0].BookId);
        await learning.AnswerAsync(first.Id, _studentId, first.CorrectOptionId, false, 100, Day);
        var second = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, Day)).Question!;
        Assert.Equal(("apple", "book-1"), (second.WordKey, second.BookId));
        Assert.DoesNotContain(generator.Requests, request => request.WordId == "wid-w1");
        Assert.True((await _service.ListAsync(_studentId)).Single(entry => entry.Item.WordKey == "serendipity").Learned);
    }

    private static VocabCatalogMeaning Meaning(string word, string meaning) =>
        new($"wid-{word}", word, word, null, null, "book-1", "Book", $"mid-{word}", "n.", meaning, meaning);

    private sealed class StubCatalog : IVocabularyNotebookCatalog
    {
        private readonly Dictionary<string, VocabMeaningSubmission> _submissions = [];

        public List<VocabCatalogMeaning> Meanings { get; } = [];

        public bool Unavailable { get; set; }

        public Task<IReadOnlyList<VocabCatalogMeaning>> SearchAsync(string keyword, CancellationToken cancellationToken = default)
        {
            if (Unavailable) throw new VocabCatalogUnavailableException();
            return Task.FromResult<IReadOnlyList<VocabCatalogMeaning>>(
                Meanings.Where(meaning => meaning.WordKey.StartsWith(keyword.ToLowerInvariant(), StringComparison.Ordinal)).ToList());
        }

        public Task<VocabMeaningSubmission> SubmitAsync(string word, string? partOfSpeech, string meaning, CancellationToken cancellationToken = default)
        {
            if (Unavailable) throw new VocabCatalogUnavailableException();
            var submission = new VocabMeaningSubmission($"sub-{word}", VocabSubmissionStatus.Pending, word, partOfSpeech, meaning,
                word.ToLowerInvariant(), meaning, false, null, null, null, null, null, null, null, null);
            _submissions[submission.Id] = submission;
            return Task.FromResult(submission);
        }

        public Task<IReadOnlyList<VocabMeaningSubmission>> LookupAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default)
        {
            if (Unavailable) throw new VocabCatalogUnavailableException();
            return Task.FromResult<IReadOnlyList<VocabMeaningSubmission>>(
                ids.Where(_submissions.ContainsKey).Select(id => _submissions[id]).ToList());
        }

        public void Approve(string id, string meaning)
        {
            var submission = _submissions[id];
            _submissions[id] = submission with
            {
                Status = VocabSubmissionStatus.Approved,
                DefinitionKept = meaning == submission.Meaning,
                ResultBookId = "book-s", ResultWordId = "wid-" + submission.WordKey, ResultMeaningId = "mid-" + meaning,
                ResultWord = submission.Word, ResultMeaning = meaning, ResultWordKey = submission.WordKey, ResultMeaningKey = meaning,
            };
        }

        public void Reject(string id) => _submissions[id] = _submissions[id] with { Status = VocabSubmissionStatus.Rejected };
    }

    private sealed class ScopeReader(List<VocabularyScopeEntry> entries) : IVocabularyScopeEntryReader
    {
        public Task<IReadOnlyList<VocabularyScopeEntry>> ReadOrderedScopeEntriesAsync(
            string bookId, IReadOnlyList<string>? unitIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VocabularyScopeEntry>>(entries);
    }

    private sealed class PlanScopeReader : IVocabularyPlanScopeReader
    {
        public Task<VocabularyPlanScope> ReadScopeAsync(IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken = default) =>
            Task.FromResult(new VocabularyPlanScope(2));
    }

    private sealed class Generator : IVocabularyQuestionGenerator
    {
        public List<VocabQuestionSpec> Requests { get; } = [];

        public Task<VocabGeneratedQuestion?> CreateAsync(VocabQuestionSpec spec, CancellationToken cancellationToken = default)
        {
            Requests.Add(spec);
            return Task.FromResult<VocabGeneratedQuestion?>(new VocabGeneratedQuestion(
                "prompt-" + spec.MeaningId,
                [new("right", true), new("a", false), new("b", false), new("c", false)]));
        }
    }
}
