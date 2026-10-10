namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>
/// VocabularyLearning:Fsrs 配置节。默认值与 py-fsrs 6.3.2 参考调度器一致
/// （desired_retention 0.9、学习步骤 1/10 分钟、重学步骤 10 分钟、最大间隔 36500 天）。
/// 非法配置使启动失败，错误只引用对应的配置键。
/// </summary>
public sealed class VocabularyFsrsOptions
{
    public const string SectionName = "VocabularyLearning:Fsrs";

    public double DesiredRetention { get; set; } = 0.9;

    /// <summary>熟悉阶段阈值（按 stability 天数），默认 7 天。</summary>
    public double FamiliarThresholdDays { get; set; } = 7.0;

    /// <summary>掌握阶段阈值（按 stability 天数），默认 21 天，必须大于熟悉阈值。</summary>
    public double MasteredThresholdDays { get; set; } = 21.0;

    /// <summary>学习步骤（分钟）。空列表表示新词直接进入 Review 调度。</summary>
    public int[] LearningStepsMinutes { get; set; } = [1, 10];

    /// <summary>重学步骤（分钟）。空列表表示遗忘后不进入 Relearning。</summary>
    public int[] RelearningStepsMinutes { get; set; } = [10];

    public int MaximumIntervalDays { get; set; } = 36500;

    /// <summary>
    /// 返回全部违规项；每条错误只引用一个配置键。无违规时返回空序列。
    /// </summary>
    public static IEnumerable<string> Validate(VocabularyFsrsOptions options)
    {
        if (options.DesiredRetention <= 0 || options.DesiredRetention >= 1 ||
            double.IsNaN(options.DesiredRetention))
        {
            yield return $"{SectionName}:DesiredRetention must be greater than 0 and less than 1.";
        }

        if (double.IsNaN(options.FamiliarThresholdDays) || options.FamiliarThresholdDays <= 0)
        {
            yield return $"{SectionName}:FamiliarThresholdDays must be greater than 0.";
        }

        if (double.IsNaN(options.MasteredThresholdDays) ||
            options.MasteredThresholdDays <= options.FamiliarThresholdDays)
        {
            yield return $"{SectionName}:MasteredThresholdDays must be greater than FamiliarThresholdDays.";
        }

        foreach (var (name, steps) in new[]
                 {
                     ($"{SectionName}:LearningStepsMinutes", options.LearningStepsMinutes),
                     ($"{SectionName}:RelearningStepsMinutes", options.RelearningStepsMinutes),
                 })
        {
            if (steps is null)
            {
                yield return $"{name} must not be null.";
            }
            else if (steps.Any(step => step <= 0))
            {
                yield return $"{name} must only contain positive minute values.";
            }
        }

        if (options.MaximumIntervalDays < 1)
        {
            yield return $"{SectionName}:MaximumIntervalDays must be at least 1.";
        }
    }
}
