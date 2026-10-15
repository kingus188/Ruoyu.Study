using System.Text.Json;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>
/// 词汇学习计划领域服务（IKKT4U）。状态规则以 ADR-0019 统一语义模型为唯一权威：
/// 每个 studentId 至多一个 Active（数据库部分唯一索引兜底）；所有修改按 version 串行并写一条
/// vocab_plan_change；教师可修改任意进行中计划且不改变控制权（IKLY0I）；学生对教师控制的计划
/// 只能提高 dailyNewWords，其余修改 403；词库故障在写入任何计划数据前抛出（不产生半条计划）。
/// </summary>
public sealed class VocabularyPlanService
{
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IVocabPlanRepository _planRepository;
    private readonly IVocabPlanChangeRepository _changeRepository;
    private readonly IVocabularyPlanScopeReader _scopeReader;
    private readonly IUnitOfWork _unitOfWork;

    public VocabularyPlanService(
        IVocabPlanRepository planRepository,
        IVocabPlanChangeRepository changeRepository,
        IVocabularyPlanScopeReader scopeReader,
        IUnitOfWork unitOfWork)
    {
        _planRepository = planRepository;
        _changeRepository = changeRepository;
        _scopeReader = scopeReader;
        _unitOfWork = unitOfWork;
    }

    /// <summary>当前 Active 计划（无则 null）与最近一个已结束（Completed/Ended）计划。</summary>
    public async Task<(VocabPlanModel? Active, VocabPlanModel? LatestFinished)> GetStudentPlansAsync(
        Guid studentId, CancellationToken cancellationToken = default)
    {
        var active = await _planRepository.FindActiveByStudentAsync(studentId, cancellationToken).ConfigureAwait(false);
        var finished = await _planRepository.FindLatestFinishedByStudentAsync(studentId, cancellationToken).ConfigureAwait(false);
        return (active, finished);
    }

    /// <summary>
    /// teacherAdjustedAt (IKLY0N): time (UTC) of the plan's latest teacher update change, or null.
    /// Read-only value derived from PlanChange (ADR-0019); used only by GET plan (active) and GET today.
    /// </summary>
    public Task<DateTimeOffset?> GetTeacherAdjustedAtAsync(Guid planId, CancellationToken cancellationToken = default) =>
        _changeRepository.FindLatestTeacherUpdateAtAsync(planId, cancellationToken);

    /// <summary>≤100 个 planId 批量读取（Portal 列表用）；上限由 HTTP 入口校验。</summary>
    public Task<List<VocabPlanModel>> ListByIdsAsync(IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken = default) =>
        _planRepository.ListByIdsAsync(planIds, cancellationToken);

    /// <summary>
    /// 创建计划。actor=teacher 时 controller=Teacher。先读词库范围（total_words 快照、空范围 400、
    /// 词库错误在写入前抛出），再插入计划与 create 变更；并发创建由部分唯一索引兜底（409）。
    /// </summary>
    public async Task<VocabPlanModel> CreateAsync(
        Guid studentId,
        VocabPlanActor actor,
        string bookId,
        IReadOnlyList<string>? unitIds,
        int dailyNewWords,
        CancellationToken cancellationToken = default)
    {
        if (await _planRepository.FindActiveByStudentAsync(studentId, cancellationToken).ConfigureAwait(false) is not null)
        {
            throw new VocabPlanActiveExistsException();
        }

        var scope = await _scopeReader.ReadScopeAsync(bookId, NormalizeUnitIds(unitIds), cancellationToken).ConfigureAwait(false);
        if (scope.WordCount <= 0)
        {
            throw new VocabPlanScopeEmptyException();
        }

        var now = DateTimeOffset.UtcNow;
        var plan = new VocabPlanModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            BookId = bookId,
            UnitIds = NormalizeUnitIds(unitIds),
            DailyNewWords = dailyNewWords,
            Controller = VocabPlanController.Student,
            ControllerTeacherId = null,
            Status = VocabPlanStatus.Active,
            StartDate = DateOnly.FromDateTime(now.UtcDateTime),
            TotalWords = scope.WordCount,
            Version = 0,
            CreatedAt = now,
            UpdatedAt = now,
        };
        if (actor.Type == VocabPlanActorType.Teacher)
        {
            plan.Controller = VocabPlanController.Teacher;
            plan.ControllerTeacherId = actor.TeacherId;
        }

