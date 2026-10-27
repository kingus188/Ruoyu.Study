using System.Text.Json;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>
/// 词汇学习计划领域服务（IKKT4U）。状态规则以 ADR-0019 统一语义模型与「持续计划」节为唯一权威：
/// 每个 studentId 至多一个 Active（数据库部分唯一索引兜底）；所有修改按 version 串行并写一条
/// vocab_plan_change；计划不自动结束，只有 EndAsync 使其 Ended；教师修改学生控制的计划时同次转为
/// 该教师控制；学生对教师控制的计划只能扩大范围或提高 dailyNewWords，其余修改 403；
/// 词库故障在写入任何计划数据前抛出（不产生半条计划）。
/// </summary>
public sealed class VocabularyPlanService
{
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IVocabPlanRepository _planRepository;
    private readonly IVocabPlanChangeRepository _changeRepository;
    private readonly IVocabPlanDayRepository _dayRepository;
    private readonly IVocabularyPlanScopeReader _scopeReader;
    private readonly IUnitOfWork _unitOfWork;

    public VocabularyPlanService(
        IVocabPlanRepository planRepository,
        IVocabPlanChangeRepository changeRepository,
        IVocabPlanDayRepository dayRepository,
        IVocabularyPlanScopeReader scopeReader,
        IUnitOfWork unitOfWork)
    {
        _planRepository = planRepository;
        _changeRepository = changeRepository;
        _dayRepository = dayRepository;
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

    /// <summary>单书段创建（兼容原 bookId + unitIds 入参）。</summary>
    public Task<VocabPlanModel> CreateAsync(
        Guid studentId,
        VocabPlanActor actor,
        string bookId,
        IReadOnlyList<string>? unitIds,
        int dailyNewWords,
        CancellationToken cancellationToken = default) =>
        CreateAsync(studentId, actor, [new VocabPlanSegment(bookId, unitIds?.ToList())], dailyNewWords, cancellationToken);

    /// <summary>
    /// 创建计划。actor=teacher 时 controller=Teacher。先读词库范围（total_words 为全部书段去重单词数快照、
    /// 空范围 400、词库错误在写入前抛出），再插入计划与 create 变更；并发创建由部分唯一索引兜底（409）。
    /// </summary>
    public async Task<VocabPlanModel> CreateAsync(
        Guid studentId,
        VocabPlanActor actor,
        IReadOnlyList<VocabPlanSegment> segments,
        int dailyNewWords,
        CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeSegments(segments);
        if (await _planRepository.FindActiveByStudentAsync(studentId, cancellationToken).ConfigureAwait(false) is not null)
        {
            throw new VocabPlanActiveExistsException();
        }

        var scope = normalized.Count == 0 ? new VocabularyPlanScope(0)
            : await _scopeReader.ReadScopeAsync(normalized, cancellationToken).ConfigureAwait(false);
        if (normalized.Count > 0 && scope.WordCount <= 0)
        {
            throw new VocabPlanScopeEmptyException();
        }

        var now = DateTimeOffset.UtcNow;
        var plan = new VocabPlanModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            Segments = normalized,
            DailyNewWords = dailyNewWords,
            Controller = VocabPlanController.Student,
            ControllerTeacherId = null,
            Status = VocabPlanStatus.Active,
            StartDate = Ruoyu.Study.Common.Learning.LearningDay.From(now),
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
    /// 兼容原单书字段的修改：bookId / unitIds 只作用于第一个书段（省略 = 不变；显式空 unitIds = 整书），
    /// 其余书段保持不变。权限与写入规则同书段列表修改。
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
        List<VocabPlanSegment>? segments = null;
        if (bookId is not null || unitIds is not null)
        {
            var first = plan.Segments.FirstOrDefault() ?? new VocabPlanSegment(string.Empty, null);
            segments = [new VocabPlanSegment(bookId ?? first.BookId, unitIds is null ? first.UnitIds : unitIds.ToList()), .. plan.Segments.Skip(1)];
        }
        return await UpdateAsync(plan, actor, expectedVersion, segments, dailyNewWords, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 修改计划。权限（ADR-0019「修改计划」与「持续计划」节）：教师可改任意进行中计划的全部字段，
    /// 计划原为 controller=Student 时同次转为该教师控制（已是教师控制时 controllerTeacherId 不变）；
    /// 学生对自建计划可改全部字段，对教师控制的计划只能扩大范围（末尾追加书段、在书段末尾追加单元、
    /// 部分单元改整本书）或提高 dailyNewWords，任何缩小、调低或重排 → 403，计划不变。
    /// version 不匹配 → 409 且不写变更。segments 提供时为完整的新书段列表，重读词库并重算 total_words；
    /// 范围变化时清除该计划所有计划日（含已打卡的日）的“新词已学完”标记，completed_at 不变。
    /// </summary>
    public async Task<VocabPlanModel> UpdateAsync(
        Guid planId,
        VocabPlanActor actor,
        int expectedVersion,
        IReadOnlyList<VocabPlanSegment>? segments,
        int? dailyNewWords,
        CancellationToken cancellationToken = default)
    {
        var plan = await RequireActivePlanAsync(planId, cancellationToken).ConfigureAwait(false);
        return await UpdateAsync(plan, actor, expectedVersion, segments, dailyNewWords, cancellationToken).ConfigureAwait(false);
    }

    private async Task<VocabPlanModel> UpdateAsync(
        VocabPlanModel plan,
        VocabPlanActor actor,
        int expectedVersion,
        IReadOnlyList<VocabPlanSegment>? segments,
        int? dailyNewWords,
        CancellationToken cancellationToken)
    {
        var normalized = segments is null ? null : NormalizeSegments(segments);
        EnsureUpdateAllowed(actor, plan, normalized, dailyNewWords);
        EnsureVersion(plan, expectedVersion);

        var scopeChanged = normalized is not null
            && (normalized.Count != plan.Segments.Count || normalized.Where((segment, index) => !segment.SameAs(plan.Segments[index])).Any());
        var before = SerializeSnapshot(plan);

        if (normalized is not null)
        {
            plan.Segments = normalized;
        }
        if (dailyNewWords.HasValue)
        {
            plan.DailyNewWords = dailyNewWords.Value;
        }
        if (actor.Type == VocabPlanActorType.Teacher && plan.Controller == VocabPlanController.Student)
        {
            // A teacher adjustment transfers control to that teacher; no homework row is created here.
            plan.Controller = VocabPlanController.Teacher;
            plan.ControllerTeacherId = actor.TeacherId;
        }

        if (normalized is not null)
        {
            var scope = plan.Segments.Count == 0 ? new VocabularyPlanScope(0)
                : await _scopeReader.ReadScopeAsync(plan.Segments, cancellationToken).ConfigureAwait(false);
            if (plan.Segments.Count > 0 && scope.WordCount <= 0)
            {
                // 范围读取失败/为空：不落库，内存副本的改动也不会被保存。
                throw new VocabPlanScopeEmptyException();
            }
            plan.TotalWords = scope.WordCount;
        }
        if (scopeChanged)
        {
            await _dayRepository.ClearNewWordsExhaustedAsync(plan.Id, cancellationToken).ConfigureAwait(false);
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

    /// <summary>结束计划（→ Ended），这是计划唯一的结束方式。学生只能结束 controller=Student 的计划；教师可结束任意。</summary>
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
    /// 学习编排发现范围内已无可学新词时按当前范围词数刷新 total_words（「持续计划」：计划保持 Active，
    /// 不写 PlanChange）。计划不是 Active、词数未变或版本已变时不做任何事；返回是否写入。
    /// </summary>
    public async Task<bool> RefreshTotalWordsAsync(
        Guid planId, int expectedVersion, int totalWords, CancellationToken cancellationToken = default)
    {
        var plan = await _planRepository.FindByIdAsync(planId, cancellationToken).ConfigureAwait(false);
        if (plan is null || plan.Status != VocabPlanStatus.Active || plan.Version != expectedVersion || plan.TotalWords == totalWords)
        {
            return false;
        }

        plan.TotalWords = totalWords;
        plan.UpdatedAt = DateTimeOffset.UtcNow;
        await _planRepository.UpdateAsync(plan, cancellationToken).ConfigureAwait(false);
        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (VocabPlanVersionConflictException)
        {
            // A concurrent edit already rewrote the scope snapshot; keep it.
            _unitOfWork.DiscardChanges();
            return false;
        }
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
        VocabPlanActor actor, VocabPlanModel plan, IReadOnlyList<VocabPlanSegment>? segments, int? dailyNewWords)
    {
        // Teacher actor: may modify any active plan; control transfer is applied by the caller.
        if (actor.Type == VocabPlanActorType.Teacher)
        {
            return;
        }

        // Student actor: full rights on a student-controlled plan.
        if (plan.Controller == VocabPlanController.Student)
        {
            return;
        }

        // Student on a teacher-controlled plan may only expand the scope or raise dailyNewWords (ADR-0019).
        if (segments is not null && !IsExpansion(plan.Segments, segments))
        {
            throw new VocabPlanForbiddenException("A student can only expand the scope of a teacher-controlled plan.");
        }
        if (dailyNewWords.HasValue && dailyNewWords.Value < plan.DailyNewWords)
        {
            throw new VocabPlanForbiddenException("A student can only raise the daily new-word count of a teacher-controlled plan.");
        }
    }

    /// <summary>每个原书段按原位置保留且只被扩大，新书段只追加在末尾。</summary>
    private static bool IsExpansion(IReadOnlyList<VocabPlanSegment> current, IReadOnlyList<VocabPlanSegment> next) =>
        next.Count >= current.Count && current.Select((segment, index) => next[index].Covers(segment)).All(covered => covered);

    /// <summary>
    /// 校验并规范化书段列表：至少一段、bookId 非空且不重复；unitIds 去空白、按首次出现去重，空列表表示整本书。
    /// </summary>
    private static List<VocabPlanSegment> NormalizeSegments(IReadOnlyList<VocabPlanSegment> segments)
    {
        if (segments.Count > 20)
        {
            throw new VocabPlanScopeInvalidException("The vocabulary scope supports at most twenty books.");
        }

        var normalized = new List<VocabPlanSegment>(segments.Count);
        var books = new HashSet<string>(StringComparer.Ordinal);
        foreach (var segment in segments)
        {
            var bookId = segment.BookId?.Trim();
            if (string.IsNullOrEmpty(bookId))
            {
                throw new VocabPlanScopeInvalidException("Each vocabulary plan book needs a book id.");
            }
            if (!books.Add(bookId))
            {
                throw new VocabPlanScopeInvalidException("A book can appear only once in a vocabulary plan scope.");
            }

            List<string>? unitIds = null;
            if (segment.UnitIds is { Count: > 0 })
            {
                var trimmed = segment.UnitIds.Select(unitId => (unitId ?? string.Empty).Trim()).ToList();
                if (trimmed.Any(string.IsNullOrEmpty))
                {
                    throw new VocabPlanScopeInvalidException("Unit ids must not be empty.");
                }
                unitIds = trimmed.Distinct(StringComparer.Ordinal).ToList();
            }
            normalized.Add(new VocabPlanSegment(bookId, unitIds));
        }

        return normalized;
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

    private static string? SerializeSnapshot(VocabPlanModel plan) => JsonSerializer.Serialize(new
    {
        plan.BookId,
        plan.UnitIds,
        plan.Segments,
        plan.DailyNewWords,
        controller = plan.Controller.ToString(),
        plan.ControllerTeacherId,
        status = plan.Status.ToString(),
        plan.TotalWords,
    }, SnapshotJsonOptions);
}
