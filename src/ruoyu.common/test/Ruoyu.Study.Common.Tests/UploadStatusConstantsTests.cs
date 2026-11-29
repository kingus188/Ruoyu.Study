using Ruoyu.Study.Common.Constants;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public class UploadStatusConstantsTests
{
    [Fact]
    public void Pending_ShouldBe1()
    {
        Assert.Equal(1, UploadStatusConstants.Pending);
    }

    [Fact]
    public void Processing_ShouldBe2()
    {
        Assert.Equal(2, UploadStatusConstants.Processing);
    }

    [Fact]
    public void UnderReview_ShouldBe3()
    {
        Assert.Equal(3, UploadStatusConstants.UnderReview);
    }

    [Fact]
    public void Failed_ShouldBe4()
    {
        Assert.Equal(4, UploadStatusConstants.Failed);
    }

    [Fact]
    public void Returned_ShouldBe5()
    {
        Assert.Equal(5, UploadStatusConstants.Returned);
    }

    [Fact]
    public void DisplayNames_ShouldContain5Statuses()
    {
        Assert.Equal(5, UploadStatusConstants.DisplayNames.Count);
    }

    [Fact]
    public void EnglishNames_ShouldContain5Statuses()
    {
        Assert.Equal(5, UploadStatusConstants.EnglishNames.Count);
    }

    [Theory]
    [InlineData(UploadStatusConstants.Pending, "PENDING")]
    [InlineData(UploadStatusConstants.Processing, "PROCESSING")]
    [InlineData(UploadStatusConstants.UnderReview, "UNDER_REVIEW")]
    [InlineData(UploadStatusConstants.Failed, "FAILED")]
    [InlineData(UploadStatusConstants.Returned, "RETURNED")]
    public void GetEnglishName_ValidStatus_ReturnsCorrectName(int status, string expectedName)
    {
        Assert.Equal(expectedName, UploadStatusConstants.GetEnglishName(status));
    }

    [Theory]
    [InlineData(0, "UNKNOWN")]
    [InlineData(6, "UNKNOWN")]
    [InlineData(-1, "UNKNOWN")]
    public void GetEnglishName_InvalidStatus_ReturnsUnknown(int status, string expectedName)
    {
        Assert.Equal(expectedName, UploadStatusConstants.GetEnglishName(status));
    }
}
