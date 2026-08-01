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

        Assert.Equal("localhost:8333", options.InternalEndpoint);
        Assert.False(options.InternalSecure);
        Assert.Equal("seaweedfs_admin", options.AccessKey);
        Assert.Equal("seaweedfs_admin", options.SecretKey);
        Assert.Equal("ruoyu-study", options.BucketName);
        Assert.Null(options.PublicBaseUrl);
    }

    [Fact]
    public void OssOptions_CustomValues_ShouldBeSettable()
    {
        var options = new OssOptions
        {
            InternalEndpoint = "custom-endpoint:9000",
            InternalSecure = true,
            AccessKey = "custom-access",
            SecretKey = "custom-secret",
            BucketName = "custom-bucket",
            PublicBaseUrl = "https://example.com/oss"
        };

        Assert.Equal("custom-endpoint:9000", options.InternalEndpoint);
        Assert.True(options.InternalSecure);
        Assert.Equal("custom-access", options.AccessKey);
        Assert.Equal("custom-secret", options.SecretKey);
        Assert.Equal("custom-bucket", options.BucketName);
        Assert.Equal("https://example.com/oss", options.PublicBaseUrl);
    }

    [Fact]
    public void PresignedUrlPathPrefixer_AddPrefix_PreservesSignedPathAndQuery()
    {
        const string signedUrl =
            "https://ry.zhoufan.asia/ruoyu-study/uploads/a%20b.jpg?X-Amz-SignedHeaders=host&X-Amz-Signature=abc";

        var result = PresignedUrlPathPrefixer.AddPrefix(
            signedUrl,
            new Uri("https://ry.zhoufan.asia/oss"));

        Assert.Equal(
            "https://ry.zhoufan.asia/oss/ruoyu-study/uploads/a%20b.jpg?X-Amz-SignedHeaders=host&X-Amz-Signature=abc",
            result);
    }

    [Fact]
    public void PresignedUrlPathPrefixer_AddPrefix_RejectsAuthorityMismatch()
    {
        var action = () => PresignedUrlPathPrefixer.AddPrefix(
            "https://internal.example/ruoyu-study/uploads/a.jpg?signature=abc",
            new Uri("https://ry.zhoufan.asia/oss"));

        Assert.Throws<InvalidOperationException>(action);
    }

    [Fact]
    public async Task S3OssService_GetPresignedUrl_UsesPublicAuthorityAndPathPrefix()
    {
        var service = new S3OssService(new OssOptions
        {
            InternalEndpoint = "10.0.0.25:8333",
            InternalSecure = false,
            AccessKey = "test-access-key",
            SecretKey = "test-secret-key",
            BucketName = "ruoyu-study",
            PublicBaseUrl = "https://ry.zhoufan.asia/oss"
        });

        var result = await service.GetPresignedUrlAsync("uploads/a b.jpg", 600);
        var uri = new Uri(result);

        Assert.Equal("https", uri.Scheme);
        Assert.Equal("ry.zhoufan.asia", uri.Host);
        Assert.Equal("/oss/ruoyu-study/uploads/a%20b.jpg", uri.AbsolutePath);
        Assert.Contains("X-Amz-Signature=", uri.Query);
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
