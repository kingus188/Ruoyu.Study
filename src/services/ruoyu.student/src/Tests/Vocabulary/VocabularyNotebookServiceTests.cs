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
/// Rejected submissions stay as rejected items with the reason, are never learned, and rank below pending and ready.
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
        _catalog.Reject(rejected.Item.SubmissionId!, "  不是英文单词  ");
        var items = (await _service.ListAsync(_studentId)).Select(entry => entry.Item).ToList();

        Assert.Equal(3, items.Count);
        var keptItem = Assert.Single(items, item => item.WordKey == "serendipity");
        Assert.Equal((VocabNotebookItemStatus.Ready, "意外发现", kept.Item.Id), (keptItem.Status, keptItem.MeaningKey, keptItem.Id));
        var changedItem = Assert.Single(items, item => item.WordKey == "zeal");
        Assert.Equal(("热情", VocabNotebookActorType.Teacher), (changedItem.MeaningKey, changedItem.AddedBy));
        Assert.Equal("book-s", changedItem.BookId);
        var rejectedItem = Assert.Single(items, item => item.WordKey == "qwzx");
        Assert.Equal((VocabNotebookItemStatus.Rejected, "不是英文单词", rejected.Item.Id), (rejectedItem.Status, rejectedItem.ReviewComment, rejectedItem.Id));
    }

    [Fact]
    public async Task ARejectedSubmission_KeepsTheItemWithTheReason_AndIsNotSyncedAgain()
    {
        var pending = await _service.SubmitAsync(_studentId, Teacher, "qwzx", "n.", "乱码");
        _catalog.Reject(pending.Item.SubmissionId!, "  不是英文单词  ");

        var item = Assert.Single(await _service.ListAsync(_studentId)).Item;

        Assert.Equal(VocabNotebookItemStatus.Rejected, item.Status);
        Assert.Equal("不是英文单词", item.ReviewComment);
        Assert.Equal(pending.Item.SubmissionId, item.SubmissionId);
        Assert.Equal((pending.Item.Id, "qwzx", "n.", "乱码"), (item.Id, item.Word, item.PartOfSpeech, item.Meaning));
        Assert.Equal((VocabNotebookActorType.Teacher, (Guid?)_teacherId), (item.AddedBy, item.AddedByTeacherId));
        Assert.Equal(pending.Item.AddedAt, item.AddedAt);
        Assert.True(item.UpdatedAt >= pending.Item.UpdatedAt);
        Assert.Null(item.BookId);
        var lookups = _catalog.Lookups;
        await _service.ListAsync(_studentId);
        await _service.ReadNewWordSourcesAsync(_studentId);
        Assert.Equal(lookups, _catalog.Lookups);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData(" 太长 ", "太长")]
    public async Task ARejectionReason_IsTrimmedAndAnEmptyOneIsNull(string? comment, string? stored)
    {
        var pending = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "qwzx", null, "乱码");
        _catalog.Reject(pending.Item.SubmissionId!, comment);

        Assert.Equal(stored, Assert.Single(await _service.ListAsync(_studentId)).Item.ReviewComment);
    }

    [Fact]
    public async Task ARejectionReasonLongerThanLexarborsMaximum_IsCutWithoutSplittingACharacter()
    {
        var first = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "qwzx", null, "乱码");
        var second = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "zxqw", null, "乱码");
        _catalog.Reject(first.Item.SubmissionId!, new string('长', 600));
        _catalog.Reject(second.Item.SubmissionId!, new string('a', 499) + "😀" + "b");

        var items = (await _service.ListAsync(_studentId)).ToDictionary(entry => entry.Item.WordKey, entry => entry.Item.ReviewComment);

        Assert.Equal(new string('长', 500), items["qwzx"]);
        Assert.Equal(new string('a', 499), items["zxqw"]);
    }

    [Fact]
    public async Task ASharedRejectedSubmission_RejectsEachStudentsOwnItem()
    {
        var other = Guid.NewGuid();
        _dbContext.StudentProfiles.Add(new StudentProfileEntity { Id = other, Name = "t" });
        await _dbContext.SaveChangesAsync();
        var mine = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "qwzx", null, "乱码");
        var theirs = await _service.SubmitAsync(other, Teacher, "qwzx", null, "乱码");
        Assert.Equal(mine.Item.SubmissionId, theirs.Item.SubmissionId);
        _catalog.Reject(mine.Item.SubmissionId!, "不是英文单词");

        var myItems = await _service.ListAsync(_studentId);
        var theirItems = await _service.ListAsync(other);

        Assert.Equal(mine.Item.Id, Assert.Single(myItems).Item.Id);
        Assert.Equal(theirs.Item.Id, Assert.Single(theirItems).Item.Id);
        Assert.All(myItems.Concat(theirItems), entry => Assert.Equal((VocabNotebookItemStatus.Rejected, "不是英文单词"),
            (entry.Item.Status, entry.Item.ReviewComment)));
    }

    [Fact]
    public async Task ARejectedItem_FollowsTheExistingRemovalRule()
    {
        var own = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "qwzx", null, "乱码");
        var teachers = await _service.SubmitAsync(_studentId, Teacher, "zxqw", null, "乱码");
        _catalog.Reject(own.Item.SubmissionId!, null);
        _catalog.Reject(teachers.Item.SubmissionId!, null);
        Assert.All(await _service.ListAsync(_studentId), entry => Assert.Equal(VocabNotebookItemStatus.Rejected, entry.Item.Status));

        await Assert.ThrowsAsync<VocabNotebookRemovalForbiddenException>(
            () => _service.RemoveAsync(_studentId, VocabNotebookActor.AsStudent(), teachers.Item.Id));
        await _service.RemoveAsync(_studentId, VocabNotebookActor.AsStudent(), own.Item.Id);
        await _service.RemoveAsync(_studentId, Teacher, teachers.Item.Id);
        Assert.Empty(await _service.ListAsync(_studentId));
    }

    [Fact]
    public async Task AddingTheSameMeaningFromTheCatalog_ReplacesTheRejectedState()
    {
        _catalog.Meanings.Add(Meaning("apple", "苹果"));
        var rejected = await _service.SubmitAsync(_studentId, Teacher, "apple", "n.", "苹果");
        _catalog.Reject(rejected.Item.SubmissionId!, "词库里已有");
        await _service.ListAsync(_studentId);

        var entry = await _service.AddExistingAsync(_studentId, VocabNotebookActor.AsStudent(), "apple", "mid-apple");

        Assert.Equal(rejected.Item.Id, entry.Item.Id);
        Assert.Equal(VocabNotebookItemStatus.Ready, entry.Item.Status);
        Assert.Equal(("book-1", "wid-apple", "mid-apple", (string?)null), (entry.Item.BookId, entry.Item.WordId, entry.Item.MeaningId, entry.Item.SubmissionId));
        Assert.Null(entry.Item.ReviewComment);
        Assert.Equal((VocabNotebookActorType.Teacher, rejected.Item.AddedAt), (entry.Item.AddedBy, entry.Item.AddedAt));
        Assert.Equal(VocabNotebookItemStatus.Ready, Assert.Single(await _service.ListAsync(_studentId)).Item.Status);
    }

    [Fact]
    public async Task SubmittingTheSameTextAgain_ReplacesTheRejectedStateWithTheNewSubmission()
    {
        var rejected = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "qwzx", null, "乱码");
        _catalog.Reject(rejected.Item.SubmissionId!, "不是英文单词");
        await _service.ListAsync(_studentId);
        _catalog.NextSubmissionSuffix = "-2";

        var entry = await _service.SubmitAsync(_studentId, Teacher, "qwzx", "n.", "乱码");

        Assert.Equal(rejected.Item.Id, entry.Item.Id);
        Assert.Equal((VocabNotebookItemStatus.Pending, "sub-qwzx-2", "n."), (entry.Item.Status, entry.Item.SubmissionId, entry.Item.PartOfSpeech));
        Assert.Null(entry.Item.ReviewComment);
        Assert.Equal((VocabNotebookActorType.Teacher, rejected.Item.AddedAt), (entry.Item.AddedBy, entry.Item.AddedAt));
        var listed = Assert.Single(await _service.ListAsync(_studentId)).Item;
        Assert.Equal((VocabNotebookItemStatus.Pending, "sub-qwzx-2"), (listed.Status, listed.SubmissionId));
        Assert.Equal("sub-qwzx-2", Assert.Single(await _service.ReadNewWordSourcesAsync(_studentId)).Entry.WordId);
    }

    [Fact]
    public async Task APendingOrReadyItem_IsNotReplacedByALowerRank()
    {
        _catalog.Meanings.Add(Meaning("apple", "苹果"));
        var ready = await _service.AddExistingAsync(_studentId, VocabNotebookActor.AsStudent(), "apple", "mid-apple");

        var again = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "apple", "n.", "苹果");

        Assert.Equal((ready.Item.Id, VocabNotebookItemStatus.Ready, "mid-apple"), (again.Item.Id, again.Item.Status, again.Item.MeaningId));
        Assert.Null(again.Item.SubmissionId);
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

    [Fact]
    public async Task ARejectedItem_IsNeverANewWord_AndItsMemoryCardAndAttemptsStay()
    {
        var (learning, generator) = await LearningAsync(
            [new("wid-w1", "w1", "mid-w1", "m1", null), new("wid-w2", "w2", "mid-w2", "m2", null), new("wid-w3", "w3", "mid-w3", "m3", null)]);
        var learned = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现");
        var first = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, Day)).Question!;
        Assert.Equal(("serendipity", VocabNotebook.SubmissionBookId), (first.WordKey, first.BookId));
        await learning.AnswerAsync(first.Id, _studentId, first.CorrectOptionId, false, 100, Day);
        var card = await CardAsync("serendipity");
        var attempts = await _dbContext.VocabAttempts.AsNoTracking().Select(attempt => attempt.IssuedQuestionId).ToListAsync();
        var unlearned = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "qwzx", null, "乱码");
        _catalog.Reject(learned.Item.SubmissionId!, "释义不准确");
        _catalog.Reject(unlearned.Item.SubmissionId!, null);

        Assert.Empty(await _service.ReadNewWordSourcesAsync(_studentId));
        Assert.All(await _service.ListAsync(_studentId), entry => Assert.Equal(VocabNotebookItemStatus.Rejected, entry.Item.Status));
        Assert.Equal(card, await CardAsync("serendipity"));
        Assert.Equal(attempts, await _dbContext.VocabAttempts.AsNoTracking().Select(attempt => attempt.IssuedQuestionId).ToListAsync());

        generator.Requests.Clear();
        var nextDay = Day.AddDays(1);
        Assert.Equal(2, (await learning.GetTodayAsync(_studentId, nextDay)).NewWordsTarget);
        var next = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, nextDay)).Question!;
        Assert.Equal("book-1", next.BookId);
        Assert.DoesNotContain(generator.Requests, request => request.BookId == VocabNotebook.SubmissionBookId);
    }

    private async Task<(int State, int Reps, DateTimeOffset DueAt, int Version)> CardAsync(string wordKey)
    {
        var card = await _dbContext.MemoryCards.AsNoTracking().SingleAsync(entry => entry.StudentId == _studentId && entry.WordKey == wordKey);
        return (card.State, card.Reps, card.DueAt, card.Version);
    }

    private async Task<(VocabularyLearningService Learning, Generator Generator)> LearningAsync(List<VocabularyScopeEntry> scope)
    {
        var generator = new Generator();
        var planService = new VocabularyPlanService(
            new VocabPlanRepository(_dbContext), new VocabPlanChangeRepository(_dbContext), new VocabPlanDayRepository(_dbContext),
            new PlanScopeReader(), new UnitOfWork(_dbContext));
        var memory = new VocabularyMemoryService(new MemoryCardRepository(_dbContext), new MemoryReviewLogRepository(_dbContext),
            new UnitOfWork(_dbContext), Options.Create(new VocabularyFsrsOptions()));
        var learning = new VocabularyLearningService(
            new StudentProfileRepository(_dbContext), new VocabPlanRepository(_dbContext), new VocabPlanDayRepository(_dbContext),
            new VocabIssuedQuestionRepository(_dbContext), new VocabAttemptRepository(_dbContext), new MemoryCardRepository(_dbContext),
            memory, planService, new ScopeReader(scope), generator, new UnitOfWork(_dbContext),
            Options.Create(new VocabularyLearningOptions()), pickIndex: _ => 0, notebookSource: _service);
        await planService.CreateAsync(_studentId, VocabPlanActor.AsStudent(), "book-1", null, 2);
        return (learning, generator);
    }

    private static VocabCatalogMeaning Meaning(string word, string meaning) =>
        new($"wid-{word}", word, word, null, null, "book-1", "Book", $"mid-{word}", "n.", meaning, meaning);

    private sealed class StubCatalog : IVocabularyNotebookCatalog
    {
        private readonly Dictionary<string, VocabMeaningSubmission> _submissions = [];

        public List<VocabCatalogMeaning> Meanings { get; } = [];

        public bool Unavailable { get; set; }

        public int Lookups { get; private set; }

        /// <summary>Lexarbor answers a new pending submission for text it rejected before.</summary>
        public string NextSubmissionSuffix { get; set; } = string.Empty;

        public Task<IReadOnlyList<VocabCatalogMeaning>> SearchAsync(string keyword, CancellationToken cancellationToken = default)
        {
            if (Unavailable) throw new VocabCatalogUnavailableException();
            return Task.FromResult<IReadOnlyList<VocabCatalogMeaning>>(
                Meanings.Where(meaning => meaning.WordKey.StartsWith(keyword.ToLowerInvariant(), StringComparison.Ordinal)).ToList());
        }

        public Task<VocabMeaningSubmission> SubmitAsync(string word, string? partOfSpeech, string meaning, CancellationToken cancellationToken = default)
        {
            if (Unavailable) throw new VocabCatalogUnavailableException();
            var submission = new VocabMeaningSubmission($"sub-{word}{NextSubmissionSuffix}", VocabSubmissionStatus.Pending, word, partOfSpeech, meaning,
                word.ToLowerInvariant(), meaning, false, null, null, null, null, null, null, null, null);
            _submissions[submission.Id] = submission;
            return Task.FromResult(submission);
        }

        public Task<IReadOnlyList<VocabMeaningSubmission>> LookupAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default)
        {
            if (Unavailable) throw new VocabCatalogUnavailableException();
            Lookups++;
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

        public void Reject(string id, string? comment) =>
            _submissions[id] = _submissions[id] with { Status = VocabSubmissionStatus.Rejected, ReviewComment = comment };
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
