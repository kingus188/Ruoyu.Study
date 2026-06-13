using Ruoyu.Study.Common.Oss;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public class OssServiceTests
{
    [Fact]
    public void OssBucket_ShouldHaveExpectedValues()
    {
        Assert.True(Enum.IsDefined(typeof(OssBucket), OssBucket.Mistakes));
        Assert.True(Enum.IsDefined(typeof(OssBucket), OssBucket.Uploads));
        Assert.True(Enum.IsDefined(typeof(OssBucket), OssBucket.Questions));
    }

    [Fact]
    public void OssOptions_DefaultValues_ShouldBeSet()
    {
        var options = new OssOptions();

        Assert.Equal("localhost:8333", options.Endpoint);
        Assert.Equal("seaweedfs_admin", options.AccessKey);
        Assert.Equal("seaweedfs_admin", options.SecretKey);
        Assert.Equal("ruoyu-study", options.BucketName);
        Assert.False(options.IsSecure);
    }

    [Fact]
    public void OssOptions_CustomValues_ShouldBeSettable()
    {
        var options = new OssOptions
        {
            Endpoint = "custom-endpoint:9000",
            AccessKey = "custom-access",
            SecretKey = "custom-secret",
            BucketName = "custom-bucket",
            IsSecure = true
        };

        Assert.Equal("custom-endpoint:9000", options.Endpoint);
        Assert.Equal("custom-access", options.AccessKey);
        Assert.Equal("custom-secret", options.SecretKey);
        Assert.Equal("custom-bucket", options.BucketName);
        Assert.True(options.IsSecure);
    }

    [Fact]
    public void IOssService_ShouldDefineAllRequiredMethods()
    {
        var interfaceType = typeof(IOssService);
        var methods = interfaceType.GetMethods().Select(m => m.Name).ToList();

        Assert.Contains("UploadAsync", methods);
        Assert.Contains("UploadManyAsync", methods);
        Assert.Contains("DownloadAsync", methods);
        Assert.Contains("DownloadManyAsync", methods);
        Assert.Contains("CopyObjectAsync", methods);
        Assert.Contains("ObjectExistsAsync", methods);
        Assert.Contains("DeleteAsync", methods);
        Assert.Contains("DeleteManyAsync", methods);
        Assert.Contains("GetPresignedUrlAsync", methods);
        Assert.Contains("GetPresignedUrlsAsync", methods);
        Assert.Contains("CheckConnectivityAsync", methods);
    }
}
