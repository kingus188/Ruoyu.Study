using Microsoft.Extensions.Options;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>
/// VocabularyLearning:Fsrs 配置节的启动校验：非法配置使启动失败。
/// </summary>
public sealed class VocabularyFsrsOptionsValidation : IValidateOptions<VocabularyFsrsOptions>
{
    public ValidateOptionsResult Validate(string? name, VocabularyFsrsOptions options)
    {
        var failures = VocabularyFsrsOptions.Validate(options).ToList();
        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
