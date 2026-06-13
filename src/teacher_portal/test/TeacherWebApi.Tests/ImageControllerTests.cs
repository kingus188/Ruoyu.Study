using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Moq;
using Ruoyu.Study.Common.Oss;
using TeacherWebApi.Controllers;
using TeacherWebApi.Services;
using Xunit;

namespace TeacherWebApi.Tests;

public class ImageControllerTests : TestBase
{
    private readonly ImageController _controller;
    private readonly Mock<IOssService> _mockOssService;
    private readonly Mock<ThumbnailService> _mockThumbnailService;
    private readonly Mock<ILogger<ImageController>> _mockLogger;

    public ImageControllerTests()
    {
        _mockOssService = new Mock<IOssService>();
        _mockLogger = new Mock<ILogger<ImageController>>();

        var mockCache = new Mock<IMemoryCache>();
        var mockThumbnailLogger = new Mock<ILogger<ThumbnailService>>();
        _mockThumbnailService = new Mock<ThumbnailService>(mockCache.Object, mockThumbnailLogger.Object)
        {
            CallBase = false
        };

        _controller = new ImageController(
            _mockOssService.Object,
            _mockThumbnailService.Object,
            _mockLogger.Object
        );
        SetupControllerContext();
    }

    private void SetupControllerContext()
    {
        var httpContext = new DefaultHttpContext();
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    private void SetupQueryParams(Dictionary<string, string> queryParams)
    {
        var httpContext = _controller.ControllerContext.HttpContext;
        var queryCollection = new QueryCollection(
            queryParams.ToDictionary(k => k.Key, v => new StringValues(v.Value))
        );
        httpContext.Request.Query = queryCollection;
    }

    [Fact]
    public async Task GetImage_WithMissingPath_ShouldReturnBadRequest()
    {
        // Arrange - no path query param
        SetupQueryParams(new Dictionary<string, string>());

        // Act
        var result = await _controller.GetImage(CancellationToken.None) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task GetImage_WithIllegalPath_ShouldReturnBadRequest()
    {
        // Arrange - path containing ".."
        SetupQueryParams(new Dictionary<string, string> { { "path", "uploads/../secret/image.jpg" } });

        // Act
        var result = await _controller.GetImage(CancellationToken.None) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task GetImage_WithNonExistentObject_ShouldReturnNotFound()
    {
        // Arrange
        SetupQueryParams(new Dictionary<string, string> { { "path", "uploads/image.jpg" } });
        _mockOssService
            .Setup(s => s.ObjectExistsAsync("uploads/image.jpg"))
            .ReturnsAsync(false);

        // Act
        var result = await _controller.GetImage(CancellationToken.None) as NotFoundResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task GetImage_WithFullSize_ShouldReturnFileStream()
    {
        // Arrange
        SetupQueryParams(new Dictionary<string, string> { { "path", "uploads/image.jpg" } });

        _mockOssService
            .Setup(s => s.ObjectExistsAsync("uploads/image.jpg"))
            .ReturnsAsync(true);

        var imageData = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }; // JPEG header bytes
        var stream = new MemoryStream(imageData);
        _mockOssService
            .Setup(s => s.DownloadAsync("uploads/image.jpg"))
            .ReturnsAsync(stream);

        // Act
        var result = await _controller.GetImage(CancellationToken.None) as FileStreamResult;

        // Assert
        result.Should().NotBeNull();
        result.ContentType.Should().Be("image/jpeg");
    }

    [Fact]
    public async Task GetImage_WithThumbnailSize_ShouldReturnThumbnail()
    {
        // Arrange
        SetupQueryParams(new Dictionary<string, string>
        {
            { "path", "uploads/image.jpg" },
            { "size", "small" }
        });

        _mockOssService
            .Setup(s => s.ObjectExistsAsync("uploads/image.jpg"))
            .ReturnsAsync(true);

        var imageData = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x00, 0x10 };
        var stream = new MemoryStream(imageData);
        _mockOssService
            .Setup(s => s.DownloadAsync("uploads/image.jpg"))
            .ReturnsAsync(stream);

        var thumbnailData = new byte[] { 0x01, 0x02, 0x03 };
        _mockThumbnailService
            .Setup(s => s.GenerateThumbnailAsync(
                It.IsAny<Stream>(),
                "uploads/image.jpg",
                ImageSize.Small))
            .ReturnsAsync((thumbnailData, "image/jpeg"));

        // Act
        var result = await _controller.GetImage(CancellationToken.None) as FileContentResult;

        // Assert
        result.Should().NotBeNull();
        result.ContentType.Should().Be("image/jpeg");
        result.FileContents.Should().Equal(thumbnailData);

        _mockThumbnailService.Verify(
            s => s.GenerateThumbnailAsync(
                It.IsAny<Stream>(),
                "uploads/image.jpg",
                ImageSize.Small),
            Times.Once);
    }
}
