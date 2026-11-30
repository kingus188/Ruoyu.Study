using Ruoyu.Study.Common.Constants;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public class ReviewStatusConstantsTests
{
    [Fact]
    public void Pending_ShouldBe1()
    {
        Assert.Equal(1, ReviewStatusConstants.Pending);
    }

    [Fact]
    public void Confirmed_ShouldBe2()
    {
        Assert.Equal(2, ReviewStatusConstants.Confirmed);
    }

    [Fact]
    public void Rejected_ShouldBe3()
    {
        Assert.Equal(3, ReviewStatusConstants.Rejected);
    }

    [Fact]
    public void DisplayNames_ShouldContain3Statuses()
    {
        Assert.Equal(3, ReviewStatusConstants.DisplayNames.Count);
    }

    [Fact]
    public void EnglishNames_ShouldContain3Statuses()
    {
        Assert.Equal(3, ReviewStatusConstants.EnglishNames.Count);
    }
}
