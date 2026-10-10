using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4S 配置校验测试：非法 retention / 阶段阈值 / 步骤使启动失败，
/// 错误只引用对应的配置键。
/// </summary>
public sealed class VocabularyFsrsOptionsTests
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(-0.1)]
    public void InvalidRetentionFailsReferencingOnlyItsKey(double retention)
    {
        var options = new VocabularyFsrsOptions { DesiredRetention = retention };
        var failures = VocabularyFsrsOptions.Validate(options).ToList();

        var failure = Assert.Single(failures);
        Assert.Contains("VocabularyLearning:Fsrs:DesiredRetention", failure);
        // 错误只引用本配置键，不牵连其他键。
        Assert.DoesNotContain("MasteredThresholdDays", failure);
        Assert.DoesNotContain("LearningStepsMinutes", failure);
    }

    [Fact]
    public void NonIncreasingThresholdsFail()
    {
        var equal = new VocabularyFsrsOptions { FamiliarThresholdDays = 7, MasteredThresholdDays = 7 };
        Assert.Contains(VocabularyFsrsOptions.Validate(equal),
            message => message.Contains("VocabularyLearning:Fsrs:MasteredThresholdDays"));

        var decreasing = new VocabularyFsrsOptions { FamiliarThresholdDays = 21, MasteredThresholdDays = 7 };
        Assert.Contains(VocabularyFsrsOptions.Validate(decreasing),
            message => message.Contains("VocabularyLearning:Fsrs:MasteredThresholdDays"));
    }

    [Fact]
    public void NonPositiveStepsFail()
    {
        var options = new VocabularyFsrsOptions { LearningStepsMinutes = [1, 0], RelearningStepsMinutes = [-5] };
        var failures = VocabularyFsrsOptions.Validate(options).ToList();
        Assert.Contains(failures, m => m.Contains("VocabularyLearning:Fsrs:LearningStepsMinutes"));
        Assert.Contains(failures, m => m.Contains("VocabularyLearning:Fsrs:RelearningStepsMinutes"));
    }

    [Fact]
    public void DefaultsAreValid()
    {
        Assert.Empty(VocabularyFsrsOptions.Validate(new VocabularyFsrsOptions()));
    }

    [Fact]
    public void InvalidConfigurationFailsServiceProviderResolution()
    {
        var services = new ServiceCollection()
            .AddOptions<VocabularyFsrsOptions>()
            .Configure(options => options.DesiredRetention = 1.0)
            .Services
            .AddSingleton<IValidateOptions<VocabularyFsrsOptions>, VocabularyFsrsOptionsValidation>()
            .BuildServiceProvider();

        var error = Assert.Throws<OptionsValidationException>(() =>
            services.GetRequiredService<IOptions<VocabularyFsrsOptions>>().Value);

        Assert.Contains("VocabularyLearning:Fsrs:DesiredRetention", string.Join(";", error.Failures));
    }
}
