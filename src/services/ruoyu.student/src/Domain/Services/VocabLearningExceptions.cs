namespace Ruoyu.Study.Student.Domain.Services;

public sealed class VocabAudioLockedException : Exception
{
    public VocabAudioLockedException() : base("Pronunciation is available after answering the question.") { }
}

public sealed class VocabAudioUnavailableException : Exception
{
    public VocabAudioUnavailableException() : base("Pronunciation is temporarily unavailable.") { }
}


/// <summary>题目不存在或不属于该学生（不区分，避免探测）。→ 404 VOCAB_QUESTION_NOT_FOUND。</summary>
public sealed class VocabQuestionNotFoundException : Exception
{
    public VocabQuestionNotFoundException(Guid questionId) : base($"Vocabulary question {questionId} was not found.") { }
}

/// <summary>题目已过期（默认 30 分钟），不再判分。→ 410 VOCAB_QUESTION_EXPIRED。</summary>
public sealed class VocabQuestionExpiredException : Exception
{
    public VocabQuestionExpiredException() : base("The vocabulary question has expired and can no longer be answered.") { }
}

/// <summary>所选选项不属于该题目。→ 400 VOCAB_OPTION_INVALID。</summary>
public sealed class VocabOptionInvalidException : Exception
{
    public VocabOptionInvalidException() : base("The selected option does not belong to the question.") { }
}

/// <summary>当天打卡未完成，不能开始再学一组。→ 409 VOCAB_DAY_NOT_COMPLETED。</summary>
public sealed class VocabDayNotCompletedException : Exception
{
    public VocabDayNotCompletedException() : base("The daily check-in must be completed before learning another group.") { }
}

/// <summary>
/// 词库暂时不可用（Lexarbor 5xx/429/超时/网络/未配置等）。→ 503 VOCAB_CATALOG_UNAVAILABLE。
/// 开始当日学习与发题抛出时不改变任何学习状态；已发出的题目仍可判分（ADR-0019 第 4 条）。
/// </summary>
public sealed class VocabCatalogUnavailableException : Exception
{
    public VocabCatalogUnavailableException() : base("The vocabulary catalog is temporarily unavailable.") { }
}

/// <summary>并发作答撞 attempt 唯一约束：首次提交已判分，重读首次结果返回。</summary>
public sealed class VocabAttemptDuplicateException : Exception
{
    public VocabAttemptDuplicateException() : base("The question has already been answered concurrently.") { }
}

/// <summary>计划日并发写冲突（乐观版本）：调用方重读后重放增量。</summary>
public sealed class VocabPlanDayConflictException : Exception
{
    public VocabPlanDayConflictException() : base("The vocabulary plan day was modified concurrently; reload and retry.") { }
}
