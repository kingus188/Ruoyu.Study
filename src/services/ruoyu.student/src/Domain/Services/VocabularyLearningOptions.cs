namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>
/// VocabularyLearning 配置节中除 Fsrs 外的学习编排参数（IKKT4V）。
/// 与 VocabularyLearning:Fsrs 相同模式：启动时校验，非法值使启动失败，
/// 错误只引用对应配置键。
/// </summary>
public sealed class VocabularyLearningOptions
{
    public const string SectionName = "VocabularyLearning";

    /// <summary>Allow new fill-in-letters review questions after the coordinated rollout.</summary>
    public bool FillLettersEnabled { get; set; }

    /// <summary>答对但用时超过该阈值（毫秒）评 Hard；默认 8000。服务端以 issuedAt→answeredAt 兜底取较大值。</summary>
    public int SlowAnswerMs { get; set; } = 8000;

    /// <summary>Correct fill-in-letters answers above this duration receive Hard.</summary>
    public int FillLettersSlowAnswerMs { get; set; } = 15000;

    /// <summary>题目有效期（分钟）；过期后作答返回 410，不判分。默认 30。</summary>
    public int QuestionExpiryMinutes { get; set; } = 30;

    /// <summary>返回全部违规项；每条错误只引用一个配置键。无违规时返回空序列。</summary>
    public static IEnumerable<string> Validate(VocabularyLearningOptions options)
    {
        if (options.SlowAnswerMs <= 0)
        {
            yield return $"{SectionName}:SlowAnswerMs must be greater than 0.";
        }

        if (options.FillLettersSlowAnswerMs <= 0)
        {
            yield return $"{SectionName}:FillLettersSlowAnswerMs must be greater than 0.";
        }

        if (options.QuestionExpiryMinutes < 1)
        {
            yield return $"{SectionName}:QuestionExpiryMinutes must be at least 1.";
        }
    }
}
