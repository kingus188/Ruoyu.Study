using ImageMagick;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.Common.Oss;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Ruoyu.Study.TestFixtures;

namespace Ruoyu.Study.Common.Tests;

public class ThumbnailHelperTests
{
    public static System.Collections.Generic.IEnumerable<object[]> MalformedBigTiff() => BigTiffFixture.Malformed();
    public static System.Collections.Generic.IEnumerable<object[]> Pictures() => BigTiffFixture.Pictures();

    [Theory]
    [MemberData(nameof(MalformedBigTiff))]
    public async Task MalformedBigTiff_RejectsBeforeUploadAndFallsBackToOriginal(byte[] bytes)
    {
        var oss = new Mock<IOssService>(MockBehavior.Strict);
        oss.Setup(x => x.ObjectExistsAsync("uploads/photo_small.jpg")).ReturnsAsync(false);
        oss.Setup(x => x.DownloadAsync("uploads/photo.jpg")).ReturnsAsync(() => new MemoryStream(bytes));
        oss.Setup(x => x.GetPresignedUrlAsync("uploads/photo.jpg", 3600)).ReturnsAsync("original-url");
        using var stream = new MemoryStream(bytes);
        await Assert.ThrowsAsync<InvalidDataException>(() => ThumbnailHelper.GenerateThumbnailAsync(stream, "uploads/photo.jpg", "small", oss.Object));
        var (url, expiry) = await ThumbnailHelper.GetOrGenerateThumbnailAsync("uploads/photo.jpg", "small", oss.Object);
        Assert.Equal("original-url", url);
        Assert.Equal(3600, expiry);
        oss.Verify(x => x.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<OssBucket>(), It.IsAny<string?>()), Times.Never);
    }

    [Theory]
    [MemberData(nameof(Pictures))]
    public async Task SupportedPictures_ProduceCompatibleJpegThumbnail(byte[] bytes)
    {
        using var expected = RasterFixture.Read(bytes);
        expected.FilterType = FilterType.Catrom;
        expected.Resize(400, 400);
        expected.Quality = expected.Format == MagickFormat.Jpeg ? expected.Quality : 75;
        using var jpeg = new MemoryStream();
        await expected.WriteAsync(jpeg, MagickFormat.Jpeg);
        byte[]? uploaded = null;
        var oss = new Mock<IOssService>();
        oss.Setup(x => x.UploadAsync(It.IsAny<Stream>(), "photo_small.jpg", "image/jpeg", OssBucket.Uploads, It.IsAny<string?>()))
            .Returns(async (Stream stream, string file, string type, OssBucket bucket, string? folder) =>
            {
                using var copy = new MemoryStream();
                await stream.CopyToAsync(copy);
                uploaded = copy.ToArray();
                return "uploads/photo_small.jpg";
            });
        using var input = new MemoryStream(bytes);
        Assert.Equal("uploads/photo_small.jpg", await ThumbnailHelper.GenerateThumbnailAsync(input, "uploads/photo.jpg", "small", oss.Object));
        RasterFixture.AssertJpeg(uploaded!, jpeg.ToArray());
    }

    #region GetThumbnailPath

    [Fact]
    public void GetThumbnailPath_WithDirectory_ReturnsCorrectPath()
    {
        var result = ThumbnailHelper.GetThumbnailPath("uploads/2025/06/14/abc/image.jpg", "small");
        Assert.Equal("uploads/2025/06/14/abc/image_small.jpg", result);
    }

    [Fact]
    public void GetThumbnailPath_WithoutDirectory_ReturnsFileNameOnly()
    {
        var result = ThumbnailHelper.GetThumbnailPath("image.png", "thumbnail");
        Assert.Equal("image_thumbnail.jpg", result);
    }

    [Fact]
    public void GetThumbnailPath_DifferentExtensions_AlwaysReturnsJpg()
    {
        var result = ThumbnailHelper.GetThumbnailPath("uploads/photo.png", "medium");
        Assert.Equal("uploads/photo_medium.jpg", result);
    }

    [Fact]
    public void GetThumbnailPath_JpegExtension_ReturnsJpg()
    {
        var result = ThumbnailHelper.GetThumbnailPath("uploads/photo.jpeg", "small");
        Assert.Equal("uploads/photo_small.jpg", result);
    }

    [Fact]
    public void GetThumbnailPath_DeepNestedPath_ReturnsCorrectPath()
    {
        var result = ThumbnailHelper.GetThumbnailPath("a/b/c/d/e/file.webp", "thumbnail");
        Assert.Equal("a/b/c/d/e/file_thumbnail.jpg", result);
    }

    [Fact]
    public void GetThumbnailPath_AllSizes_ReturnCorrectSuffix()
    {
        var objectPath = "uploads/test/photo.jpg";
        foreach (var size in ThumbnailHelper.SizeMap.Keys)
        {
            var result = ThumbnailHelper.GetThumbnailPath(objectPath, size);
            Assert.Equal($"uploads/test/photo_{size}.jpg", result);
        }
    }

    #endregion

    #region GetAllThumbnailPaths

    [Fact]
    public void GetAllThumbnailPaths_ReturnsAllThreeSizes()
    {
        var result = ThumbnailHelper.GetAllThumbnailPaths("uploads/photo.jpg");

        Assert.Equal(3, result.Count);
        Assert.Contains("uploads/photo_thumbnail.jpg", result);
        Assert.Contains("uploads/photo_small.jpg", result);
        Assert.Contains("uploads/photo_medium.jpg", result);
    }

    [Fact]
    public void GetAllThumbnailPaths_MatchesIndividualCalls()
    {
        var objectPath = "uploads/2025/test.png";
        var allPaths = ThumbnailHelper.GetAllThumbnailPaths(objectPath);

        foreach (var size in ThumbnailHelper.SizeMap.Keys)
        {
            var expected = ThumbnailHelper.GetThumbnailPath(objectPath, size);
            Assert.Contains(expected, allPaths);
        }
    }

    #endregion

    #region IsThumbnailPath

    [Theory]
    [InlineData("uploads/photo_thumbnail.jpg")]
    [InlineData("uploads/photo_small.jpg")]
    [InlineData("uploads/photo_medium.jpg")]
    [InlineData("photo_thumbnail.jpg")]
    [InlineData("a/b/c/d_thumbnail.jpg")]
    public void IsThumbnailPath_ValidThumbnailPaths_ReturnsTrue(string path)
    {
        Assert.True(ThumbnailHelper.IsThumbnailPath(path));
    }

    [Theory]
    [InlineData("uploads/photo.jpg")]
    [InlineData("uploads/photo.png")]
    [InlineData("uploads/photo_thumbnail.png")]
    [InlineData("uploads/photo_small.jpeg")]
    [InlineData("uploads/photo_large.jpg")]
    [InlineData("uploads/photo_200.jpg")]
    [InlineData("")]
    public void IsThumbnailPath_InvalidPaths_ReturnsFalse(string path)
    {
        Assert.False(ThumbnailHelper.IsThumbnailPath(path));
    }

    [Fact]
    public void IsThumbnailPath_CaseInsensitive_ReturnsTrue()
    {
        Assert.True(ThumbnailHelper.IsThumbnailPath("uploads/photo_SMALL.JPG"));
        Assert.True(ThumbnailHelper.IsThumbnailPath("uploads/photo_Thumbnail.jpg"));
    }

    #endregion

    #region SizeMap

    [Fact]
    public void SizeMap_ContainsExpectedKeys()
    {
        Assert.Equal(3, ThumbnailHelper.SizeMap.Count);
        Assert.True(ThumbnailHelper.SizeMap.ContainsKey("thumbnail"));
        Assert.True(ThumbnailHelper.SizeMap.ContainsKey("small"));
        Assert.True(ThumbnailHelper.SizeMap.ContainsKey("medium"));
    }

    [Fact]
    public void SizeMap_ContainsExpectedValues()
    {
        Assert.Equal(200, ThumbnailHelper.SizeMap["thumbnail"]);
        Assert.Equal(400, ThumbnailHelper.SizeMap["small"]);
        Assert.Equal(800, ThumbnailHelper.SizeMap["medium"]);
    }

    #endregion

    #region GenerateThumbnailAsync

    [Fact]
    public async Task GenerateThumbnailAsync_WithValidImage_CallsUploadAsyncWithCorrectParams()
    {
        // Arrange: create a small test image using raw pixels
        using var image = RasterFixture.Create(100, 100);
        using var originalStream = new MemoryStream();
        await image.WriteAsync(originalStream, MagickFormat.Jpeg);
        originalStream.Position = 0;

        var mockOss = new Mock<IOssService>();
        mockOss
            .Setup(s => s.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("some-result");

        var objectPath = "uploads/2025/06/test/image.jpg";

        // Act
        var result = await ThumbnailHelper.GenerateThumbnailAsync(originalStream, objectPath, "small", mockOss.Object);

        // Assert
        Assert.Equal("uploads/2025/06/test/image_small.jpg", result);

        mockOss.Verify(s => s.UploadAsync(
            It.IsAny<Stream>(),
            "image_small.jpg",
            "image/jpeg",
            OssBucket.Uploads,
            "2025/06/test"), Times.Once);
    }

    [Fact]
    public async Task GenerateThumbnailAsync_WithMistakesPath_UsesMistakesBucket()
    {
        using var image = RasterFixture.Create(100, 100);
        using var originalStream = new MemoryStream();
        await image.WriteAsync(originalStream, MagickFormat.Jpeg);
        originalStream.Position = 0;

        var mockOss = new Mock<IOssService>();
        mockOss
            .Setup(s => s.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("some-result");

        var objectPath = "mistakes/2025/error.jpg";

        var result = await ThumbnailHelper.GenerateThumbnailAsync(originalStream, objectPath, "thumbnail", mockOss.Object);

        Assert.Equal("mistakes/2025/error_thumbnail.jpg", result);
        mockOss.Verify(s => s.UploadAsync(
            It.IsAny<Stream>(),
            "error_thumbnail.jpg",
            "image/jpeg",
            OssBucket.Mistakes,
            "2025"), Times.Once);
    }

    #endregion

    #region GetOrGenerateThumbnailAsync

    [Fact]
    public async Task GetOrGenerateThumbnailAsync_CacheHit_ReturnsCachedUrl()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(s => s.ObjectExistsAsync("uploads/photo_small.jpg")).ReturnsAsync(true);
        mockOss.Setup(s => s.GetPresignedUrlAsync("uploads/photo_small.jpg", 3600)).ReturnsAsync("https://cdn.example.com/photo_small.jpg");

        var (url, expirySeconds) = await ThumbnailHelper.GetOrGenerateThumbnailAsync(
            "uploads/photo.jpg", "small", mockOss.Object);

        Assert.Equal("https://cdn.example.com/photo_small.jpg", url);
        Assert.Equal(3600, expirySeconds);

        // Should NOT download or upload when cache hit
        mockOss.Verify(s => s.DownloadAsync(It.IsAny<string>()), Times.Never);
        mockOss.Verify(s => s.UploadAsync(
            It.IsAny<Stream>(),
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<OssBucket>(),
            It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task GetOrGenerateThumbnailAsync_CacheMiss_GeneratesAndReturnsUrl()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(s => s.ObjectExistsAsync("uploads/photo_small.jpg")).ReturnsAsync(false);

        // DownloadAsync returns a valid JPEG stream
        using var testImage = RasterFixture.Create(100, 100);
        using var testStream = new MemoryStream();
        await testImage.WriteAsync(testStream, MagickFormat.Jpeg);
        testStream.Position = 0;
        mockOss.Setup(s => s.DownloadAsync("uploads/photo.jpg")).ReturnsAsync(testStream);

        mockOss
            .Setup(s => s.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OssBucket>(),
                It.IsAny<string?>()))
            .ReturnsAsync("uploaded");

        mockOss.Setup(s => s.GetPresignedUrlAsync("uploads/photo_small.jpg", 3600)).ReturnsAsync("https://cdn.example.com/photo_small.jpg");

        var (url, expirySeconds) = await ThumbnailHelper.GetOrGenerateThumbnailAsync(
            "uploads/photo.jpg", "small", mockOss.Object);

        Assert.Equal("https://cdn.example.com/photo_small.jpg", url);

        mockOss.Verify(s => s.DownloadAsync("uploads/photo.jpg"), Times.Once);
        mockOss.Verify(s => s.UploadAsync(
            It.IsAny<Stream>(),
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<OssBucket>(),
            It.IsAny<string?>()), Times.Once);
        mockOss.Verify(s => s.GetPresignedUrlAsync("uploads/photo_small.jpg", 3600), Times.Once);
    }

    [Fact]
    public async Task GetOrGenerateThumbnailAsync_ConcurrentCacheMiss_GeneratesOnce()
    {
        using var testImage = RasterFixture.Create(100, 100);
        using var imageBytes = new MemoryStream();
        await testImage.WriteAsync(imageBytes, MagickFormat.Jpeg);
        var bytes = imageBytes.ToArray();
        var uploads = 0;
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(s => s.ObjectExistsAsync("uploads/photo_small.jpg"))
            .ReturnsAsync(() => Volatile.Read(ref uploads) > 0);
        mockOss.Setup(s => s.DownloadAsync("uploads/photo.jpg"))
            .ReturnsAsync(() => new MemoryStream(bytes, writable: false));
        mockOss.Setup(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<OssBucket>(), It.IsAny<string?>()))
            .ReturnsAsync(() =>
            {
                Interlocked.Increment(ref uploads);
                return "uploads/photo_small.jpg";
            });
        mockOss.Setup(s => s.GetPresignedUrlAsync("uploads/photo_small.jpg", 3600))
            .ReturnsAsync("https://cdn.example.com/photo_small.jpg");

        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ =>
            ThumbnailHelper.GetOrGenerateThumbnailAsync("uploads/photo.jpg", "small", mockOss.Object)));

        Assert.All(results, result => Assert.Equal("https://cdn.example.com/photo_small.jpg", result.url));
        mockOss.Verify(s => s.DownloadAsync("uploads/photo.jpg"), Times.Once);
        mockOss.Verify(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<OssBucket>(), It.IsAny<string?>()), Times.Once);
    }

    [Fact]
    public async Task GetOrGenerateThumbnailAsync_GenerationFails_FallsBackToOriginal()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(s => s.ObjectExistsAsync("uploads/photo_small.jpg")).ReturnsAsync(false);
        mockOss.Setup(s => s.DownloadAsync("uploads/photo.jpg")).ThrowsAsync(new Exception("download failed"));
        mockOss.Setup(s => s.GetPresignedUrlAsync("uploads/photo.jpg", 3600)).ReturnsAsync("https://cdn.example.com/photo.jpg");

        var mockLogger = new Mock<ILogger>();

        var (url, expirySeconds) = await ThumbnailHelper.GetOrGenerateThumbnailAsync(
            "uploads/photo.jpg", "small", mockOss.Object, logger: mockLogger.Object);

        Assert.Equal("https://cdn.example.com/photo.jpg", url);

        // Should call GetPresignedUrlAsync for the original path (fallback)
        mockOss.Verify(s => s.GetPresignedUrlAsync("uploads/photo.jpg", 3600), Times.Once);
    }

    [Fact]
    public async Task GetOrGenerateThumbnailAsync_CustomExpiry_PassesThrough()
    {
        var mockOss = new Mock<IOssService>();
        mockOss.Setup(s => s.ObjectExistsAsync("uploads/photo_medium.jpg")).ReturnsAsync(true);
        mockOss.Setup(s => s.GetPresignedUrlAsync("uploads/photo_medium.jpg", 7200)).ReturnsAsync("https://cdn.example.com/photo_medium.jpg");

        var (url, expirySeconds) = await ThumbnailHelper.GetOrGenerateThumbnailAsync(
            "uploads/photo.jpg", "medium", mockOss.Object, expirySeconds: 7200);

        Assert.Equal("https://cdn.example.com/photo_medium.jpg", url);
        Assert.Equal(7200, expirySeconds);
    }

    #endregion
}