        await _planRepository.AddAsync(plan, cancellationToken).ConfigureAwait(false);
        await _changeRepository.AddAsync(new VocabPlanChangeModel
        {
            Id = Guid.NewGuid(),
            PlanId = plan.Id,
            ActorType = actor.Type,
            ActorTeacherId = actor.TeacherId,
            Action = VocabPlanChangeActions.Create,
            BeforeValues = null,
            AfterValues = SerializeSnapshot(plan),
            CreatedAt = now,
        }, cancellationToken).ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return plan;
    }

    /// <summary>
    /// 修改计划。权限（ADR-0019「修改计划」，IKLY0I 修订 IKKT3Y 第 12 条）：教师可改任意进行中计划的
    /// 全部字段（含学生自建计划；不需是控制教师，多教师后改生效），修改不改变 controller 与
    /// controllerTeacherId；学生对自建计划可改全部字段，对教师控制的计划只能提高 dailyNewWords，
    /// 其余或降低 → 403。version 不匹配 → 409 且不写变更。
    /// 改范围（bookId/unitIds）时重读词库并重算 total_words。
    /// </summary>
    public async Task<VocabPlanModel> UpdateAsync(
        Guid planId,
        VocabPlanActor actor,
        int expectedVersion,
        string? bookId,
        IReadOnlyList<string>? unitIds,
        int? dailyNewWords,
        CancellationToken cancellationToken = default)
    {
        var plan = await RequireActivePlanAsync(planId, cancellationToken).ConfigureAwait(false);
        EnsureUpdateAllowed(actor, plan, bookId, unitIds, dailyNewWords);
        EnsureVersion(plan, expectedVersion);

        var normalizedUnitIds = unitIds is null ? null : NormalizeUnitIds(unitIds);
        var scopeChanged = bookId is not null || unitIds is not null;
        var before = SerializeSnapshot(plan);

        if (bookId is not null)
        {
            plan.BookId = bookId;
        }
        if (normalizedUnitIds is not null)
        {
            plan.UnitIds = normalizedUnitIds;
        }
        else if (unitIds is not null)
        {
            // 调用方显式传空 unitIds = 回到整书范围。
            plan.UnitIds = null;
        }
        if (dailyNewWords.HasValue)
        {
            plan.DailyNewWords = dailyNewWords.Value;
        }

        if (scopeChanged)
        {
            var scope = await _scopeReader.ReadScopeAsync(plan.BookId, plan.UnitIds, cancellationToken).ConfigureAwait(false);
            if (scope.WordCount <= 0)
            {
                // 范围读取失败/为空：不落库，内存副本的改动也不会被保存。
                throw new VocabPlanScopeEmptyException();
            }
            plan.TotalWords = scope.WordCount;
        }

        var after = SerializeSnapshot(plan);
        await ApplyChangeAsync(plan, actor, VocabPlanChangeActions.Update, before, after, cancellationToken).ConfigureAwait(false);
        return plan;
    }

    /// <summary>
    /// 教师接管：controller 改为 Teacher 并记录 controllerTeacherId；已是 Teacher 时仅更新
    /// controllerTeacherId（多教师后改生效）。不新建计划。
    /// </summary>
    public async Task<VocabPlanModel> AdoptAsync(
        Guid planId, Guid teacherId, int expectedVersion, CancellationToken cancellationToken = default)
    {
        var plan = await RequireActivePlanAsync(planId, cancellationToken).ConfigureAwait(false);
        EnsureVersion(plan, expectedVersion);

        var before = SerializeSnapshot(plan);
        plan.Controller = VocabPlanController.Teacher;
        plan.ControllerTeacherId = teacherId;

        await ApplyChangeAsync(plan, VocabPlanActor.AsTeacher(teacherId), VocabPlanChangeActions.Adopt, before, SerializeSnapshot(plan), cancellationToken).ConfigureAwait(false);
        return plan;
    }

    /// <summary>教师释放控制权（撤销指派）：controller 回到 Student、清空 controllerTeacherId。已是 Student 时为无操作。</summary>
    public async Task<VocabPlanModel> ReleaseAsync(
        Guid planId, Guid teacherId, int expectedVersion, CancellationToken cancellationToken = default)
    {
        var plan = await RequireActivePlanAsync(planId, cancellationToken).ConfigureAwait(false);
        if (plan.Controller == VocabPlanController.Student)
        {
            EnsureVersion(plan, expectedVersion);
            return plan;
        }
        EnsureVersion(plan, expectedVersion);

        var before = SerializeSnapshot(plan);
        plan.Controller = VocabPlanController.Student;
        plan.ControllerTeacherId = null;

        await ApplyChangeAsync(plan, VocabPlanActor.AsTeacher(teacherId), VocabPlanChangeActions.Release, before, SerializeSnapshot(plan), cancellationToken).ConfigureAwait(false);
        return plan;
    }

    /// <summary>结束计划（→ Ended）。学生只能结束 controller=Student 的计划；教师可结束任意。</summary>
    public async Task<VocabPlanModel> EndAsync(
        Guid planId, VocabPlanActor actor, CancellationToken cancellationToken = default)
    {
        var plan = await RequireActivePlanAsync(planId, cancellationToken).ConfigureAwait(false);
        if (actor.Type == VocabPlanActorType.Student && plan.Controller == VocabPlanController.Teacher)
        {
            throw new VocabPlanForbiddenException("A student cannot end a teacher-controlled plan.");
        }

        var before = SerializeSnapshot(plan);
        plan.Status = VocabPlanStatus.Ended;

        await ApplyChangeAsync(plan, actor, VocabPlanChangeActions.End, before, SerializeSnapshot(plan), cancellationToken).ConfigureAwait(false);
        return plan;
    }

    /// <summary>
    /// 最后一个新词学完时由每日学习任务调用（本项只提供状态转换与并发保护）：
    /// Active → Completed 并写 complete 变更；已 Completed 幂等返回；已 Ended 保持 Ended 不复活。
    /// 并发下的状态转换由 version 乐观并发保护。refreshedTotalWords 提供时随本次 complete
    /// 一并刷新 total_words（学习编排发现范围内全部单词都已有卡时传入当前范围词数）。
    /// </summary>
    public async Task<VocabPlanModel?> MarkCompletedIfAllLearnedAsync(
        Guid planId, int? refreshedTotalWords = null, CancellationToken cancellationToken = default)
    {
        var plan = await _planRepository.FindByIdAsync(planId, cancellationToken).ConfigureAwait(false);
        if (plan is null || plan.Status != VocabPlanStatus.Active)
        {
            return plan;
        }

        var before = SerializeSnapshot(plan);
        plan.Status = VocabPlanStatus.Completed;
        if (refreshedTotalWords is not null && refreshedTotalWords.Value != plan.TotalWords)
        {
            plan.TotalWords = refreshedTotalWords.Value;
        }

        await ApplyChangeAsync(plan, VocabPlanActor.AsStudent(), VocabPlanChangeActions.Complete, before, SerializeSnapshot(plan), cancellationToken).ConfigureAwait(false);
        return plan;
    }

    private async Task<VocabPlanModel> RequireActivePlanAsync(Guid planId, CancellationToken cancellationToken)
    {
        var plan = await _planRepository.FindByIdAsync(planId, cancellationToken).ConfigureAwait(false)
            ?? throw new VocabPlanNotFoundException(planId);
        if (plan.Status != VocabPlanStatus.Active)
        {
            throw new VocabPlanNotActiveException();
        }
        return plan;
    }

    private static void EnsureVersion(VocabPlanModel plan, int expectedVersion)
    {
        if (plan.Version != expectedVersion)
        {
            throw new VocabPlanVersionConflictException();
        }
    }

    private static void EnsureUpdateAllowed(
        VocabPlanActor actor, VocabPlanModel plan, string? bookId, IReadOnlyList<string>? unitIds, int? dailyNewWords)
    {
        // Teacher actor: may modify any active plan; modification never transfers control (ADR-0019).
        if (actor.Type == VocabPlanActorType.Teacher)
        {
            return;
        }

        // Student actor: full rights on own (student-controlled) plan.
        if (plan.Controller == VocabPlanController.Student)
        {
            return;
        }

        // Student on a teacher-controlled plan may only raise dailyNewWords (ADR-0019).
        if (bookId is not null || unitIds is not null)
        {
            throw new VocabPlanForbiddenException("A student cannot change the scope of a teacher-controlled plan.");
        }
        if (dailyNewWords.HasValue && dailyNewWords.Value <= plan.DailyNewWords)
        {
            throw new VocabPlanForbiddenException("A student can only raise the daily new-word count of a teacher-controlled plan.");
        }
    }

    private async Task ApplyChangeAsync(
        VocabPlanModel plan, VocabPlanActor actor, string action, string? before, string? after, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        plan.UpdatedAt = now;
        await _planRepository.UpdateAsync(plan, cancellationToken).ConfigureAwait(false);
        await _changeRepository.AddAsync(new VocabPlanChangeModel
        {
            Id = Guid.NewGuid(),
            PlanId = plan.Id,
            ActorType = actor.Type,
            ActorTeacherId = actor.TeacherId,
            Action = action,
            BeforeValues = before,
            AfterValues = after,
            CreatedAt = now,
        }, cancellationToken).ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static List<string>? NormalizeUnitIds(IReadOnlyList<string>? unitIds) =>
        unitIds is null || unitIds.Count == 0 ? null : unitIds.ToList();

    private static string? SerializeSnapshot(VocabPlanModel plan) => JsonSerializer.Serialize(new
    {
        plan.BookId,
        plan.UnitIds,
        plan.DailyNewWords,
        controller = plan.Controller.ToString(),
        plan.ControllerTeacherId,
        status = plan.Status.ToString(),
        plan.TotalWords,
    }, SnapshotJsonOptions);
}
