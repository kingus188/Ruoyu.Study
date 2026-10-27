using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4U 计划领域服务测试（InMemory）：权限矩阵（ADR-0019「修改计划」，IKLY0I 修订）、每次成功修改写一条
/// PlanChange、version 冲突不写变更、adopt/release/end/complete 状态转换、范围重算、取消不写数据。
/// 「每学生至多一个 Active」的数据库兜底在 VocabularyPlanPostgresTests 验证（InMemory 不支持
/// 部分唯一索引过滤）。认证说明：本服务为受信任内部调用（ADR-0002/ADR-0019），studentId/teacherId
/// 由 Portal 注入，领域层不校验身份，actor 类型即全部授权输入。
/// </summary>
public sealed class VocabularyPlanServiceTests : IDisposable
{
    private static readonly Guid TeacherA = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid TeacherB = Guid.Parse("00000000-0000-0000-0000-0000000000b2");

    private readonly StudentDbContext _dbContext;
    private readonly ScopeReaderStub _scopeReader;
    private readonly VocabularyPlanService _service;

    public VocabularyPlanServiceTests()
    {
        var options = new DbContextOptionsBuilder<StudentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _dbContext = new StudentDbContext(options);
        _dbContext.Database.EnsureCreated();
        _scopeReader = new ScopeReaderStub(10);
        _service = CreateService();
    }

    public void Dispose() => _dbContext.Dispose();

    private VocabularyPlanService CreateService() => new(
        new VocabPlanRepository(_dbContext),
        new VocabPlanChangeRepository(_dbContext),
        new VocabPlanDayRepository(_dbContext),
        _scopeReader,
        new UnitOfWork(_dbContext));

    private Task<VocabPlanModel> CreateStudentPlanAsync(Guid? student = null, string bookId = "book-1", List<string>? unitIds = null) =>
        _service.CreateAsync(student ?? Guid.NewGuid(), VocabPlanActor.AsStudent(), bookId, unitIds, 20);

    private async Task<VocabPlanModel> CreateTeacherControlledPlanAsync(Guid? student = null)
    {
        var s = student ?? Guid.NewGuid();
        return await _service.CreateAsync(s, VocabPlanActor.AsTeacher(TeacherA), "book-1", null, 20);
    }

    [Fact]
    public async Task StudentCreateMakesStudentControlledActivePlanWithCreateChange()
    {
        var student = Guid.NewGuid();

        var plan = await CreateStudentPlanAsync(student);

        Assert.Equal(VocabPlanController.Student, plan.Controller);
        Assert.Null(plan.ControllerTeacherId);
        Assert.Equal(VocabPlanStatus.Active, plan.Status);
        Assert.Equal(0, plan.Version);
        Assert.Equal(10, plan.TotalWords);
        Assert.Equal(DateOnly.FromDateTime(DateTimeOffset.UtcNow.UtcDateTime), plan.StartDate);
        var change = Assert.Single(await _dbContext.VocabPlanChanges.ToListAsync());
        Assert.Equal(VocabPlanChangeActions.Create, change.Action);
        Assert.Null(change.BeforeValues);
        Assert.Contains("\"totalWords\":10", change.AfterValues);
    }

    [Fact]
    public async Task TeacherCreateMakesTeacherControlledPlan()
    {
        var plan = await CreateTeacherControlledPlanAsync();

        Assert.Equal(VocabPlanController.Teacher, plan.Controller);
        Assert.Equal(TeacherA, plan.ControllerTeacherId);
    }

    [Fact]
    public async Task SecondActiveCreateIsRejectedBeforeAnyWrite()
    {
        var student = Guid.NewGuid();
        await CreateStudentPlanAsync(student);

        await Assert.ThrowsAsync<VocabPlanActiveExistsException>(() =>
            _service.CreateAsync(student, VocabPlanActor.AsStudent(), "book-2", null, 15));

        Assert.Single(await _dbContext.VocabPlans.ToListAsync());
        Assert.Single(await _dbContext.VocabPlanChanges.ToListAsync());
    }

    [Fact]
    public async Task EmptyScopeIsRejected()
    {
        _scopeReader.NextWordCount = 0;

        await Assert.ThrowsAsync<VocabPlanScopeEmptyException>(() => CreateStudentPlanAsync());

        Assert.Empty(await _dbContext.VocabPlans.ToListAsync());
        Assert.Empty(await _dbContext.VocabPlanChanges.ToListAsync());
    }

