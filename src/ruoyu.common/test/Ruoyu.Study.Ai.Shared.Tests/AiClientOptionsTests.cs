using FluentAssertions;
using Ruoyu.Study.Common.Ai;
using Xunit;

namespace Ruoyu.Study.Ai.Shared.Tests;

/// <summary>
/// Testable concrete subclass since AiClientOptions is abstract.
/// </summary>
public class TestAiClientOptions : AiClientOptions { }

public class AiClientOptionsTests
{
    [Fact]
    public void Defaults_ShouldMatchExpectedValues()
    {
        var options = new TestAiClientOptions();

        options.TimeoutSeconds.Should().Be(60);
        options.MaxRetries.Should().Be(2);
        options.RetryDelayMs.Should().Be(1000);
        options.ApiKey.Should().BeEmpty();
        options.BaseUrl.Should().BeEmpty();
        options.Model.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsConfigured_ShouldBeFalse_WhenApiKeyIsBlank(string? apiKey)
    {
        var options = new TestAiClientOptions { ApiKey = apiKey! };
        options.IsConfigured.Should().BeFalse();
    }

    [Theory]
    [InlineData("sk-abc")]
    [InlineData("key-with-spaces-around  ")]
    public void IsConfigured_ShouldBeTrue_WhenApiKeyHasNonWhitespaceContent(string apiKey)
    {
        var options = new TestAiClientOptions { ApiKey = apiKey };
        options.IsConfigured.Should().BeTrue();
    }
}
