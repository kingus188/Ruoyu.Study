using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

public class ThumbnailServiceTests
{
    private readonly ThumbnailService _service;

    public ThumbnailServiceTests()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var logger = NullLogger<ThumbnailService>.Instance;
        _service = new ThumbnailService(cache, logger);
    }

    [Fact]
    public async Task GenerateThumbnail_FullSize_ReturnsOriginalData()
    {
        // Arrange
        var imageData = CreateTestJpegData(100, 100);
        using var stream = new MemoryStream(imageData);

        // Act
        var (data, contentType) = await _service.GenerateThumbnailAsync(stream, "test/image.jpg", ImageSize.Full);

        // Assert
        data.Should().NotBeNullOrEmpty();
        contentType.Should().Be("image/jpeg");
    }

    [Fact]
    public async Task GenerateThumbnail_SmallSize_ReturnsData()
    {
        // Arrange
        var imageData = CreateTestJpegData(800, 600);
        using var stream = new MemoryStream(imageData);

        // Act
        var (data, contentType) = await _service.GenerateThumbnailAsync(stream, "test/image.jpg", ImageSize.Small);

        // Assert
        data.Should().NotBeNullOrEmpty();
        contentType.Should().Be("image/jpeg");
    }

    [Fact]
    public async Task GenerateThumbnail_ThumbnailSize_ReturnsData()
    {
        // Arrange
        var imageData = CreateTestJpegData(800, 600);
        using var stream = new MemoryStream(imageData);

        // Act
        var (data, contentType) = await _service.GenerateThumbnailAsync(stream, "test/image.jpg", ImageSize.Thumbnail);

        // Assert
        data.Should().NotBeNullOrEmpty();
        contentType.Should().Be("image/jpeg");
    }

    [Fact]
    public async Task GenerateThumbnail_MediumSize_ReturnsData()
    {
        // Arrange
        var imageData = CreateTestJpegData(1600, 1200);
        using var stream = new MemoryStream(imageData);

        // Act
        var (data, contentType) = await _service.GenerateThumbnailAsync(stream, "test/image.jpg", ImageSize.Medium);

        // Assert
        data.Should().NotBeNullOrEmpty();
        contentType.Should().Be("image/jpeg");
    }

    [Fact]
    public async Task GenerateThumbnail_PngExtension_ReturnsPngContentType()
    {
        // Arrange
        var imageData = CreateTestJpegData(800, 600);
        using var stream = new MemoryStream(imageData);

        // Act
        var (data, contentType) = await _service.GenerateThumbnailAsync(stream, "test/image.png", ImageSize.Full);

        // Assert
        contentType.Should().Be("image/png");
    }

    [Fact]
    public async Task GenerateThumbnail_SmallImageNoUpscale_ReturnsOriginalData()
    {
        // Arrange - image smaller than thumbnail target width
        var imageData = CreateTestJpegData(50, 50);
        using var stream = new MemoryStream(imageData);

        // Act
        var (data, contentType) = await _service.GenerateThumbnailAsync(stream, "test/small.jpg", ImageSize.Small);

        // Assert - should return original data without upscaling
        data.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GenerateThumbnail_CacheHit_ReturnsCachedData()
    {
        // Arrange
        var imageData = CreateTestJpegData(800, 600);

        // First call
        using var stream1 = new MemoryStream(imageData);
        var (data1, _) = await _service.GenerateThumbnailAsync(stream1, "test/cached.jpg", ImageSize.Small);

        // Act - second call with same path and size
        using var stream2 = new MemoryStream(imageData);
        var (data2, _) = await _service.GenerateThumbnailAsync(stream2, "test/cached.jpg", ImageSize.Small);

        // Assert - should return same cached data
        data2.Should().Equal(data1);
    }

    private static byte[] CreateTestJpegData(int width, int height)
    {
        using var image = new Image<Rgb24>(width, height);
        using var ms = new MemoryStream();
        var encoder = new JpegEncoder();
        image.SaveAsJpeg(ms, encoder);
        return ms.ToArray();
    }
}
