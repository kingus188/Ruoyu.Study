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

    [Fact]
    public void GetDisplayName_InvalidSubject_ReturnsUnknown()
    {
        Assert.Equal("未知", SubjectConstants.GetDisplayName(0));
        Assert.Equal("未知", SubjectConstants.GetDisplayName(10));
        Assert.Equal("未知", SubjectConstants.GetDisplayName(-1));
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

    [Fact]
    public void ReverseDisplayNames_ShouldContain9Subjects()
    {
        Assert.Equal(9, SubjectConstants.ReverseDisplayNames.Count);
    }

    [Fact]
    public void ReverseDisplayNames_ShouldBeInverseOfDisplayNames()
    {
        foreach (var (key, value) in SubjectConstants.DisplayNames)
        {
            Assert.Equal(key, SubjectConstants.ReverseDisplayNames[value]);
        }
    }
}
