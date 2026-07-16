using Ruoyu.Study.Common.Constants;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public class ClassificationConstantsTests
{
    [Fact]
    public void Mistake_ShouldBe1()
    {
        Assert.Equal(1, ClassificationConstants.Mistake);
    }

    [Fact]
    public void Homework_ShouldBe2()
    {
        Assert.Equal(2, ClassificationConstants.Homework);
    }

    [Fact]
    public void DisplayNames_ShouldContain2Classifications()
    {
        Assert.Equal(2, ClassificationConstants.DisplayNames.Count);
    }

    [Fact]
    public void EnglishNames_ShouldContain2Classifications()
    {
        Assert.Equal(2, ClassificationConstants.EnglishNames.Count);
    }

    [Theory]
    [InlineData(ClassificationConstants.Mistake, "错题")]
    [InlineData(ClassificationConstants.Homework, "作业")]
    public void GetDisplayName_ValidClassification_ReturnsCorrectName(int classification, string expectedName)
    {
        Assert.Equal(expectedName, ClassificationConstants.GetDisplayName(classification));
    }

    [Theory]
    [InlineData(0, "未知")]
    [InlineData(3, "未知")]
    [InlineData(-1, "未知")]
    public void GetDisplayName_InvalidClassification_ReturnsUnknown(int classification, string expectedName)
    {
        Assert.Equal(expectedName, ClassificationConstants.GetDisplayName(classification));
    }

    [Theory]
    [InlineData(ClassificationConstants.Mistake, "MISTAKE")]
    [InlineData(ClassificationConstants.Homework, "HOMEWORK")]
    public void GetEnglishName_ValidClassification_ReturnsCorrectName(int classification, string expectedName)
    {
        Assert.Equal(expectedName, ClassificationConstants.GetEnglishName(classification));
    }

    [Theory]
    [InlineData(0, "UNKNOWN")]
    [InlineData(3, "UNKNOWN")]
    [InlineData(-1, "UNKNOWN")]
    public void GetEnglishName_InvalidClassification_ReturnsUnknown(int classification, string expectedName)
    {
        Assert.Equal(expectedName, ClassificationConstants.GetEnglishName(classification));
    }
}
