using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyLearningOptionsTests
{
    [Fact]
    public void DefaultFillLettersThresholdIsIndependentAndValid()
    {
        var options = new VocabularyLearningOptions();
        Assert.Null(typeof(VocabularyLearningOptions).GetProperty("FillLettersEnabled"));
        Assert.Equal(15000, options.FillLettersSlowAnswerMs);
        Assert.Equal(8000, options.SlowAnswerMs);
        Assert.Empty(VocabularyLearningOptions.Validate(options));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task InvalidFillLettersThresholdFailsStartupWithOnlyItsKey(int threshold)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<IValidateOptions<VocabularyLearningOptions>, VocabularyLearningOptionsValidation>();
        builder.Services.AddOptions<VocabularyLearningOptions>()
            .Configure(options => options.FillLettersSlowAnswerMs = threshold).ValidateOnStart();
        using var host = builder.Build();
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
        Assert.Equal(new[] { "VocabularyLearning:FillLettersSlowAnswerMs must be greater than 0." }, error.Failures);
    }
}