    [Fact]
    public async Task ScopeReaderErrorsLeaveNoPlanBehind()
    {
        _scopeReader.NextError = new LexarborReaderException();

        await Assert.ThrowsAsync<LexarborReaderException>(() => CreateStudentPlanAsync());

        Assert.Empty(await _dbContext.VocabPlans.ToListAsync());
        Assert.Empty(await _dbContext.VocabPlanChanges.ToListAsync());
    }

    // ===== 权限矩阵（ADR-0019「修改计划」，IKLY0I 修订） =====

    [Fact]
    public async Task StudentCanFullyModifyOwnStudentControlledPlan()
    {
        var plan = await CreateStudentPlanAsync();

        var updated = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version,
            "book-2", ["u2"], 30);

        Assert.Equal("book-2", updated.BookId);
        Assert.Equal(new List<string> { "u2" }, updated.UnitIds);
        Assert.Equal(30, updated.DailyNewWords);
        Assert.Equal(1, updated.Version);
        Assert.Equal(_scopeReader.NextWordCount, updated.TotalWords);
        Assert.Equal(2, await _dbContext.VocabPlanChanges.CountAsync());
    }

    [Fact]
    public async Task StudentOnTeacherPlanCanOnlyRaiseDailyNewWords()
    {
        var plan = await CreateTeacherControlledPlanAsync();

        // 提高：允许。
        var raised = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version, null, null, 30);
        Assert.Equal(30, raised.DailyNewWords);

        // 降低：403。
        await Assert.ThrowsAsync<VocabPlanForbiddenException>(() =>
            _service.UpdateAsync(raised.Id, VocabPlanActor.AsStudent(), raised.Version, null, null, 25));

        // 改范围：403。
        await Assert.ThrowsAsync<VocabPlanForbiddenException>(() =>
            _service.UpdateAsync(raised.Id, VocabPlanActor.AsStudent(), raised.Version, "book-2", null, null));
        await Assert.ThrowsAsync<VocabPlanForbiddenException>(() =>
            _service.UpdateAsync(raised.Id, VocabPlanActor.AsStudent(), raised.Version, null, ["u1"], null));

        // 结束教师计划：403。
        await Assert.ThrowsAsync<VocabPlanForbiddenException>(() =>
            _service.EndAsync(raised.Id, VocabPlanActor.AsStudent()));

        // 只有 create 与成功的那次提高留痕；三次 403 都不写变更。
        var actions = (await _dbContext.VocabPlanChanges.ToListAsync()).Select(c => c.Action).ToList();
        Assert.Equal([VocabPlanChangeActions.Create, VocabPlanChangeActions.Update], actions);
    }

    [Fact]
    public async Task TeacherCanFullyModifyTeacherControlledPlanIncludingLowering()
    {
        var plan = await CreateTeacherControlledPlanAsync();

        var updated = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherB), plan.Version,
            "book-2", null, 5);

        Assert.Equal(5, updated.DailyNewWords);
        Assert.Equal("book-2", updated.BookId);
        // 教师修改不改变控制人。
        Assert.Equal(TeacherA, updated.ControllerTeacherId);
    }

    [Fact]
    public async Task TeacherModifyingStudentControlledPlanTransfersControlToThatTeacher()
    {
        var plan = await CreateStudentPlanAsync(unitIds: ["u1"]);
        _scopeReader.NextWordCount = 37;

        // 教师直接修改学生自建计划的书、单元与每日数量（ADR-0019「持续计划」：同次转为该教师控制）。
        var updated = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA), plan.Version,
            "book-2", ["u3", "u4"], 5);

        Assert.Equal("book-2", updated.BookId);
        Assert.Equal(new List<string> { "u3", "u4" }, updated.UnitIds);
        Assert.Equal(5, updated.DailyNewWords);
        Assert.Equal(37, updated.TotalWords);
        Assert.Equal(1, updated.Version);
        Assert.Equal(VocabPlanController.Teacher, updated.Controller);
        Assert.Equal(TeacherA, updated.ControllerTeacherId);

        var stored = await _dbContext.VocabPlans.AsNoTracking().SingleAsync();
        Assert.Equal((int)VocabPlanController.Teacher, stored.Controller);
        Assert.Equal(TeacherA, stored.ControllerTeacherId);
        Assert.Equal(37, stored.TotalWords);

        var change = Assert.Single(await _dbContext.VocabPlanChanges.Where(c => c.Action == VocabPlanChangeActions.Update).ToListAsync());
        Assert.Equal((int)VocabPlanActorType.Teacher, change.ActorType);
        Assert.Equal(TeacherA, change.ActorTeacherId);
        Assert.Contains("\"controller\":\"Student\"", change.BeforeValues);
        Assert.Contains("\"controller\":\"Teacher\"", change.AfterValues);
        Assert.Equal(2, await _dbContext.VocabPlanChanges.CountAsync());
    }

    [Fact]
    public async Task TeacherDailyOnlyChangeOnStudentPlanKeepsScopeAndTotalWords()
    {
        var plan = await CreateStudentPlanAsync();
        _scopeReader.NextWordCount = 99;

        var updated = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA), plan.Version, null, null, 30);

        Assert.Equal(30, updated.DailyNewWords);
        Assert.Equal("book-1", updated.BookId);
        // 未改范围时不重读词库、不重算 totalWords；只改每日数量也转为教师控制。
        Assert.Equal(10, updated.TotalWords);
        Assert.Equal(VocabPlanController.Teacher, updated.Controller);
        Assert.Equal(TeacherA, updated.ControllerTeacherId);
    }

    [Fact]
    public async Task StudentCannotRevertOrEndPlanAfterTeacherAdjustedIt()
    {
        // 端到端场景 15：教师换书与单元后计划转为教师控制，学生改回或结束都 403，计划不变。
        var plan = await CreateStudentPlanAsync();
        var byTeacher = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA), plan.Version,
            "book-2", ["u2"], 5);

        await Assert.ThrowsAsync<VocabPlanForbiddenException>(() =>
            _service.UpdateAsync(byTeacher.Id, VocabPlanActor.AsStudent(), byTeacher.Version, "book-1", [], 20));
        await Assert.ThrowsAsync<VocabPlanForbiddenException>(() =>
            _service.EndAsync(byTeacher.Id, VocabPlanActor.AsStudent()));

        var stored = await _dbContext.VocabPlans.AsNoTracking().SingleAsync();
        Assert.Equal("book-2", stored.BookId);
        Assert.Equal(1, stored.Version);
        Assert.Equal((int)VocabPlanStatus.Active, stored.Status);
        var changes = (await _dbContext.VocabPlanChanges.OrderBy(c => c.CreatedAt).ToListAsync())
            .Select(c => (c.Action, c.ActorType)).ToList();
        Assert.Equal(
            [
                (VocabPlanChangeActions.Create, (int)VocabPlanActorType.Student),
                (VocabPlanChangeActions.Update, (int)VocabPlanActorType.Teacher),
            ],
            changes);
    }

    [Fact]
    public async Task TeacherEditOfAnotherTeachersPlanKeepsControllerTeacher()
    {
        var plan = await CreateTeacherControlledPlanAsync();

        var updated = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherB), plan.Version, null, null, 8);

        Assert.Equal(VocabPlanController.Teacher, updated.Controller);
        Assert.Equal(TeacherA, updated.ControllerTeacherId);
    }

    [Fact]
    public async Task StudentCanExpandTeacherPlanWithUnitsAndAnotherBook()
    {
        // 端到端场景 22：[book-A 第 1–2 单元] → [book-A 第 1、2、3 单元, book-B 整本书]，同次提高每日数量。
        var plan = await _service.CreateAsync(Guid.NewGuid(), VocabPlanActor.AsTeacher(TeacherA),
            [new VocabPlanSegment("book-a", ["u1", "u2"])], 20);
        _scopeReader.NextWordCount = 55;

        var expanded = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version,
            [new VocabPlanSegment("book-a", ["u1", "u2", "u3"]), new VocabPlanSegment("book-b", null)], 25);

        Assert.Equal(2, expanded.Segments.Count);
        Assert.Equal(["u1", "u2", "u3"], expanded.Segments[0].UnitIds!);
        Assert.Equal("book-b", expanded.Segments[1].BookId);
        Assert.Null(expanded.Segments[1].UnitIds);
        Assert.Equal(55, expanded.TotalWords);
        Assert.Equal(25, expanded.DailyNewWords);
        Assert.Equal(VocabPlanController.Teacher, expanded.Controller);
        Assert.Equal(_scopeReader.LastSegments, expanded.Segments);

        // 部分单元改整本书也是扩大；兼容字段只返回第一个书段。
        var whole = await _service.UpdateAsync(expanded.Id, VocabPlanActor.AsStudent(), expanded.Version,
            [new VocabPlanSegment("book-a", null), new VocabPlanSegment("book-b", null)], null);
        Assert.Equal("book-a", whole.BookId);
        Assert.Null(whole.UnitIds);
        var stored = await _dbContext.VocabPlans.AsNoTracking().SingleAsync();
        Assert.Equal("book-a", stored.BookId);
        Assert.Null(stored.UnitIds);
        Assert.Contains("book-b", stored.Segments);
    }

    [Theory]
    [InlineData("remove-unit")]
    [InlineData("append-and-remove")]
    [InlineData("reorder-units")]
    [InlineData("reorder-books")]
    [InlineData("whole-to-units")]
    [InlineData("swap-book")]
    [InlineData("lower-daily")]
    public async Task StudentShrinkingTeacherPlanIsForbiddenWholeButAllowedOnOwnPlan(string change)
    {
        // 端到端场景 23：任何一项不是扩大或调高，学生的整次修改 403，计划不变。
        List<VocabPlanSegment> original = [new("book-a", ["u1", "u2"]), new("book-c", null)];
        List<VocabPlanSegment> next = change switch
        {
            "remove-unit" => [new("book-a", ["u1"]), new("book-c", null)],
            "append-and-remove" => [new("book-a", ["u1"]), new("book-c", null), new("book-b", null)],
            "reorder-units" => [new("book-a", ["u2", "u1"]), new("book-c", null)],
            "reorder-books" => [new("book-c", null), new("book-a", ["u1", "u2"])],
            "whole-to-units" => [new("book-a", ["u1", "u2"]), new("book-c", ["u9"])],
            "swap-book" => [new("book-b", ["u1", "u2"]), new("book-c", null)],
            _ => original,
        };
        var daily = change == "lower-daily" ? 10 : 20;

        var teacherPlan = await _service.CreateAsync(Guid.NewGuid(), VocabPlanActor.AsTeacher(TeacherA), original, 20);
        await Assert.ThrowsAsync<VocabPlanForbiddenException>(() =>
            _service.UpdateAsync(teacherPlan.Id, VocabPlanActor.AsStudent(), teacherPlan.Version, next, daily));
        var stored = await _dbContext.VocabPlans.AsNoTracking().SingleAsync(p => p.Id == teacherPlan.Id);
        Assert.Equal(0, stored.Version);
        Assert.Equal(20, stored.DailyNewWords);

        var ownPlan = await _service.CreateAsync(Guid.NewGuid(), VocabPlanActor.AsStudent(), original, 20);
        var updated = await _service.UpdateAsync(ownPlan.Id, VocabPlanActor.AsStudent(), ownPlan.Version, next, daily);
        Assert.Equal(1, updated.Version);
        Assert.Equal(VocabPlanController.Student, updated.Controller);
    }

    [Fact]
    public async Task DuplicateOrEmptyBooksAreInvalidAndWriteNothing()
    {
        await Assert.ThrowsAsync<VocabPlanScopeInvalidException>(() => _service.CreateAsync(Guid.NewGuid(),
            VocabPlanActor.AsStudent(), [new VocabPlanSegment("book-a", null), new VocabPlanSegment(" book-a ", ["u1"])], 20));
        await Assert.ThrowsAsync<VocabPlanScopeInvalidException>(() => _service.CreateAsync(Guid.NewGuid(),
            VocabPlanActor.AsStudent(), [new VocabPlanSegment("", null)], 20));
        Assert.Empty(await _dbContext.VocabPlans.ToListAsync());
    }

    [Fact]
    public async Task TeacherStaleVersionOnStudentPlanConflictsAndWritesNothing()
    {
        var plan = await CreateStudentPlanAsync();
        // 学生先保存一次，version 0 → 1。
        await _service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version, null, null, 25);

        await Assert.ThrowsAsync<VocabPlanVersionConflictException>(() =>
            _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA), expectedVersion: 0, "book-2", null, 5));

        var stored = await _dbContext.VocabPlans.AsNoTracking().SingleAsync();
        Assert.Equal("book-1", stored.BookId);
        Assert.Equal(25, stored.DailyNewWords);
        Assert.Equal(1, stored.Version);
        Assert.DoesNotContain(await _dbContext.VocabPlanChanges.ToListAsync(),
            c => c.ActorType == (int)VocabPlanActorType.Teacher);
    }

    [Fact]
    public async Task TeacherUpdateOnStudentPlanFailurePathsWriteNothing()
    {
        var plan = await CreateStudentPlanAsync();

        // 空范围：400 且不落库。
        _scopeReader.NextWordCount = 0;
        await Assert.ThrowsAsync<VocabPlanScopeEmptyException>(() =>
            _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA), plan.Version, "book-2", null, null));
        var stored = await _dbContext.VocabPlans.AsNoTracking().SingleAsync();
        Assert.Equal("book-1", stored.BookId);
        Assert.Equal(0, stored.Version);
        Assert.Single(await _dbContext.VocabPlanChanges.ToListAsync());

        // 非 Active：409。
        _scopeReader.NextWordCount = 10;
        await _service.EndAsync(plan.Id, VocabPlanActor.AsStudent());
        await Assert.ThrowsAsync<VocabPlanNotActiveException>(() =>
            _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA), 1, null, null, 30));
        Assert.DoesNotContain(await _dbContext.VocabPlanChanges.ToListAsync(),
            c => c.ActorType == (int)VocabPlanActorType.Teacher);
    }

    [Fact]
    public async Task TeacherCanEndStudentControlledPlan()
    {
        var plan = await CreateStudentPlanAsync();

        // 教师可以结束任意计划（结束权限按维护者决定保持不变）。
        var ended = await _service.EndAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA));
        Assert.Equal(VocabPlanStatus.Ended, ended.Status);
    }

    [Fact]
    public async Task StudentCanEndOwnStudentControlledPlan()
    {
        var plan = await CreateStudentPlanAsync();

        var ended = await _service.EndAsync(plan.Id, VocabPlanActor.AsStudent());

        Assert.Equal(VocabPlanStatus.Ended, ended.Status);
        var lastChange = (await _dbContext.VocabPlanChanges.ToListAsync()).Single(c => c.Action == VocabPlanChangeActions.End);
        Assert.Equal((int)VocabPlanActorType.Student, lastChange.ActorType);
    }

    // ===== version 冲突与状态保护 =====

    [Fact]
    public async Task VersionConflictWritesNoChange()
    {
        var plan = await CreateStudentPlanAsync();
        await _service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version, null, null, 25);

        await Assert.ThrowsAsync<VocabPlanVersionConflictException>(() =>
            _service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), expectedVersion: 0, null, null, 30));

        var changes = await _dbContext.VocabPlanChanges.ToListAsync();
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public async Task AdoptTakesOverAndSecondAdoptByAnotherTeacherUpdatesController()
    {
        var plan = await CreateStudentPlanAsync();

        var adopted = await _service.AdoptAsync(plan.Id, TeacherA, plan.Version);
        Assert.Equal(VocabPlanController.Teacher, adopted.Controller);
        Assert.Equal(TeacherA, adopted.ControllerTeacherId);

        var readopted = await _service.AdoptAsync(adopted.Id, TeacherB, adopted.Version);
        Assert.Equal(TeacherB, readopted.ControllerTeacherId);

        var actions = (await _dbContext.VocabPlanChanges.ToListAsync()).Select(c => c.Action).ToList();
        Assert.Equal([VocabPlanChangeActions.Create, VocabPlanChangeActions.Adopt, VocabPlanChangeActions.Adopt], actions);
    }

    [Fact]
    public async Task ReleaseReturnsControlToStudentAndSecondReleaseIsNoOp()
    {
        var plan = await CreateTeacherControlledPlanAsync();

        var released = await _service.ReleaseAsync(plan.Id, TeacherA, plan.Version);
        Assert.Equal(VocabPlanController.Student, released.Controller);
        Assert.Null(released.ControllerTeacherId);

        var again = await _service.ReleaseAsync(released.Id, TeacherA, released.Version);
        Assert.Equal(VocabPlanController.Student, again.Controller);

        var actions = (await _dbContext.VocabPlanChanges.ToListAsync()).Select(c => c.Action).ToList();
        Assert.Equal([VocabPlanChangeActions.Create, VocabPlanChangeActions.Release], actions);
    }

    [Fact]
    public async Task EndedPlanRejectsFurtherModification()
    {
        var plan = await CreateStudentPlanAsync();
        await _service.EndAsync(plan.Id, VocabPlanActor.AsStudent());

        await Assert.ThrowsAsync<VocabPlanNotActiveException>(() =>
            _service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), 0, null, null, 30));
        await Assert.ThrowsAsync<VocabPlanNotActiveException>(() =>
            _service.AdoptAsync(plan.Id, TeacherA, 0));
    }

    [Fact]
    public async Task UnknownPlanIsReportedAsNotFound()
    {
        await Assert.ThrowsAsync<VocabPlanNotFoundException>(() =>
            _service.UpdateAsync(Guid.NewGuid(), VocabPlanActor.AsStudent(), 0, null, null, 30));
        await Assert.ThrowsAsync<VocabPlanNotFoundException>(() =>
            _service.AdoptAsync(Guid.NewGuid(), TeacherA, 0));
    }

    [Fact]
    public async Task RefreshTotalWordsKeepsPlanActiveWithoutChangeRecord()
    {
        var plan = await CreateStudentPlanAsync();
        var ended = await CreateStudentPlanAsync();
        await _service.EndAsync(ended.Id, VocabPlanActor.AsStudent());

        Assert.True(await _service.RefreshTotalWordsAsync(plan.Id, plan.Version, 12));
        var stored = await _dbContext.VocabPlans.AsNoTracking().SingleAsync(p => p.Id == plan.Id);
        Assert.Equal((int)VocabPlanStatus.Active, stored.Status);
        Assert.Equal(12, stored.TotalWords);
        Assert.Equal(1, stored.Version);

        // Same count, stale version, ended or unknown plans are left alone.
        Assert.False(await _service.RefreshTotalWordsAsync(plan.Id, 1, 12));
        Assert.False(await _service.RefreshTotalWordsAsync(plan.Id, 0, 30));
        Assert.False(await _service.RefreshTotalWordsAsync(ended.Id, 1, 30));
        Assert.False(await _service.RefreshTotalWordsAsync(Guid.NewGuid(), 0, 30));
        Assert.DoesNotContain(await _dbContext.VocabPlanChanges.ToListAsync(), c => c.Action == VocabPlanChangeActions.Complete);
        Assert.Equal(3, await _dbContext.VocabPlanChanges.CountAsync());
    }

    [Fact]
    public async Task GetStudentPlansReturnsActiveAndLatestFinished()
    {
        var student = Guid.NewGuid();
        var first = await CreateStudentPlanAsync(student);
        await _service.EndAsync(first.Id, VocabPlanActor.AsStudent());
        var second = await CreateStudentPlanAsync(student);

        var (active, latestFinished) = await _service.GetStudentPlansAsync(student);

        Assert.Equal(second.Id, active!.Id);
        Assert.Equal(first.Id, latestFinished!.Id);
        var other = await _service.GetStudentPlansAsync(Guid.NewGuid());
        Assert.Null(other.Active);
        Assert.Null(other.LatestFinished);
    }

    // ===== teacherAdjustedAt (IKLY0N: latest teacher update time, read-only value derived from PlanChange) =====

    [Fact]
    public async Task TeacherAdjustedAtIgnoresCreateAdoptReleaseStudentUpdateEndAndComplete()
    {
        var studentPlan = await CreateStudentPlanAsync();
        Assert.Null(await _service.GetTeacherAdjustedAtAsync(studentPlan.Id));

        var adopted = await _service.AdoptAsync(studentPlan.Id, TeacherA, studentPlan.Version);
        var released = await _service.ReleaseAsync(adopted.Id, TeacherA, adopted.Version);
        var raised = await _service.UpdateAsync(released.Id, VocabPlanActor.AsStudent(), released.Version, null, null, 30);
        await _service.EndAsync(raised.Id, VocabPlanActor.AsTeacher(TeacherA));
        Assert.Null(await _service.GetTeacherAdjustedAtAsync(studentPlan.Id));

        var teacherPlan = await CreateTeacherControlledPlanAsync();
        Assert.Null(await _service.GetTeacherAdjustedAtAsync(teacherPlan.Id));

        // All five actions were recorded, none of them is a teacher update.
        Assert.Equal(
            new[] { "adopt", "create", "end", "release", "update" },
            (await _dbContext.VocabPlanChanges.Select(c => c.Action).Distinct().ToListAsync()).OrderBy(a => a, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public async Task TeacherAdjustedAtIsTheLatestTeacherUpdateOnStudentPlan()
    {
        var plan = await CreateStudentPlanAsync();

        var byTeacher = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA), plan.Version, null, null, 25);
        var first = await LatestChangeAtAsync(plan.Id, VocabPlanActorType.Teacher);
        Assert.Equal(first, await _service.GetTeacherAdjustedAtAsync(plan.Id));
        Assert.Equal(TimeSpan.Zero, (await _service.GetTeacherAdjustedAtAsync(plan.Id))!.Value.Offset);
        Assert.Equal(VocabPlanController.Teacher, byTeacher.Controller);

        // A later student update (an allowed raise) keeps the teacher's time.
        await Task.Delay(5);
        var byStudent = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), byTeacher.Version, null, null, 30);
        Assert.True(await LatestChangeAtAsync(plan.Id, VocabPlanActorType.Student) > first);
        Assert.Equal(first, await _service.GetTeacherAdjustedAtAsync(plan.Id));

        // Another teacher update (any teacher) moves it forward.
        await Task.Delay(5);
        await _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherB), byStudent.Version, null, ["u1"], null);
        var second = await LatestChangeAtAsync(plan.Id, VocabPlanActorType.Teacher);
        Assert.True(second > first);
        Assert.Equal(second, await _service.GetTeacherAdjustedAtAsync(plan.Id));
    }

    [Fact]
    public async Task TeacherUpdateOnTeacherControlledPlanCountsAndIsPerPlan()
    {
        var plan = await CreateTeacherControlledPlanAsync();
        var other = await CreateStudentPlanAsync();

        await _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA), plan.Version, null, null, 10);

        Assert.Equal(await LatestChangeAtAsync(plan.Id, VocabPlanActorType.Teacher), await _service.GetTeacherAdjustedAtAsync(plan.Id));
        Assert.Null(await _service.GetTeacherAdjustedAtAsync(other.Id));
        Assert.Null(await _service.GetTeacherAdjustedAtAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task TeacherAdjustedAtQueryHonorsCancellation()
    {
        var plan = await CreateTeacherControlledPlanAsync();
        await _service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(TeacherA), plan.Version, null, null, 10);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.GetTeacherAdjustedAtAsync(plan.Id, canceled.Token));
    }

    private async Task<DateTimeOffset> LatestChangeAtAsync(Guid planId, VocabPlanActorType actorType) =>
        (await _dbContext.VocabPlanChanges
            .Where(c => c.PlanId == planId && c.ActorType == (int)actorType && c.Action == VocabPlanChangeActions.Update)
            .ToListAsync())
        .Max(c => c.CreatedAt);

    [Fact]
    public async Task ScopeChangeOnUpdateRecomputesTotalWordsAndEmptyScopeIsRejected()
    {
        var plan = await CreateStudentPlanAsync();
        _scopeReader.NextWordCount = 42;

        var updated = await _service.UpdateAsync(plan.Id, VocabPlanActor.AsStudent(), plan.Version, "book-2", null, null);
        Assert.Equal(42, updated.TotalWords);

        _scopeReader.NextWordCount = 0;
        await Assert.ThrowsAsync<VocabPlanScopeEmptyException>(() =>
            _service.UpdateAsync(updated.Id, VocabPlanActor.AsStudent(), updated.Version, "book-3", null, null));
        // 失败的范围变更不落库。
        Assert.Equal("book-2", (await _dbContext.VocabPlans.SingleAsync()).BookId);
    }

    [Fact]
    public async Task CanceledTokenWritesNothing()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.CreateAsync(Guid.NewGuid(), VocabPlanActor.AsStudent(), "book-1", null, 20, canceled.Token));

        Assert.Empty(await _dbContext.VocabPlans.ToListAsync());
        Assert.Empty(await _dbContext.VocabPlanChanges.ToListAsync());
    }

    private sealed class ScopeReaderStub(int initialWordCount) : IVocabularyPlanScopeReader
    {
        public int NextWordCount { get; set; } = initialWordCount;

        public Exception? NextError { get; set; }

        public IReadOnlyList<VocabPlanSegment>? LastSegments { get; private set; }

        public Task<VocabularyPlanScope> ReadScopeAsync(IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken = default)
        {
            if (NextError is not null)
            {
                throw NextError;
            }
            LastSegments = segments;
            return Task.FromResult(new VocabularyPlanScope(NextWordCount));
        }
    }

    private sealed class LexarborReaderException : Exception;
}
