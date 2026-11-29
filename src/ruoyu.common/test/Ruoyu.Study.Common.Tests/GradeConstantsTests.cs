using Ruoyu.Study.Common.Constants;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public class GradeConstantsTests
{
    [Fact]
    public void MinValue_ShouldBe1()
    {
        Assert.Equal(1, GradeConstants.MinValue);
    }

    [Fact]
    public void MaxValue_ShouldBe12()
    {
        Assert.Equal(12, GradeConstants.MaxValue);
    }

    [Fact]
    public void DisplayNames_ShouldContain12Grades()
    {
        Assert.Equal(12, GradeConstants.DisplayNames.Count);
    }

    [Fact]
    public void FullDisplayNames_ShouldContain12Grades()
    {
        Assert.Equal(12, GradeConstants.FullDisplayNames.Count);
    }

    [Fact]
    public void EnglishNames_ShouldContain12Grades()
    {
        Assert.Equal(12, GradeConstants.EnglishNames.Count);
    }

    [Theory]
    [InlineData(1, "小学一年级")]
    [InlineData(7, "初中一年级")]
    [InlineData(10, "高中一年级")]
    [InlineData(12, "高中三年级")]
    public void GetFullDisplayName_ValidGrade_ReturnsCorrectName(int grade, string expectedName)
    {
        Assert.Equal(expectedName, GradeConstants.GetFullDisplayName(grade));
    }

    [Theory]
    [InlineData(0, "未知")]
    [InlineData(13, "未知")]
    [InlineData(-1, "未知")]
    public void GetFullDisplayName_InvalidGrade_ReturnsUnknown(int grade, string expectedName)
    {
        Assert.Equal(expectedName, GradeConstants.GetFullDisplayName(grade));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(6, true)]
    [InlineData(12, true)]
    [InlineData(0, false)]
    [InlineData(13, false)]
    [InlineData(-1, false)]
    public void IsValid_ReturnsCorrectResult(int grade, bool expected)
    {
        Assert.Equal(expected, GradeConstants.IsValid(grade));
    }

    [Fact]
    public void ReverseDisplayNames_ShouldContain12Grades()
    {
        Assert.Equal(12, GradeConstants.ReverseDisplayNames.Count);
    }

    [Fact]
    public void ReverseDisplayNames_ShouldBeInverseOfDisplayNames()
    {
        foreach (var (key, value) in GradeConstants.DisplayNames)
        {
            Assert.Equal(key, GradeConstants.ReverseDisplayNames[value]);
        }
    }
}
