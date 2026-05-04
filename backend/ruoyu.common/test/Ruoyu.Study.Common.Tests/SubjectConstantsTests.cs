using Ruoyu.Study.Common.Constants;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public class SubjectConstantsTests
{
    [Fact]
    public void MinValue_ShouldBe1()
    {
        Assert.Equal(1, SubjectConstants.MinValue);
    }

    [Fact]
    public void MaxValue_ShouldBe9()
    {
        Assert.Equal(9, SubjectConstants.MaxValue);
    }

    [Fact]
    public void DisplayNames_ShouldContain9Subjects()
    {
        Assert.Equal(9, SubjectConstants.DisplayNames.Count);
    }

    [Fact]
    public void EnglishNames_ShouldContain9Subjects()
    {
        Assert.Equal(9, SubjectConstants.EnglishNames.Count);
    }

    [Theory]
    [InlineData(1, "语文")]
    [InlineData(2, "数学")]
    [InlineData(3, "英语")]
    [InlineData(4, "物理")]
    [InlineData(5, "化学")]
    [InlineData(6, "生物")]
    [InlineData(7, "历史")]
    [InlineData(8, "地理")]
    [InlineData(9, "政治")]
    public void GetDisplayName_ValidSubject_ReturnsCorrectName(int subject, string expectedName)
    {
        Assert.Equal(expectedName, SubjectConstants.GetDisplayName(subject));
    }

    [Theory]
    [InlineData(1, "CHINESE")]
    [InlineData(2, "MATHEMATICS")]
    [InlineData(3, "ENGLISH")]
    [InlineData(4, "PHYSICS")]
    [InlineData(5, "CHEMISTRY")]
    [InlineData(6, "BIOLOGY")]
    [InlineData(7, "HISTORY")]
    [InlineData(8, "GEOGRAPHY")]
    [InlineData(9, "POLITICS")]
    public void GetEnglishName_ValidSubject_ReturnsCorrectName(int subject, string expectedName)
    {
        Assert.Equal(expectedName, SubjectConstants.GetEnglishName(subject));
    }

    [Fact]
    public void GetDisplayName_InvalidSubject_ReturnsUnknown()
    {
        Assert.Equal("未知", SubjectConstants.GetDisplayName(0));
        Assert.Equal("未知", SubjectConstants.GetDisplayName(10));
        Assert.Equal("未知", SubjectConstants.GetDisplayName(-1));
    }

    [Fact]
    public void GetEnglishName_InvalidSubject_ReturnsUnknown()
    {
        Assert.Equal("UNKNOWN", SubjectConstants.GetEnglishName(0));
        Assert.Equal("UNKNOWN", SubjectConstants.GetEnglishName(10));
        Assert.Equal("UNKNOWN", SubjectConstants.GetEnglishName(-1));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(9, true)]
    [InlineData(0, false)]
    [InlineData(10, false)]
    [InlineData(-1, false)]
    public void IsValid_ReturnsCorrectResult(int subject, bool expected)
    {
        Assert.Equal(expected, SubjectConstants.IsValid(subject));
    }

    [Fact]
    public void DateFormat_ShouldBeExpected()
    {
        Assert.Equal("yyyy-MM-dd", SubjectConstants.DateFormat);
    }
}
