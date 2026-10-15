namespace Ruoyu.Study.Student.Domain.Repositories;

using Ruoyu.Study.Student.Domain.Models;

public interface IVocabPlanRepository
{
    Task<VocabPlanModel?> FindByIdAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<VocabPlanModel?> FindActiveByStudentAsync(Guid studentId, CancellationToken cancellationToken = default);

    /// <summary>最近一个非 Active 计划（Completed/Ended 中 UpdatedAt 最大者）。</summary>
    Task<VocabPlanModel?> FindLatestFinishedByStudentAsync(Guid studentId, CancellationToken cancellationToken = default);

    Task<List<VocabPlanModel>> ListByIdsAsync(IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken = default);

    Task AddAsync(VocabPlanModel plan, CancellationToken cancellationToken = default);

    /// <summary>
    /// 按乐观版本约定更新：实体版本 = 读到的版本 + 1，OriginalValue 固定为读到的版本；
    /// 并发写入由保存时的并发异常（VocabPlanVersionConflictException / VocabPlanActiveExistsException）暴露。
    /// </summary>
    Task UpdateAsync(VocabPlanModel plan, CancellationToken cancellationToken = default);
}

public interface IVocabPlanChangeRepository
{
    /// <summary>追加一条变更记录；表 vocab_plan_change 只追加，不提供更新或删除。</summary>
    Task AddAsync(VocabPlanChangeModel change, CancellationToken cancellationToken = default);

    /// <summary>
    /// created_at (UTC) of the plan's latest teacher update change (actor_type=teacher and action=update),
    /// or null when there is none. create/adopt/release/end/complete do not count (IKLY0N teacherAdjustedAt).
    /// </summary>
    Task<DateTimeOffset?> FindLatestTeacherUpdateAtAsync(Guid planId, CancellationToken cancellationToken = default);
}
