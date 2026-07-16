using Ruoyu.Study.Common.Constants;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public class OssPathPrefixConstantsTests
{
    [Fact]
    public void Uploads_ShouldBeUploadsSlash()
    {
        Assert.Equal("uploads/", OssPathPrefixConstants.Uploads);
    }

    [Fact]
    public void Mistakes_ShouldBeMistakesSlash()
    {
        Assert.Equal("mistakes/", OssPathPrefixConstants.Mistakes);
    }

    [Fact]
    public void Homework_ShouldBeHomeworkSlash()
    {
        Assert.Equal("homework/", OssPathPrefixConstants.Homework);
    }

    [Fact]
    public void All_ShouldContain3Prefixes()
    {
        Assert.Equal(3, OssPathPrefixConstants.All.Count);
    }

    [Fact]
    public void All_ShouldBeInLifecycleOrder_UploadsMistakesHomework()
    {
        Assert.Equal(new[] { "uploads/", "mistakes/", "homework/" }, OssPathPrefixConstants.All);
    }

    [Theory]
    [InlineData(OssPathPrefixConstants.Uploads)]
    [InlineData(OssPathPrefixConstants.Mistakes)]
    [InlineData(OssPathPrefixConstants.Homework)]
    public void AllPrefixes_ShouldEndWithSlash(string prefix)
    {
        Assert.EndsWith("/", prefix);
    }

    [Fact]
    public void All_ShouldContainAllKnownPrefixConstants()
    {
        Assert.Contains(OssPathPrefixConstants.Uploads, OssPathPrefixConstants.All);
        Assert.Contains(OssPathPrefixConstants.Mistakes, OssPathPrefixConstants.All);
        Assert.Contains(OssPathPrefixConstants.Homework, OssPathPrefixConstants.All);
    }

    [Fact]
    public void All_ShouldBeReadOnly()
    {
        Assert.IsAssignableFrom<IReadOnlyList<string>>(OssPathPrefixConstants.All);
    }
}
