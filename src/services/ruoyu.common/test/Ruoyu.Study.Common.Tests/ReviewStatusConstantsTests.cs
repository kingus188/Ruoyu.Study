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

    [Theory]
    [InlineData(ReviewStatusConstants.Pending, "待审核")]
    [InlineData(ReviewStatusConstants.Confirmed, "已确认")]
    [InlineData(ReviewStatusConstants.Rejected, "已驳回")]
    public void GetDisplayName_ValidStatus_ReturnsCorrectName(int status, string expectedName)
    {
        Assert.Equal(expectedName, ReviewStatusConstants.GetDisplayName(status));
    }

    [Theory]
    [InlineData(0, "未知")]
    [InlineData(4, "未知")]
    [InlineData(-1, "未知")]
    public void GetDisplayName_InvalidStatus_ReturnsUnknown(int status, string expectedName)
    {
        Assert.Equal(expectedName, ReviewStatusConstants.GetDisplayName(status));
    }

    [Theory]
    [InlineData(ReviewStatusConstants.Pending, "PENDING_REVIEW")]
    [InlineData(ReviewStatusConstants.Confirmed, "CONFIRMED")]
    [InlineData(ReviewStatusConstants.Rejected, "REJECTED")]
    public void GetEnglishName_ValidStatus_ReturnsCorrectName(int status, string expectedName)
    {
        Assert.Equal(expectedName, ReviewStatusConstants.GetEnglishName(status));
    }

    [Theory]
    [InlineData(0, "UNKNOWN")]
    [InlineData(4, "UNKNOWN")]
    [InlineData(-1, "UNKNOWN")]
    public void GetEnglishName_InvalidStatus_ReturnsUnknown(int status, string expectedName)
    {
        Assert.Equal(expectedName, ReviewStatusConstants.GetEnglishName(status));
    }
}
