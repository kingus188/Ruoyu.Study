using Microsoft.Extensions.Options;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>
/// VocabularyLearning 学习编排参数的启动校验：非法配置使启动失败。
/// </summary>
public sealed class VocabularyLearningOptionsValidation : IValidateOptions<VocabularyLearningOptions>
{
    public ValidateOptionsResult Validate(string? name, VocabularyLearningOptions options)
    {
        var failures = VocabularyLearningOptions.Validate(options).ToList();
        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
