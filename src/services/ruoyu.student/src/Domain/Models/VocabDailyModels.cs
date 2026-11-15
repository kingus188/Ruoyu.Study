namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>题目种类（ADR-0019 IssuedQuestion.kind）：新词、复习、再学一组。</summary>
public enum VocabQuestionKind
{
    New = 1,
    Review = 2,
    Extra = 3,
}

/// <summary>Question direction; a card first appears as English to Chinese.</summary>
public enum VocabQuestionDirection
{
    /// <summary>英译中：题干为英文单词，选项为中文释义。</summary>
    EnglishToChinese = 1,

    /// <summary>中译英：题干为中文释义，选项为英文单词。</summary>
    ChineseToEnglish = 2,

    /// <summary>Recall hidden letters from a persisted word pattern.</summary>
    FillLetters = 3,

    FormChoice = 4,
    RelationChoice = 5,
    FormFill = 6,
    PartOfSpeechChoice = 7,
}

public static class VocabQuestionDirections
{
    public static bool IsSpelling(this VocabQuestionDirection direction) =>
        direction is VocabQuestionDirection.FillLetters or VocabQuestionDirection.FormFill;

    public static bool IsLinked(this VocabQuestionDirection direction) =>
        direction is VocabQuestionDirection.FormChoice or VocabQuestionDirection.RelationChoice or VocabQuestionDirection.FormFill;

    public static bool ShowsTargetWord(this VocabQuestionDirection direction) =>
        direction is VocabQuestionDirection.EnglishToChinese or VocabQuestionDirection.RelationChoice;
}

/// <summary>作答结果：答对 / 答错 / 不认识（不认识等同答错，评分 Again）。</summary>
public enum VocabAttemptResult
{
    Correct = 1,
    Wrong = 2,
    Unknown = 3,
}

/// <summary>
/// 计划日（ADR-0019 PlanDay）：(planId, localDate) 唯一。DueInScope / ReviewedInScope
/// 为卡键集合（首次生成时快照 / 当日已复习集合），completedAt 一旦写入不撤销；
/// 写入条件见 ADR-0019「持续计划」节的当日打卡。
/// </summary>
public sealed class VocabPlanDayModel
{
    public Guid PlanId { get; set; }

    public DateOnly LocalDate { get; set; }

    public int NewWordsTarget { get; set; }

    /// <summary>当日已学新词数（按单词计，含再学一组）。</summary>
    public int NewWordsLearned { get; set; }

    public VocabDailyTasks? Tasks { get; set; }

    /// <summary>Meaning keys assigned to the independent, word-limited review group.</summary>
    public List<CardKey> DueInScope { get; set; } = [];

    /// <summary>当日已复习的范围内卡键集合（只增）。</summary>
    public List<CardKey> ReviewedInScope { get; set; } = [];

    /// <summary>完成当日要求（新词 + 范围内复习）的时刻；null = 未完成。</summary>
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>当日已观察到范围内没有可学新词（新词完成的另一条件）；范围变化后清除。</summary>
    public bool NewWordsExhausted { get; set; }

