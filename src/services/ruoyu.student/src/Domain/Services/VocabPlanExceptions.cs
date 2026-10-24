namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>计划不存在。→ 404 VOCAB_PLAN_NOT_FOUND。</summary>
public sealed class VocabPlanNotFoundException : Exception
{
    public VocabPlanNotFoundException(Guid planId) : base($"Vocabulary plan {planId} was not found.") { }

    private VocabPlanNotFoundException(string message) : base(message) { }

    /// <summary>该学生没有进行中计划（学习编排入口需要 Active 计划）。→ 404 VOCAB_PLAN_NOT_FOUND。</summary>
    public static VocabPlanNotFoundException NoActivePlan() => new("No active vocabulary plan exists for this student.");
}

/// <summary>已有进行中计划（每个学生至多一个 Active，数据库部分唯一索引兜底）。→ 409 VOCAB_PLAN_ACTIVE_EXISTS。</summary>
public sealed class VocabPlanActiveExistsException : Exception
{
    public VocabPlanActiveExistsException() : base("An active vocabulary plan already exists for this student.") { }
}

/// <summary>version 不匹配，修改被拒绝且不写任何变更。→ 409 VOCAB_PLAN_VERSION_CONFLICT。</summary>
public sealed class VocabPlanVersionConflictException : Exception
{
    public VocabPlanVersionConflictException() : base("The vocabulary plan was modified concurrently; reload and retry.") { }
}

/// <summary>actor 无权执行该修改（学生对教师控制的计划缩小或重排范围、调低每日数量或结束计划）。→ 403 VOCAB_PLAN_FORBIDDEN。</summary>
public sealed class VocabPlanForbiddenException : Exception
{
    public VocabPlanForbiddenException(string message) : base(message) { }
}

/// <summary>计划不在 Active 状态；Completed/Ended 不可再修改。→ 409 VOCAB_PLAN_NOT_ACTIVE。</summary>
public sealed class VocabPlanNotActiveException : Exception
{
    public VocabPlanNotActiveException() : base("The vocabulary plan is no longer active.") { }
}

/// <summary>计划范围为空（书或所选单元没有任何词条）。→ 400 VOCAB_PLAN_SCOPE_EMPTY。</summary>
public sealed class VocabPlanScopeEmptyException : Exception
{
    public VocabPlanScopeEmptyException() : base("The vocabulary plan scope contains no words.") { }
}

/// <summary>书段列表不合法（为空、bookId 为空或重复、单元 ID 为空）。→ 400 VOCAB_PLAN_SCOPE_INVALID。</summary>
public sealed class VocabPlanScopeInvalidException : Exception
{
    public VocabPlanScopeInvalidException(string message) : base(message) { }
}
