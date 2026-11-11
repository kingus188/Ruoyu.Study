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
/// A rejected item can be edited and resubmitted by either actor; the race paths on PostgreSQL are in VocabularyNotebookResubmitPostgresTests.
/// An approval with changed text marks the ready item as revised with the entered text and the note; merges carry the mark.
/// Learning waits for approval: a pending item is not a new word, and a card learned from one before that rule is paused
/// until the submission is approved, then continues at the approved meaning.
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
        Assert.Empty(await _service.ReadNewWordSourcesAsync(_studentId));
        _catalog.Approve("sub-qwzx-2", "乱码");
        Assert.Equal("mid-乱码", Assert.Single(await _service.ReadNewWordSourcesAsync(_studentId)).Entry.MeaningId);
    }

    [Fact]
    public async Task ResubmittingUnchangedText_CreatesANewSubmission_AndTheItemIsLearnedOnceApproved()
    {
        var rejected = await RejectedAsync(Teacher, "qwzx", "n.", "乱码", "不是英文单词");
        _catalog.NextSubmissionSuffix = "-2";

        var entry = await _service.ResubmitAsync(_studentId, rejected.Id, " qwzx ", "n.", " 乱码 ");

        Assert.Equal(["sub-qwzx", "sub-qwzx-2"], _catalog.Submitted);
        Assert.Equal((rejected.Id, VocabNotebookItemStatus.Pending, "sub-qwzx-2"), (entry.Item.Id, entry.Item.Status, entry.Item.SubmissionId));
        Assert.Null(entry.Item.ReviewComment);
        Assert.Equal((VocabNotebookActorType.Teacher, (Guid?)_teacherId, rejected.AddedAt),
            (entry.Item.AddedBy, entry.Item.AddedByTeacherId, entry.Item.AddedAt));
        var listed = Assert.Single(await _service.ListAsync(_studentId)).Item;
        Assert.Equal((rejected.Id, VocabNotebookItemStatus.Pending, "sub-qwzx-2", (string?)null),
            (listed.Id, listed.Status, listed.SubmissionId, listed.ReviewComment));
        Assert.Empty(await _service.ReadNewWordSourcesAsync(_studentId));
        _catalog.Approve("sub-qwzx-2", "乱码");
        var source = Assert.Single(await _service.ReadNewWordSourcesAsync(_studentId));
        Assert.Equal(("book-s", "mid-乱码"), (source.BookId, source.Entry.MeaningId));
    }

    [Fact]
    public async Task AStudentMayResubmitATeacherAddedWord_AndATeacherAStudentAddedOne()
    {
        var teachers = await RejectedAsync(Teacher, "qwzx", null, "乱码", null);
        var own = await RejectedAsync(VocabNotebookActor.AsStudent(), "zxqw", null, "乱码", null);

        await _service.ResubmitAsync(_studentId, teachers.Id, "qwzx", null, "乱码");
        await _service.ResubmitAsync(_studentId, own.Id, "zxqw", null, "乱码");

        var items = (await _service.ListAsync(_studentId)).ToDictionary(entry => entry.Item.WordKey, entry => entry.Item);
        Assert.Equal((VocabNotebookItemStatus.Pending, VocabNotebookActorType.Teacher), (items["qwzx"].Status, items["qwzx"].AddedBy));
        Assert.Equal((VocabNotebookItemStatus.Pending, VocabNotebookActorType.Student), (items["zxqw"].Status, items["zxqw"].AddedBy));
    }

    [Fact]
    public async Task AResubmissionApprovedAtOnce_BecomesReadyAtTheApprovedMeaning()
    {
        var rejected = await RejectedAsync(VocabNotebookActor.AsStudent(), "zeal", null, "热情", "请写完整释义");
        _catalog.ApproveOnSubmit = true;

        var entry = await _service.ResubmitAsync(_studentId, rejected.Id, "zeal", "n.", "热情");

        Assert.Equal((rejected.Id, VocabNotebookItemStatus.Ready), (entry.Item.Id, entry.Item.Status));
        Assert.Equal(("book-s", "wid-zeal", "mid-热情", (string?)null), (entry.Item.BookId, entry.Item.WordId, entry.Item.MeaningId, entry.Item.SubmissionId));
        Assert.Null(entry.Item.ReviewComment);
        Assert.Equal("book-s", Assert.Single(await _service.ReadNewWordSourcesAsync(_studentId)).BookId);
    }

    [Fact]
    public async Task ChangedTextMovesTheItemToTheNewKey_AndKeepsWhoAddedItAndWhen()
    {
        var rejected = await RejectedAsync(Teacher, "gonna", "v.", "将要", "口语缩写");

        var entry = await _service.ResubmitAsync(_studentId, rejected.Id, "going to", "v.", "将要");

        Assert.NotEqual(rejected.Id, entry.Item.Id);
        Assert.Equal((new CardKey("going to", "将要"), VocabNotebookItemStatus.Pending, "sub-going to"), (entry.Item.Key, entry.Item.Status, entry.Item.SubmissionId));
        Assert.Equal((VocabNotebookActorType.Teacher, (Guid?)_teacherId, rejected.AddedAt),
            (entry.Item.AddedBy, entry.Item.AddedByTeacherId, entry.Item.AddedAt));
        Assert.Equal(entry.Item.Id, Assert.Single(await _service.ListAsync(_studentId)).Item.Id);
    }

    [Fact]
    public async Task ChangedTextLandingOnAnExistingKey_MergesByTheExistingRules()
    {
        _catalog.Meanings.Add(Meaning("apple", "苹果"));
        var rejected = await RejectedAsync(Teacher, "aple", "n.", "苹果", "拼写错误");
        var existing = await _service.AddExistingAsync(_studentId, VocabNotebookActor.AsStudent(), "apple", "mid-apple");
        Assert.True(existing.Item.AddedAt > rejected.AddedAt);

        var entry = await _service.ResubmitAsync(_studentId, rejected.Id, "apple", "n.", "苹果");

        // ready outranks the new pending submission; the teacher's addition wins and the earliest time stays.
        Assert.Equal((existing.Item.Id, VocabNotebookItemStatus.Ready, "mid-apple", (string?)null),
            (entry.Item.Id, entry.Item.Status, entry.Item.MeaningId, entry.Item.SubmissionId));
        Assert.Equal((VocabNotebookActorType.Teacher, (Guid?)_teacherId, rejected.AddedAt),
            (entry.Item.AddedBy, entry.Item.AddedByTeacherId, entry.Item.AddedAt));
        var listed = Assert.Single(await _service.ListAsync(_studentId)).Item;
        Assert.Equal((existing.Item.Id, VocabNotebookItemStatus.Ready, VocabNotebookActorType.Teacher), (listed.Id, listed.Status, listed.AddedBy));
    }

    [Fact]
    public async Task OnlyTheStudentsOwnRejectedItemCanBeResubmitted()
    {
        var other = Guid.NewGuid();
        _dbContext.StudentProfiles.Add(new StudentProfileEntity { Id = other, Name = "t" });
        await _dbContext.SaveChangesAsync();
        var rejected = await RejectedAsync(VocabNotebookActor.AsStudent(), "qwzx", null, "乱码", "不是英文单词");
        var pending = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现");
        var submitted = _catalog.Submitted.Count;

        await Assert.ThrowsAsync<VocabNotebookItemNotRejectedException>(
            () => _service.ResubmitAsync(_studentId, pending.Item.Id, "serendipity", "n.", "意外发现"));
        await Assert.ThrowsAsync<VocabNotebookItemNotFoundException>(() => _service.ResubmitAsync(other, rejected.Id, "qwzx", null, "乱码"));
        await Assert.ThrowsAsync<VocabNotebookItemNotFoundException>(() => _service.ResubmitAsync(_studentId, Guid.NewGuid(), "qwzx", null, "乱码"));
        await Assert.ThrowsAsync<VocabStudentNotFoundException>(() => _service.ResubmitAsync(Guid.NewGuid(), rejected.Id, "qwzx", null, "乱码"));
        await Assert.ThrowsAsync<VocabNotebookInvalidException>(() => _service.ResubmitAsync(_studentId, rejected.Id, " ", null, "乱码"));
        await Assert.ThrowsAsync<VocabNotebookInvalidException>(() => _service.ResubmitAsync(_studentId, rejected.Id, "qwzx", null, new string('x', 501)));
        await Assert.ThrowsAsync<VocabNotebookInvalidException>(() => _service.ResubmitAsync(_studentId, rejected.Id, "qwzx", new string('x', 33), "乱码"));

        Assert.Equal(submitted, _catalog.Submitted.Count);
        await AssertRejectedAsync(rejected.Id, "sub-qwzx", "不是英文单词");
    }

    [Fact]
    public async Task LexarborUnavailableOrAnUnexpectedRejection_ChangesNothing()
    {
        var rejected = await RejectedAsync(VocabNotebookActor.AsStudent(), "qwzx", null, "乱码", "不是英文单词");
        _catalog.Unavailable = true;
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => _service.ResubmitAsync(_studentId, rejected.Id, "qwzx", null, "乱码"));
        _catalog.Unavailable = false;
        _catalog.RejectOnSubmit = true;
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => _service.ResubmitAsync(_studentId, rejected.Id, "qwzy", null, "乱码"));

        await AssertRejectedAsync(rejected.Id, "sub-qwzx", "不是英文单词");
    }

    [Fact]
    public async Task ResubmittingOneStudentsItem_LeavesAnotherStudentsSharedRejectionUnchanged()
    {
        var other = Guid.NewGuid();
        _dbContext.StudentProfiles.Add(new StudentProfileEntity { Id = other, Name = "t" });
        await _dbContext.SaveChangesAsync();
        var mine = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "qwzx", null, "乱码");
        var theirs = await _service.SubmitAsync(other, Teacher, "qwzx", null, "乱码");
        _catalog.Reject(mine.Item.SubmissionId!, "不是英文单词");
        await _service.ListAsync(_studentId);
        await _service.ListAsync(other);
        _catalog.NextSubmissionSuffix = "-2";

        await _service.ResubmitAsync(_studentId, mine.Item.Id, "qwzx", null, "乱码");

        var theirItem = Assert.Single(await _service.ListAsync(other)).Item;
        Assert.Equal((theirs.Item.Id, VocabNotebookItemStatus.Rejected, "sub-qwzx", "不是英文单词"),
            (theirItem.Id, theirItem.Status, theirItem.SubmissionId, theirItem.ReviewComment));
        Assert.Equal("sub-qwzx-2", Assert.Single(await _service.ListAsync(_studentId)).Item.SubmissionId);
    }

    [Fact]
    public async Task AnItemThatStoppedBeingRejectedDuringTheLexarborCall_IsLeftAsCommitted()
    {
        _catalog.Meanings.Add(Meaning("apple", "苹果"));
        var rejected = await RejectedAsync(VocabNotebookActor.AsStudent(), "apple", "n.", "苹果", "词库里已有");
        // A teacher adds the catalog meaning while Lexarbor answers the resubmission.
        _catalog.OnSubmit = () => _service.AddExistingAsync(_studentId, Teacher, "apple", "mid-apple").GetAwaiter().GetResult();

        await Assert.ThrowsAsync<VocabNotebookItemNotRejectedException>(() => _service.ResubmitAsync(_studentId, rejected.Id, "apple", "n.", "苹果"));

        var item = Assert.Single(await _service.ListAsync(_studentId)).Item;
        Assert.Equal((rejected.Id, VocabNotebookItemStatus.Ready, "mid-apple", VocabNotebookActorType.Teacher),
            (item.Id, item.Status, item.MeaningId, item.AddedBy));
    }

    [Fact]
    public async Task AnApprovalWithChangedText_MarksTheItemWithTheEnteredTextAndTheNote_AndAKeptApprovalDoesNot()
    {
        var changed = await _service.SubmitAsync(_studentId, Teacher, "zeal", "n.", "热情心");
        var kept = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现");
        _catalog.Approve(changed.Item.SubmissionId!, "热情", "  “热情心”不是常用说法  ");
        // Lexarbor gives no note for a kept approval; one that arrived anyway is not stored.
        _catalog.Approve(kept.Item.SubmissionId!, "意外发现", "unexpected");

        var items = (await _service.ListAsync(_studentId)).ToDictionary(entry => entry.Item.WordKey, entry => entry.Item);

        var revised = items["zeal"];
        Assert.Equal((changed.Item.Id, VocabNotebookItemStatus.Ready, new CardKey("zeal", "热情"), "热情"),
            (revised.Id, revised.Status, revised.Key, revised.Meaning));
        Assert.Equal(new VocabNotebookOriginal("zeal", "n.", "热情心"), revised.Original);
        Assert.Equal("“热情心”不是常用说法", revised.ReviewComment);
        Assert.Equal((VocabNotebookActorType.Teacher, changed.Item.AddedAt), (revised.AddedBy, revised.AddedAt));
        Assert.Equal(VocabNotebookItemStatus.Ready, items["serendipity"].Status);
        Assert.Null(items["serendipity"].Original);
        Assert.Null(items["serendipity"].ReviewComment);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData(" 词性应为 adj. ", "词性应为 adj.")]
    public async Task ARevisionThatOnlyChangedThePartOfSpeech_IsStillMarked_AndTheNoteIsTrimmedOrNull(string? note, string? stored)
    {
        var pending = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "calm", "n.", "平静的");
        // Lexarbor sets definitionKept = false for every revision; the key stays the same here.
        _catalog.Approve(pending.Item.SubmissionId!, "平静的", note, kept: false, partOfSpeech: "adj.");

        var item = Assert.Single(await _service.ListAsync(_studentId)).Item;

        Assert.Equal((pending.Item.Id, VocabNotebookItemStatus.Ready, "adj.", pending.Item.Key), (item.Id, item.Status, item.PartOfSpeech, item.Key));
        Assert.Equal(new VocabNotebookOriginal("calm", "n.", "平静的"), item.Original);
        Assert.Equal(stored, item.ReviewComment);
    }

    [Fact]
    public async Task ACorrectedKeyLandingOnAnExistingItem_TakesTheMark_AndUnmarkedMergesDoNotClearIt()
    {
        _catalog.Meanings.Add(Meaning("apple", "苹果"));
        var existing = await _service.AddExistingAsync(_studentId, Teacher, "apple", "mid-apple");
        var typo = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "aple", null, "苹果");
        _catalog.Approve(typo.Item.SubmissionId!, "苹果", "拼写改为 apple", kept: false, word: "apple");

        var merged = Assert.Single(await _service.ListAsync(_studentId)).Item;

        Assert.Equal((existing.Item.Id, VocabNotebookItemStatus.Ready, "mid-apple", VocabNotebookActorType.Teacher),
            (merged.Id, merged.Status, merged.MeaningId, merged.AddedBy));
        Assert.Equal((new VocabNotebookOriginal("aple", null, "苹果"), "拼写改为 apple"), (merged.Original, merged.ReviewComment));

        // Re-adding the catalog meaning, or submitting the same text (a lower rank), carries no mark and clears nothing.
        await _service.AddExistingAsync(_studentId, VocabNotebookActor.AsStudent(), "apple", "mid-apple");
        await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "apple", "n.", "苹果");
        var kept = Assert.Single(await _service.ListAsync(_studentId)).Item;
        Assert.Equal((new VocabNotebookOriginal("aple", null, "苹果"), "拼写改为 apple", VocabNotebookItemStatus.Ready, "mid-apple"),
            (kept.Original, kept.ReviewComment, kept.Status, kept.MeaningId));

        // A later revision of the same key is the latest review result and replaces the mark.
        var again = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "appel", "n.", "苹果");
        _catalog.Approve(again.Item.SubmissionId!, "苹果", null, kept: false, word: "apple");
        var latest = Assert.Single(await _service.ListAsync(_studentId)).Item;
        Assert.Equal((existing.Item.Id, new VocabNotebookOriginal("appel", "n.", "苹果"), (string?)null), (latest.Id, latest.Original, latest.ReviewComment));

        // The mark stays until the item is removed, under the existing removal rule.
        await Assert.ThrowsAsync<VocabNotebookRemovalForbiddenException>(
            () => _service.RemoveAsync(_studentId, VocabNotebookActor.AsStudent(), existing.Item.Id));
        await _service.RemoveAsync(_studentId, Teacher, existing.Item.Id);
        Assert.Empty(await _service.ListAsync(_studentId));
    }

    [Fact]
    public async Task ACorrectedKeyLandingOnAPendingOrRejectedItem_ReplacesItAndTakesTheMark()
    {
        var waiting = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "zeal", "n.", "热情");
        var refused = await RejectedAsync(VocabNotebookActor.AsStudent(), "calm", null, "平静的", "请写词性");
        var first = await _service.SubmitAsync(_studentId, Teacher, "zeel", "n.", "热情");
        _catalog.NextSubmissionSuffix = "-2";
        var second = await _service.SubmitAsync(_studentId, Teacher, "calm", "adj.", "平静");
        _catalog.Approve(first.Item.SubmissionId!, "热情", "拼写改为 zeal", kept: false, word: "zeal");
        _catalog.Approve(second.Item.SubmissionId!, "平静的", "释义改为 平静的", kept: false);

        var items = (await _service.ListAsync(_studentId)).ToDictionary(entry => entry.Item.WordKey, entry => entry.Item);

        Assert.Equal(2, items.Count);
        Assert.Equal((waiting.Item.Id, VocabNotebookItemStatus.Ready, (string?)null, VocabNotebookActorType.Teacher),
            (items["zeal"].Id, items["zeal"].Status, items["zeal"].SubmissionId, items["zeal"].AddedBy));
        Assert.Equal((new VocabNotebookOriginal("zeel", "n.", "热情"), "拼写改为 zeal"), (items["zeal"].Original, items["zeal"].ReviewComment));
        Assert.Equal((refused.Id, VocabNotebookItemStatus.Ready, "book-s"), (items["calm"].Id, items["calm"].Status, items["calm"].BookId));
        Assert.Equal((new VocabNotebookOriginal("calm", "adj.", "平静"), "释义改为 平静的"), (items["calm"].Original, items["calm"].ReviewComment));
    }

    [Fact]
    public async Task ARevisedItem_KeepsTheOldCardAsHistory_AndTheCorrectedMeaningIsANewWord()
    {
        var (learning, generator) = await LearningAsync([new("wid-w1", "w1", "mid-w1", "m1", null), new("wid-w2", "w2", "mid-w2", "m2", null)]);
        var pending = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "zeal", "n.", "热情心");
        await LegacyCardAsync(learning, pending.Item);
        var oldCard = await CardAsync("zeal");
        var attempts = await _dbContext.VocabAttempts.AsNoTracking().Select(attempt => attempt.IssuedQuestionId).ToListAsync();
        _catalog.Approve(pending.Item.SubmissionId!, "热情", "改为常用释义");

        var item = Assert.Single(await _service.ListAsync(_studentId));

        Assert.Equal((new CardKey("zeal", "热情"), false), (item.Item.Key, item.Learned));
        Assert.NotNull(item.Item.Original);
        Assert.Equal(oldCard, await CardAsync("zeal"));
        Assert.Equal(attempts, await _dbContext.VocabAttempts.AsNoTracking().Select(attempt => attempt.IssuedQuestionId).ToListAsync());
        var source = Assert.Single(await _service.ReadNewWordSourcesAsync(_studentId));
        Assert.Equal(("book-s", "mid-热情", "热情"), (source.BookId, source.Entry.MeaningId, source.Entry.MeaningKey));

        generator.Requests.Clear();
        var nextDay = Day.AddDays(1);
        await learning.GetTodayAsync(_studentId, nextDay);
        var next = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, nextDay)).Question!;
        Assert.Equal(("zeal", "热情", "book-s"), (next.WordKey, next.MeaningKey, next.BookId));
        // The old card's key has no item any more and Lexarbor moved it to the corrected key: it gets no review.
        Assert.Null(await _service.ResolveSubmissionCardAsync(_studentId, new CardKey("zeal", "热情心"), pending.Item.SubmissionId!));
        Assert.DoesNotContain(generator.Requests, request => request.BookId == VocabNotebook.SubmissionBookId);
    }

    private async Task<VocabNotebookItemModel> RejectedAsync(VocabNotebookActor actor, string word, string? partOfSpeech, string meaning, string? reason)
    {
        var pending = await _service.SubmitAsync(_studentId, actor, word, partOfSpeech, meaning);
        _catalog.Reject(pending.Item.SubmissionId!, reason);
        var item = (await _service.ListAsync(_studentId)).Single(entry => entry.Item.Id == pending.Item.Id).Item;
        Assert.Equal(VocabNotebookItemStatus.Rejected, item.Status);
        return item;
    }

    private async Task AssertRejectedAsync(Guid itemId, string submissionId, string? reason)
    {
        var item = (await _service.ListAsync(_studentId)).Single(entry => entry.Item.Id == itemId).Item;
        Assert.Equal((VocabNotebookItemStatus.Rejected, submissionId, reason), (item.Status, item.SubmissionId, item.ReviewComment));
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
    public async Task NotebookMeanings_ComeBeforeThePlanScope_AndPendingOnesWaitForApproval()
    {
        _catalog.Meanings.Add(Meaning("apple", "苹果"));
        var (learning, generator) = await LearningAsync(
            [new("wid-w1", "w1", "mid-w1", "m1", null), new("wid-w2", "w2", "mid-w2", "m2", null), new("wid-w3", "w3", "mid-w3", "m3", null)]);
        var pending = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现");
        await _service.SubmitAsync(_studentId, Teacher, "zeal", null, "热情");
        await _service.AddExistingAsync(_studentId, Teacher, "apple", "mid-apple");

        var today = await learning.GetTodayAsync(_studentId, Day);
        var first = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, Day)).Question!;
        Assert.Equal(2, today.NewWordsTarget);
        Assert.Equal(("apple", "book-1"), (first.WordKey, first.BookId));
        await learning.AnswerAsync(first.Id, _studentId, first.CorrectOptionId, false, 100, Day);
        var second = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, Day)).Question!;
        Assert.Equal(("w1", "book-1"), (second.WordKey, second.BookId));
        await learning.AnswerAsync(second.Id, _studentId, second.CorrectOptionId, false, 100, Day);

        // The Extra Learning Batch skips pending items as well.
        var extra = (await learning.GetNextAsync(_studentId, VocabQuestionMode.Extra, Day)).Question!;
        Assert.Equal(("w2", "book-1"), (extra.WordKey, extra.BookId));
        await learning.AnswerAsync(extra.Id, _studentId, extra.CorrectOptionId, false, 100, Day);
        Assert.DoesNotContain(generator.Requests, request => request.BookId == VocabNotebook.SubmissionBookId);
        Assert.All((await _service.ListAsync(_studentId)).Where(entry => entry.Item.Status == VocabNotebookItemStatus.Pending),
            entry => Assert.False(entry.Learned));
        Assert.Equal(2, (await _service.ListAsync(_studentId)).Count(entry => entry.Item.Status == VocabNotebookItemStatus.Pending));

        // Once approved, the item is the first new word of the next day, at the approved meaning.
        _catalog.Approve(pending.Item.SubmissionId!, "意外发现");
        var nextDay = Day.AddDays(1);
        await learning.GetTodayAsync(_studentId, nextDay);
        var next = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, nextDay)).Question!;
        Assert.Equal(("serendipity", "book-s", "mid-意外发现"), (next.WordKey, next.BookId, next.MeaningId));
        Assert.DoesNotContain(generator.Requests, request => request.BookId == VocabNotebook.SubmissionBookId);
    }

    [Fact]
    public async Task ASubmissionApprovedAtOnce_IsANewWordImmediately()
    {
        var (learning, generator) = await LearningAsync([new("wid-w1", "w1", "mid-w1", "m1", null), new("wid-w2", "w2", "mid-w2", "m2", null)]);
        _catalog.ApproveOnSubmit = true;

        var entry = await _service.SubmitAsync(_studentId, Teacher, "serendipity", "n.", "意外发现");
        var first = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, Day)).Question!;

        Assert.Equal(VocabNotebookItemStatus.Ready, entry.Item.Status);
        Assert.Equal(("serendipity", "book-s", "mid-意外发现"), (first.WordKey, first.BookId, first.MeaningId));
        Assert.DoesNotContain(generator.Requests, request => request.BookId == VocabNotebook.SubmissionBookId);
    }

    [Fact]
    public async Task ACardLearnedFromAPendingItem_IsNotScheduled_UntilApproval_ThenContinuesAtTheApprovedMeaning()
    {
        var (learning, generator) = await LearningAsync([new("wid-w1", "w1", "mid-w1", "m1", null), new("wid-w2", "w2", "mid-w2", "m2", null)]);
        var pending = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现");
        await LegacyCardAsync(learning, pending.Item);
        var card = await CardAsync("serendipity");

        var today = await learning.GetTodayAsync(_studentId, Day);
        Assert.Equal((0, 0), (today.ReviewRequired, today.FillReviewRequired));
        Assert.Equal("daily-reviews-completed", (await learning.GetNextAsync(_studentId, VocabQuestionMode.Review, Day)).DoneReason);
        var learned = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, Day)).Question!;
        Assert.Equal("w1", learned.WordKey);
        Assert.Equal(card, await CardAsync("serendipity"));
        Assert.DoesNotContain(generator.Requests, request => request.BookId == VocabNotebook.SubmissionBookId);

        _catalog.Approve(pending.Item.SubmissionId!, "意外发现");
        var nextDay = Day.AddDays(1);
        Assert.Equal(1, (await learning.GetTodayAsync(_studentId, nextDay)).ReviewRequired);
        var review = (await learning.GetNextAsync(_studentId, VocabQuestionMode.Review, nextDay)).Question!;

        Assert.Equal(("serendipity", "意外发现", "book-s", "wid-serendipity", "mid-意外发现"),
            (review.WordKey, review.MeaningKey, review.BookId, review.WordId, review.MeaningId));
        await learning.AnswerAsync(review.Id, _studentId, review.CorrectOptionId, false, 100, nextDay);
        Assert.Equal(card.Reps + 1, (await CardAsync("serendipity")).Reps);
        Assert.DoesNotContain(generator.Requests, request => request.BookId == VocabNotebook.SubmissionBookId);
    }

    [Fact]
    public async Task FreeReview_SkipsAPausedCard_UntilItsSubmissionIsApproved()
    {
        var (learning, generator) = await LearningAsync([], withPlan: false);
        var pending = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现");
        await LegacyCardAsync(learning, pending.Item);

        var paused = await learning.GetNextFreeReviewAsync(_studentId);
        Assert.Equal((null, "no-reviewable-due-cards"), (paused.Question, paused.DoneReason));

        _catalog.Approve(pending.Item.SubmissionId!, "意外发现");
        var review = (await learning.GetNextFreeReviewAsync(_studentId)).Question!;

        Assert.Equal(("serendipity", "book-s", "mid-意外发现"), (review.WordKey, review.BookId, review.MeaningId));
        Assert.DoesNotContain(generator.Requests, request => request.BookId == VocabNotebook.SubmissionBookId);
    }

    [Fact]
    public async Task ACardWhoseItemWasRemoved_ContinuesOnlyAfterAnApprovalThatKeptItsKey()
    {
        var kept = (await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现")).Item;
        var changed = (await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "zeal", null, "热情心")).Item;
        await _service.RemoveAsync(_studentId, VocabNotebookActor.AsStudent(), kept.Id);
        await _service.RemoveAsync(_studentId, VocabNotebookActor.AsStudent(), changed.Id);

        Assert.Null(await _service.ResolveSubmissionCardAsync(_studentId, kept.Key, kept.SubmissionId!));
        _catalog.Approve(kept.SubmissionId!, "意外发现");
        _catalog.Approve(changed.SubmissionId!, "热情");

        var location = await _service.ResolveSubmissionCardAsync(_studentId, kept.Key, kept.SubmissionId!);
        Assert.Equal(("book-s", "wid-serendipity", "mid-意外发现", kept.Key),
            (location!.BookId, location.Entry.WordId, location.Entry.MeaningId, new CardKey(location.Entry.NormalizedWord, location.Entry.MeaningKey)));
        Assert.Null(await _service.ResolveSubmissionCardAsync(_studentId, changed.Key, changed.SubmissionId!));
        _catalog.Unavailable = true;
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(
            () => _service.ResolveSubmissionCardAsync(_studentId, kept.Key, kept.SubmissionId!));
    }

    [Fact]
    public async Task ARejectedItem_IsNeverANewWord_AndItsMemoryCardAndAttemptsStay()
    {
        var (learning, generator) = await LearningAsync(
            [new("wid-w1", "w1", "mid-w1", "m1", null), new("wid-w2", "w2", "mid-w2", "m2", null), new("wid-w3", "w3", "mid-w3", "m3", null)]);
        var learned = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "serendipity", "n.", "意外发现");
        await LegacyCardAsync(learning, learned.Item);
        var card = await CardAsync("serendipity");
        var attempts = await _dbContext.VocabAttempts.AsNoTracking().Select(attempt => attempt.IssuedQuestionId).ToListAsync();
        var unlearned = await _service.SubmitAsync(_studentId, VocabNotebookActor.AsStudent(), "qwzx", null, "乱码");
        _catalog.Reject(learned.Item.SubmissionId!, "释义不准确");
        _catalog.Reject(unlearned.Item.SubmissionId!, null);

        Assert.Empty(await _service.ReadNewWordSourcesAsync(_studentId));
        Assert.All(await _service.ListAsync(_studentId), entry => Assert.Equal(VocabNotebookItemStatus.Rejected, entry.Item.Status));
        Assert.Equal(card, await CardAsync("serendipity"));
        Assert.Equal(attempts, await _dbContext.VocabAttempts.AsNoTracking().Select(attempt => attempt.IssuedQuestionId).ToListAsync());

        Assert.Equal(2, (await learning.GetTodayAsync(_studentId, Day)).NewWordsTarget);
        var next = (await learning.GetNextAsync(_studentId, VocabQuestionMode.New, Day)).Question!;
        Assert.Equal("book-1", next.BookId);
        Assert.Equal("daily-reviews-completed", (await learning.GetNextAsync(_studentId, VocabQuestionMode.Review, Day)).DoneReason);
        Assert.Equal(card, await CardAsync("serendipity"));
        Assert.DoesNotContain(generator.Requests, request => request.BookId == VocabNotebook.SubmissionBookId);
    }

    /// <summary>
    /// A card learned from a pending submission before learning waited for approval: the answered question carries the
    /// submission book ID and submission IDs, as the old submission route saved it. The card is made due.
    /// </summary>
    private async Task LegacyCardAsync(VocabularyLearningService learning, VocabNotebookItemModel item)
    {
        var now = DateTimeOffset.UtcNow;
        var options = new List<VocabQuestionOption> { new(Guid.NewGuid(), "right"), new(Guid.NewGuid(), "wrong") };
        var question = new VocabIssuedQuestionModel
        {
            Id = Guid.NewGuid(), StudentId = _studentId, PlanId = null, Kind = VocabQuestionKind.New,
            WordKey = item.WordKey, MeaningKey = item.MeaningKey, WordId = item.SubmissionId!, MeaningId = item.SubmissionId!,
            BookId = VocabNotebook.SubmissionBookId, Direction = VocabQuestionDirection.EnglishToChinese, Prompt = item.Word,
            Options = options, CorrectOptionId = options[0].OptionId, IssuedAt = now.AddSeconds(-5), ExpiresAt = now.AddMinutes(30),
        };
        await new VocabIssuedQuestionRepository(_dbContext).AddRangeAsync([question]);
        await new UnitOfWork(_dbContext).SaveChangesAsync();
        await learning.AnswerAsync(question.Id, _studentId, question.CorrectOptionId, false, 100, Day.AddDays(-1));
        var card = await _dbContext.MemoryCards.SingleAsync(entry => entry.StudentId == _studentId && entry.WordKey == item.WordKey);
        card.DueAt = now.AddDays(-1);
        await _dbContext.SaveChangesAsync();
        _dbContext.ChangeTracker.Clear();
    }

    private async Task<(int State, int Reps, DateTimeOffset DueAt, int Version)> CardAsync(string wordKey)
    {
        var card = await _dbContext.MemoryCards.AsNoTracking().SingleAsync(entry => entry.StudentId == _studentId && entry.WordKey == wordKey);
        return (card.State, card.Reps, card.DueAt, card.Version);
    }

    private async Task<(VocabularyLearningService Learning, Generator Generator)> LearningAsync(List<VocabularyScopeEntry> scope, bool withPlan = true)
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
            Options.Create(new VocabularyLearningOptions()), notebookSource: _service);
        if (withPlan) await planService.CreateAsync(_studentId, VocabPlanActor.AsStudent(), "book-1", null, 2);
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

        /// <summary>Every submission ID answered by SubmitAsync, in order.</summary>
        public List<string> Submitted { get; } = [];

        public bool ApproveOnSubmit { get; set; }

        public bool RejectOnSubmit { get; set; }

        /// <summary>Runs while Lexarbor answers a submission, before the answer reaches the notebook.</summary>
        public Action? OnSubmit { get; set; }

        public Task<VocabMeaningSubmission> SubmitAsync(string word, string? partOfSpeech, string meaning, CancellationToken cancellationToken = default)
        {
            if (Unavailable) throw new VocabCatalogUnavailableException();
            var submission = new VocabMeaningSubmission($"sub-{word}{NextSubmissionSuffix}", VocabSubmissionStatus.Pending, word, partOfSpeech, meaning,
                word.ToLowerInvariant(), meaning, false, null, null, null, null, null, null, null, null);
            _submissions[submission.Id] = submission;
            Submitted.Add(submission.Id);
            if (ApproveOnSubmit) Approve(submission.Id, meaning);
            if (RejectOnSubmit) Reject(submission.Id, null);
            OnSubmit?.Invoke();
            return Task.FromResult(_submissions[submission.Id]);
        }

        public Task<IReadOnlyList<VocabMeaningSubmission>> LookupAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default)
        {
            if (Unavailable) throw new VocabCatalogUnavailableException();
            Lookups++;
            return Task.FromResult<IReadOnlyList<VocabMeaningSubmission>>(
                ids.Where(_submissions.ContainsKey).Select(id => _submissions[id]).ToList());
        }

        /// <summary>
        /// Approves with the given meaning (and optionally word or part of speech); definitionKept defaults to an
        /// unchanged meaning, and the note is Lexarbor's reviewComment.
        /// </summary>
        public void Approve(string id, string meaning, string? comment = null, bool? kept = null, string? word = null, string? partOfSpeech = null)
        {
            var submission = _submissions[id];
            var resultWord = word ?? submission.Word;
            var resultKey = word?.ToLowerInvariant() ?? submission.WordKey;
            _submissions[id] = submission with
            {
                Status = VocabSubmissionStatus.Approved,
                DefinitionKept = kept ?? (meaning == submission.Meaning && word is null),
                ResultBookId = "book-s", ResultWordId = "wid-" + resultKey, ResultMeaningId = "mid-" + meaning,
                ResultWord = resultWord, ResultPartOfSpeech = partOfSpeech, ResultMeaning = meaning, ResultWordKey = resultKey, ResultMeaningKey = meaning,
                ReviewComment = comment,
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
                VocabQuestionDirection.EnglishToChinese,
                "prompt-" + spec.MeaningId,
                [new("right", true), new("a", false), new("b", false), new("c", false)]));
        }
    }
}
