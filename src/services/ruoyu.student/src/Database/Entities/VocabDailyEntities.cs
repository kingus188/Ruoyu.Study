using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ruoyu.Study.Student.Database.Entities;

/// <summary>
/// 计划日实体（IKKT4V）。(plan_id, local_date) 复合主键；due_in_scope/reviewed_in_scope
/// 为卡键集合的 JSON 数组（[{"w":wordKey,"m":meaningKey}]）；completed_at 一旦写入不撤销。
/// </summary>
[Table("vocab_plan_day")]
public class VocabPlanDayEntity
{
    [Column("plan_id")]
    public Guid PlanId { get; set; }

    [Column("local_date")]
    public DateOnly LocalDate { get; set; }

    [Column("daily_tasks")]
    public string? DailyTasks { get; set; }

    [Column("new_words_target")]
    public int NewWordsTarget { get; set; }

    [Column("new_words_learned")]
    public int NewWordsLearned { get; set; }

    /// <summary>当日首次生成时快照的范围内到期卡键集合（JSON）。</summary>
    [Column("due_in_scope")]
    [Required]
    public string DueInScope { get; set; } = string.Empty;

    /// <summary>当日已复习的范围内卡键集合（JSON，只增）。</summary>
    [Column("reviewed_in_scope")]
    [Required]
    public string ReviewedInScope { get; set; } = string.Empty;

    [Column("completed_at")]
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>当日已观察到范围内没有可学新词；计划范围变化时清除（含已打卡的日，completed_at 不变）。</summary>
    [Column("new_words_exhausted")]
    public bool NewWordsExhausted { get; set; }

    /// <summary>乐观并发版本号。</summary>
    [Column("version")]
    public int Version { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; }

    public VocabPlanEntity Plan { get; set; } = null!;
}

/// <summary>
/// 已发题目实体（IKKT4V）。选项快照（JSON，[{optionId,text}]）不含对错标记；
/// correct_option_id 为正确选项的不透明 ID，只存于此表，不进入任何出题响应。
/// </summary>
[Table("vocab_issued_question")]
public class VocabIssuedQuestionEntity
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("student_id")]
    public Guid StudentId { get; set; }

    [Column("plan_id")]
    public Guid? PlanId { get; set; }

    /// <summary>题目种类（VocabQuestionKind，smallint）：1=新词、2=复习、3=再学一组。</summary>
    [Column("kind")]
    public int Kind { get; set; }

    [Column("word_key")]
    [Required]
    public string WordKey { get; set; } = string.Empty;

    [Column("meaning_key")]
    [Required]
    public string MeaningKey { get; set; } = string.Empty;

    [Column("word_id")]
    [Required]
    public string WordId { get; set; } = string.Empty;

    [Column("meaning_id")]
    [Required]
    public string MeaningId { get; set; } = string.Empty;

    [Column("book_id")]
    [Required]
    public string BookId { get; set; } = string.Empty;

    /// <summary>出题时命中的单元（单元范围计划）；整书或复习题为 null。</summary>
    [Column("unit_id")]
    public string? UnitId { get; set; }

    /// <summary>Direction: 1=English to Chinese, 2=Chinese to English, 3=fill letters, 7=part-of-speech choice.</summary>
    [Column("direction")]
    public int Direction { get; set; }

    /// <summary>题干文本（英译中为单词，中译英为释义）。</summary>
    [Column("prompt")]
    [Required]
    public string Prompt { get; set; } = string.Empty;

    [Column("anchor_word")]
    public string? AnchorWord { get; set; }

    [Column("part_of_speech")]
    public string? PartOfSpeech { get; set; }

    [Column("relation_type")]
    public string? RelationType { get; set; }

    [Column("family_source_word")]
    public string? FamilySourceWord { get; set; }

    [Column("family_source_relation_type")]
    public string? FamilySourceRelationType { get; set; }

    [Column("family_source_direction")]
    public string? FamilySourceDirection { get; set; }

    /// <summary>选项快照 JSON：[{optionId,text}]，不含对错标记与词库 wordId。</summary>
    [Column("options_snapshot")]
    public string? OptionsSnapshot { get; set; }

    [Column("correct_option_id")]
    public Guid? CorrectOptionId { get; set; }

    [Column("letter_pattern")]
    public string? LetterPattern { get; set; }

    [Column("answer_word")]
    public string? AnswerWord { get; set; }

    [Column("issued_at")]
    public DateTimeOffset IssuedAt { get; set; }

    [Column("expires_at")]
    public DateTimeOffset ExpiresAt { get; set; }

    [Column("answered_at")]
    public DateTimeOffset? AnsweredAt { get; set; }

    public StudentProfileEntity Student { get; set; } = null!;

    public VocabPlanEntity? Plan { get; set; }
}

/// <summary>
/// 作答记录实体（IKKT4V）。与 issued_question 一对一（主键 = issued_question_id 兜底），
/// 随题目级联删除；只追加（仓储不提供更新或删除）。
/// </summary>
[Table("vocab_attempt")]
public class VocabAttemptEntity
{
    [Column("issued_question_id")]
    public Guid IssuedQuestionId { get; set; }

    /// <summary>结果（VocabAttemptResult，smallint）：1=对、2=错、3=不认识。</summary>
    [Column("result")]
    public int Result { get; set; }

    [Column("selected_option_id")]
    public Guid? SelectedOptionId { get; set; }

    [Column("filled_letters")]
    public string? FilledLetters { get; set; }

    /// <summary>评分采用的实际用时（毫秒）。</summary>
    [Column("elapsed_ms")]
    public int ElapsedMs { get; set; }

    /// <summary>FSRS 评分（ReviewRating，smallint）。</summary>
    [Column("rating")]
    public int Rating { get; set; }

    [Column("answered_at")]
    public DateTimeOffset AnsweredAt { get; set; }

    /// <summary>作答时学生本地日期（PlanDay 归属）。</summary>
    [Column("local_date")]
    public DateOnly LocalDate { get; set; }

    public VocabIssuedQuestionEntity Question { get; set; } = null!;
}
