using Ruoyu.Study.Common.Constants;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public class ErrorTypeConstantsTests
{
    [Fact]
    public void MinValue_ShouldBe1()
    {
        Assert.Equal(1, ErrorTypeConstants.MinValue);
    }

    [Fact]
    public void MaxValue_ShouldBe6()
    {
        Assert.Equal(6, ErrorTypeConstants.MaxValue);
    }

    [Fact]
    public void DisplayNames_ShouldContain6Types()
    {
        Assert.Equal(6, ErrorTypeConstants.DisplayNames.Count);
    }

    [Fact]
    public void EnglishNames_ShouldContain6Types()
    {
        Assert.Equal(6, ErrorTypeConstants.EnglishNames.Count);
    }

    [Theory]
    [InlineData(1, "概念理解")]
    [InlineData(2, "计算错误")]
    [InlineData(3, "审题不清")]
    [InlineData(4, "思路错误")]
    [InlineData(5, "步骤遗漏")]
    [InlineData(6, "其他")]
    public void GetDisplayName_ValidType_ReturnsCorrectName(int type, string expectedName)
    {
        Assert.Equal(expectedName, ErrorTypeConstants.GetDisplayName(type));
    }

    [Theory]
    [InlineData(0, "其他")]
    [InlineData(7, "其他")]
    [InlineData(-1, "其他")]
    public void GetDisplayName_InvalidType_ReturnsOther(int type, string expectedName)
    {
        // 注意：ErrorTypeConstants 的无效值返回 "其他" 而非 "未知"
        Assert.Equal(expectedName, ErrorTypeConstants.GetDisplayName(type));
    }

    [Theory]
    [InlineData(1, "CONCEPT")]
    [InlineData(2, "CALCULATION")]
    [InlineData(3, "MISREAD")]
    [InlineData(4, "METHOD")]
    [InlineData(5, "OMISSION")]
    [InlineData(6, "OTHER")]
    public void GetEnglishName_ValidType_ReturnsCorrectName(int type, string expectedName)
    {
        Assert.Equal(expectedName, ErrorTypeConstants.GetEnglishName(type));
    }

    [Theory]
    [InlineData(0, "OTHER")]
    [InlineData(7, "OTHER")]
    [InlineData(-1, "OTHER")]
    public void GetEnglishName_InvalidType_ReturnsOther(int type, string expectedName)
    {
        // 注意：ErrorTypeConstants 的无效值返回 "OTHER" 而非 "UNKNOWN"
        Assert.Equal(expectedName, ErrorTypeConstants.GetEnglishName(type));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(6, true)]
    [InlineData(0, false)]
    [InlineData(7, false)]
    [InlineData(-1, false)]
    public void IsValid_ReturnsCorrectResult(int type, bool expected)
    {
        Assert.Equal(expected, ErrorTypeConstants.IsValid(type));
    }
}