    /// <summary>乐观并发版本号。</summary>
    public int Version { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>已发题目的选项快照（不含任何对错标记）。</summary>
public sealed record VocabQuestionOption(Guid OptionId, string Text);

/// <summary>
/// 已发题目（ADR-0019 IssuedQuestion）。正确选项 ID 只存于本表对应行，
/// 任何返回给 Portal 的题目视图都不得携带 CorrectOptionId 与选项对错信息。
/// </summary>
public sealed class VocabIssuedQuestionModel
{
    public Guid Id { get; set; }

    public Guid StudentId { get; set; }

    public Guid? PlanId { get; set; }

    public VocabQuestionKind Kind { get; set; }

    public string WordKey { get; set; } = string.Empty;

    public string MeaningKey { get; set; } = string.Empty;

    public string WordId { get; set; } = string.Empty;

    public string MeaningId { get; set; } = string.Empty;

    public string BookId { get; set; } = string.Empty;

    /// <summary>出题时命中的单元（单元范围计划）；整书范围或复习题为 null。</summary>
    public string? UnitId { get; set; }

    public VocabQuestionDirection Direction { get; set; }

    /// <summary>题干文本（英译中为单词，中译英为释义）。</summary>
    public string Prompt { get; set; } = string.Empty;

    public string? AnchorWord { get; set; }

    public string? PartOfSpeech { get; set; }
    public string? RelationType { get; set; }
    public VocabFamilyHint? FamilySource { get; set; }

    public List<VocabQuestionOption> Options { get; set; } = [];

    /// <summary>正确选项的不透明 ID；只存服务端，不进入任何出题响应。</summary>
    public Guid? CorrectOptionId { get; set; }

    /// <summary>Visible characters and null blanks; persisted only, never an answer DTO.</summary>
    public List<string?>? LetterPattern { get; set; }

    /// <summary>Exact answer word, revealed only after saved judgement.</summary>
    public string? AnswerWord { get; set; }

    public DateTimeOffset IssuedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? AnsweredAt { get; set; }
}

public sealed record VocabFamilyHint(string Word, string RelationType, string Direction);

/// <summary>作答记录（ADR-0019 Attempt）：与 IssuedQuestion 一对一（唯一约束兜底）。</summary>
public sealed class VocabAttemptModel
{
    public Guid IssuedQuestionId { get; set; }

    public VocabAttemptResult Result { get; set; }

    /// <summary>学生所选选项；不认识时为 null。</summary>
    public Guid? SelectedOptionId { get; set; }

    /// <summary>Original submitted letters, preserving case.</summary>
    public List<string>? FilledLetters { get; set; }

    /// <summary>评分采用的实际用时（客户端上报与服务端 issuedAt→answeredAt 取较大值，毫秒）。</summary>
    public int ElapsedMs { get; set; }

    public ReviewRating Rating { get; set; }

    public DateTimeOffset AnsweredAt { get; set; }

    /// <summary>作答时学生本地日期（PlanDay 归属与统计口径）。</summary>
    public DateOnly LocalDate { get; set; }
}

/// <summary>GET today 的当日快照（打卡口径见 ADR-0019 / CONTEXT.md）。</summary>
public sealed record VocabTodaySnapshot(
    Guid PlanId,
    DateOnly LocalDate,
    int NewWordsTarget,
    int NewWordsLearned,
    int ReviewRequired,
    int ReviewCompleted,
    int AllDueCount,
    DateTimeOffset? CompletedAt,
    bool CanLearnExtra,
    DateTimeOffset? TeacherAdjustedAt,
    bool NewWordsExhausted = false,
    int? LearningRequired = null,
    int? LearningCompleted = null,
    int FillReviewRequired = 0,
    int FillReviewCompleted = 0,
    int? ExtraBatchSize = null,
    VocabExtraBatchSnapshot? ExtraBatch = null);

/// <summary>questions/next 的结果：下一题，或 done 及原因。</summary>
public sealed record VocabNextQuestionOutcome(
    VocabIssuedQuestionModel? Question,
    string? DoneReason,
    VocabExtraBatchSnapshot? ExtraBatch = null)
{
    public static VocabNextQuestionOutcome Next(VocabIssuedQuestionModel question, VocabExtraBatchSnapshot? extraBatch = null) => new(question, null, extraBatch);

    public static VocabNextQuestionOutcome Done(string reason, VocabExtraBatchSnapshot? extraBatch = null) => new(null, reason, extraBatch);
}

/// <summary>判分结果（含返回给 Portal 的正确选项 ID）。</summary>
public sealed record VocabAnswerResult(
    Guid QuestionId,
    VocabAttemptResult Result,
    Guid? CorrectOptionId,
    ReviewRating Rating,
    DateTimeOffset DueAt,
    string? CorrectWord = null);

public sealed record VocabFreeReviewSnapshot(Guid StudentId, DateOnly LocalDate, int AllDue);
