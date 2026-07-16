using FluentAssertions;
using Ruoyu.Study.Common.Ai;
using Xunit;

namespace Ruoyu.Study.Ai.Shared.Tests;

public class SensitiveDataMaskerTests
{
    [Fact]
    public void MaskApiKey_Null_ReturnsEmpty()
    {
        SensitiveDataMasker.MaskApiKey(null).Should().BeEmpty();
    }

    [Fact]
    public void MaskApiKey_EmptyString_ReturnsEmpty()
    {
        SensitiveDataMasker.MaskApiKey(string.Empty).Should().BeEmpty();
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("1234567")]
    public void MaskApiKey_ShorterThan8Chars_ReturnsStars(string apiKey)
    {
        SensitiveDataMasker.MaskApiKey(apiKey).Should().Be("****");
    }

    [Fact]
    public void MaskApiKey_Exactly8Chars_ReturnsFirst4AndLast4WithStars()
    {
        var result = SensitiveDataMasker.MaskApiKey("abcdefgh");
        result.Should().Be("abcd****efgh");
    }

    [Fact]
    public void MaskApiKey_LongKey_PreservesFirst4AndLast4()
    {
        var result = SensitiveDataMasker.MaskApiKey("sk-abcd1234567890wxyz");
        result.Should().StartWith("sk-a");
        result.Should().EndWith("wxyz");
        result.Should().Contain("****");
        result.Should().Be("sk-a****wxyz");
    }
}
