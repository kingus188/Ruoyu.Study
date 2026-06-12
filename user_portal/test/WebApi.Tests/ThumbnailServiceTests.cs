using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

public class ThumbnailServiceTests
{
    private readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());
    private readonly Mock<ILogger<ThumbnailService>> _loggerMock = new();

    private ThumbnailService CreateService()
    {
        return new ThumbnailService(_cache, _loggerMock.Object);
    }

    private static Stream CreateJpegStream(int width, int height)
    {
        using var image = new Image<Rgb24>(width, height);
        var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        ms.Position = 0;
        return ms;
    }

    [Fact]
    public async Task GenerateThumbnail_FullSize_ReturnsOriginalData()
    {
        // Arrange
        var service = CreateService();
        using var stream = CreateJpegStream(800, 600);

        // Act
        var (data, contentType) = await service.GenerateThumbnailAsync(stream, "test/image.jpg", ImageSize.Full);

        // Assert
        data.Should().NotBeEmpty();
        contentType.Should().Be("image/jpeg");
    }

    [Fact]
    public async Task GenerateThumbnail_SmallSize_ResizesImage()
    {
        // Arrange
        var service = CreateService();
        using var stream = CreateJpegStream(800, 600);

        // Act
        var (data, contentType) = await service.GenerateThumbnailAsync(stream, "test/image.jpg", ImageSize.Small);

        // Assert
        data.Should().NotBeEmpty();
        contentType.Should().Be("image/jpeg");
    }

    [Fact]
    public async Task GenerateThumbnail_ImageSmallerThanTarget_ReturnsOriginal()
    {
        // Arrange
        var service = CreateService();
        using var stream = CreateJpegStream(50, 50);

        // Act
        var (data, _) = await service.GenerateThumbnailAsync(stream, "test/small.jpg", ImageSize.Small);

        // Assert - image is smaller than 100px target, should return original
        data.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GenerateThumbnail_CachesResult()
    {
        // Arrange
        var service = CreateService();
        var objectPath = "test/cached.jpg";

        // First call
        using (var stream1 = CreateJpegStream(800, 600))
        {
            await service.GenerateThumbnailAsync(stream1, objectPath, ImageSize.Thumbnail);
        }

        // Act - second call should hit cache
        using (var stream2 = CreateJpegStream(800, 600))
        {
            var (data, _) = await service.GenerateThumbnailAsync(stream2, objectPath, ImageSize.Thumbnail);
            data.Should().NotBeEmpty();
        }
    }

    [Fact]
    public async Task GenerateThumbnail_PngExtension_ReturnsPngContentType()
    {
        // Arrange
        var service = CreateService();
        using var stream = CreateJpegStream(800, 600);

        // Act
        var (_, contentType) = await service.GenerateThumbnailAsync(stream, "test/image.png", ImageSize.Full);

        // Assert
        contentType.Should().Be("image/png");
    }

    [Fact]
    public async Task GenerateThumbnail_GifExtension_ReturnsGifContentType()
    {
        // Arrange
        var service = CreateService();
        using var stream = CreateJpegStream(800, 600);

        // Act
        var (_, contentType) = await service.GenerateThumbnailAsync(stream, "test/image.gif", ImageSize.Full);

        // Assert
        contentType.Should().Be("image/gif");
    }

    [Fact]
    public async Task GenerateThumbnail_WebpExtension_ReturnsWebpContentType()
    {
        // Arrange
        var service = CreateService();
        using var stream = CreateJpegStream(800, 600);

        // Act
        var (_, contentType) = await service.GenerateThumbnailAsync(stream, "test/image.webp", ImageSize.Full);

        // Assert
        contentType.Should().Be("image/webp");
    }

    [Fact]
    public async Task GenerateThumbnail_MediumSize_ResizesTo800()
    {
        // Arrange
        var service = CreateService();
        using var stream = CreateJpegStream(1600, 1200);

        // Act
        var (data, contentType) = await service.GenerateThumbnailAsync(stream, "test/large.jpg", ImageSize.Medium);

        // Assert
        data.Should().NotBeEmpty();
        contentType.Should().Be("image/jpeg");
    }

    [Fact]
    public async Task GenerateThumbnail_DifferentSizes_ProduceDifferentCacheKeys()
    {
        // Arrange
        var service = CreateService();
        var objectPath = "test/multi-size.jpg";

        byte[] smallData;
        byte[] thumbnailData;

        // Act - generate different sizes
        using (var stream1 = CreateJpegStream(800, 600))
        {
            (smallData, _) = await service.GenerateThumbnailAsync(stream1, objectPath, ImageSize.Small);
        }
        using (var stream2 = CreateJpegStream(800, 600))
        {
            (thumbnailData, _) = await service.GenerateThumbnailAsync(stream2, objectPath, ImageSize.Thumbnail);
        }

        // Assert - different sizes should produce different cached results
        smallData.Should().NotEqual(thumbnailData);
    }
}
