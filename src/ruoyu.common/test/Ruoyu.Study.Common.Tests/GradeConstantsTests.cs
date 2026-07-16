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
    [InlineData(1, "一年级")]
    [InlineData(2, "二年级")]
    [InlineData(3, "三年级")]
    [InlineData(4, "四年级")]
    [InlineData(5, "五年级")]
    [InlineData(6, "六年级")]
    [InlineData(7, "初一")]
    [InlineData(8, "初二")]
    [InlineData(9, "初三")]
    [InlineData(10, "高一")]
    [InlineData(11, "高二")]
    [InlineData(12, "高三")]
    public void GetDisplayName_ValidGrade_ReturnsCorrectName(int grade, string expectedName)
    {
        Assert.Equal(expectedName, GradeConstants.GetDisplayName(grade));
    }

    [Theory]
    [InlineData(0, "未知")]
    [InlineData(13, "未知")]
    [InlineData(-1, "未知")]
    public void GetDisplayName_InvalidGrade_ReturnsUnknown(int grade, string expectedName)
    {
        Assert.Equal(expectedName, GradeConstants.GetDisplayName(grade));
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
    [InlineData(1, "GRADE_PRIMARY_1")]
    [InlineData(6, "GRADE_PRIMARY_6")]
    [InlineData(7, "GRADE_MIDDLE_1")]
    [InlineData(9, "GRADE_MIDDLE_3")]
    [InlineData(10, "GRADE_HIGH_1")]
    [InlineData(12, "GRADE_HIGH_3")]
    public void GetEnglishName_ValidGrade_ReturnsCorrectName(int grade, string expectedName)
    {
        Assert.Equal(expectedName, GradeConstants.GetEnglishName(grade));
    }

    [Theory]
    [InlineData(0, "UNKNOWN")]
    [InlineData(13, "UNKNOWN")]
    [InlineData(-1, "UNKNOWN")]
    public void GetEnglishName_InvalidGrade_ReturnsUnknown(int grade, string expectedName)
    {
        Assert.Equal(expectedName, GradeConstants.GetEnglishName(grade));
    }

    [Theory]
    [InlineData("一年级", 1)]
    [InlineData("六年级", 6)]
    [InlineData("初一", 7)]
    [InlineData("高三", 12)]
    public void FromDisplayName_ValidShortName_ReturnsCorrectGrade(string name, int expected)
    {
        Assert.Equal(expected, GradeConstants.FromDisplayName(name));
    }

    [Theory]
    [InlineData("小学一年级", 1)]
    [InlineData("初中三年级", 9)]
    [InlineData("高中三年级", 12)]
    public void FromDisplayName_ValidFullName_ReturnsCorrectGrade(string name, int expected)
    {
        Assert.Equal(expected, GradeConstants.FromDisplayName(name));
    }

    [Theory]
    [InlineData("小学一年级", 1)]
    [InlineData("小学六年级", 6)]
    [InlineData("高中三年级", 12)]
    public void FromDisplayName_FullNameCaseInsensitive_ReturnsCorrectGrade(string name, int expected)
    {
        // FullDisplayNames 回退匹配使用 OrdinalIgnoreCase
        var upperName = name.ToUpperInvariant();
        Assert.Equal(expected, GradeConstants.FromDisplayName(upperName));
    }

    [Fact]
    public void FromDisplayName_NullName_ReturnsZero()
    {
        Assert.Equal(0, GradeConstants.FromDisplayName(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("未知年级")]
    [InlineData("幼儿园")]
    public void FromDisplayName_InvalidName_ReturnsZero(string name)
    {
        Assert.Equal(0, GradeConstants.FromDisplayName(name));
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
