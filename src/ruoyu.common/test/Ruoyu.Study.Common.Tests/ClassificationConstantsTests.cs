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

}
