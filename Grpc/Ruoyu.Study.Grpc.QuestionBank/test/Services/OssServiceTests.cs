using System.IO;
using Moq;
using Ruoyu.Study.QuestionBank.Database.Oss;
using Ruoyu.Study.QuestionBank.Domain.Services;
using Xunit;

namespace QuestionBank.Test.Services;

public class OssQuestionServiceTests
{
    private readonly Mock<IOssService> _mockOssService;
    private readonly OssQuestionService _ossQuestionService;

    public OssQuestionServiceTests()
    {
        _mockOssService = new Mock<IOssService>();
        _ossQuestionService = new OssQuestionService(_mockOssService.Object);
    }

    [Fact]
    public async Task UploadPictureAsync_CallsOssService_UploadsToQuestionsBucket()
    {
        // Arrange
        var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var expectedPath = "questions/2024/01/01/abc/test.jpg";
        _mockOssService
            .Setup(x => x.UploadAsync(stream, "test.jpg", "image/jpeg", OssBucket.Questions))
            .ReturnsAsync(expectedPath);

        // Act
        var result = await _ossQuestionService.UploadPictureAsync(stream, "test.jpg", "image/jpeg");

        // Assert
        Assert.Equal(expectedPath, result);
        _mockOssService.Verify(x => x.UploadAsync(stream, "test.jpg", "image/jpeg", OssBucket.Questions), Times.Once);
    }

    [Fact]
    public async Task UploadPicturesAsync_CallsOssService_UploadsToQuestionsBucket()
    {
        // Arrange
        var pictures = new List<(Stream, string, string)>
        {
            (new MemoryStream(new byte[] { 1 }), "p1.jpg", "image/jpeg"),
            (new MemoryStream(new byte[] { 2 }), "p2.jpg", "image/jpeg")
        };
        var expectedPaths = new List<string> { "path1", "path2" };
        _mockOssService
            .Setup(x => x.UploadManyAsync(It.IsAny<IEnumerable<(Stream, string, string)>>(), OssBucket.Questions))
            .ReturnsAsync(expectedPaths);

        // Act
        var result = await _ossQuestionService.UploadPicturesAsync(pictures);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal("path1", result[0]);
        Assert.Equal("path2", result[1]);
    }

    [Fact]
    public async Task DownloadPictureAsync_CallsOssService()
    {
        // Arrange
        var expectedStream = new MemoryStream(new byte[] { 1, 2, 3 });
        _mockOssService.Setup(x => x.DownloadAsync("some/path")).ReturnsAsync(expectedStream);

        // Act
        var result = await _ossQuestionService.DownloadPictureAsync("some/path");

        // Assert
        Assert.Same(expectedStream, result);
    }

    [Fact]
    public async Task DownloadPicturesAsync_CallsOssService()
    {
        // Arrange
        var paths = new[] { "path1", "path2" };
        var streams = new List<Stream> { new MemoryStream(), new MemoryStream() };
        _mockOssService.Setup(x => x.DownloadManyAsync(paths)).ReturnsAsync(streams);

        // Act
        var result = await _ossQuestionService.DownloadPicturesAsync(paths);

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task DeletePictureAsync_CallsOssService()
    {
        // Arrange
        _mockOssService.Setup(x => x.DeleteAsync("path/to/delete")).ReturnsAsync(true);

        // Act
        var result = await _ossQuestionService.DeletePictureAsync("path/to/delete");

        // Assert
        Assert.True(result);
        _mockOssService.Verify(x => x.DeleteAsync("path/to/delete"), Times.Once);
    }

    [Fact]
    public async Task DeletePicturesAsync_CallsOssService()
    {
        // Arrange
        var paths = new[] { "p1", "p2", "p3" };
        _mockOssService.Setup(x => x.DeleteManyAsync(paths)).ReturnsAsync(3);

        // Act
        var result = await _ossQuestionService.DeletePicturesAsync(paths);

        // Assert
        Assert.Equal(3, result);
    }

    [Fact]
    public void GetPictureUrl_CallsOssService()
    {
        // Arrange
        _mockOssService.Setup(x => x.GetPresignedUrl("path", 3600)).Returns("http://signed-url");

        // Act
        var result = _ossQuestionService.GetPictureUrl("path");

        // Assert
        Assert.Equal("http://signed-url", result);
    }

    [Fact]
    public void GetPictureUrls_CallsOssService()
    {
        // Arrange
        var paths = new[] { "p1", "p2" };
        var urls = new List<string> { "url1", "url2" };
        _mockOssService.Setup(x => x.GetPresignedUrls(paths, 3600)).Returns(urls);

        // Act
        var result = _ossQuestionService.GetPictureUrls(paths);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal("url1", result[0]);
        Assert.Equal("url2", result[1]);
    }
}

public class OssMistakeServiceTests
{
    private readonly Mock<IOssService> _mockOssService;
    private readonly OssMistakeService _ossMistakeService;

    public OssMistakeServiceTests()
    {
        _mockOssService = new Mock<IOssService>();
        _ossMistakeService = new OssMistakeService(_mockOssService.Object);
    }

    [Fact]
    public async Task UploadImageAsync_UploadsToMistakesBucket()
    {
        // Arrange
        var stream = new MemoryStream(new byte[] { 1 });
        _mockOssService.Setup(x => x.UploadAsync(stream, "img.jpg", "image/jpeg", OssBucket.Mistakes))
            .ReturnsAsync("mistakes/path/img.jpg");

        // Act
        var result = await _ossMistakeService.UploadImageAsync(stream, "img.jpg", "image/jpeg");

        // Assert
        Assert.Equal("mistakes/path/img.jpg", result);
        _mockOssService.Verify(x => x.UploadAsync(stream, "img.jpg", "image/jpeg", OssBucket.Mistakes), Times.Once);
    }

    [Fact]
    public async Task UploadThumbAsync_UploadsToThumbsBucket()
    {
        // Arrange
        var stream = new MemoryStream(new byte[] { 1 });
        _mockOssService.Setup(x => x.UploadAsync(stream, "thumb.jpg", "image/jpeg", OssBucket.Thumbs))
            .ReturnsAsync("thumbs/path/thumb.jpg");

        // Act
        var result = await _ossMistakeService.UploadThumbAsync(stream, "thumb.jpg", "image/jpeg");

        // Assert
        Assert.Equal("thumbs/path/thumb.jpg", result);
        _mockOssService.Verify(x => x.UploadAsync(stream, "thumb.jpg", "image/jpeg", OssBucket.Thumbs), Times.Once);
    }

    [Fact]
    public async Task UploadImagesAsync_Batch_UploadsToMistakesBucket()
    {
        // Arrange
        var images = new List<(Stream, string, string)>
        {
            (new MemoryStream(new byte[] { 1 }), "m1.jpg", "image/jpeg"),
            (new MemoryStream(new byte[] { 2 }), "m2.jpg", "image/jpeg")
        };
        var expected = new List<string> { "mistakes/m1.jpg", "mistakes/m2.jpg" };
        _mockOssService.Setup(x => x.UploadManyAsync(images, OssBucket.Mistakes)).ReturnsAsync(expected);

        // Act
        var result = await _ossMistakeService.UploadImagesAsync(images);

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task UploadThumbsAsync_Batch_UploadsToThumbsBucket()
    {
        // Arrange
        var thumbs = new List<(Stream, string, string)>
        {
            (new MemoryStream(new byte[] { 1 }), "t1.jpg", "image/jpeg")
        };
        var expected = new List<string> { "thumbs/t1.jpg" };
        _mockOssService.Setup(x => x.UploadManyAsync(thumbs, OssBucket.Thumbs)).ReturnsAsync(expected);

        // Act
        var result = await _ossMistakeService.UploadThumbsAsync(thumbs);

        // Assert
        Assert.Single(result);
    }

    [Fact]
    public async Task GetImageUrls_CallsOssService()
    {
        // Arrange
        var paths = new[] { "img1", "img2" };
        var urls = new List<string> { "http://img1", "http://img2" };
        _mockOssService.Setup(x => x.GetPresignedUrls(paths, 3600)).Returns(urls);

        // Act
        var result = _ossMistakeService.GetImageUrls(paths);

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task DeleteImagesAsync_CallsOssService()
    {
        // Arrange
        var paths = new[] { "img1", "img2", "img3" };
        _mockOssService.Setup(x => x.DeleteManyAsync(paths)).ReturnsAsync(3);

        // Act
        var result = await _ossMistakeService.DeleteImagesAsync(paths);

        // Assert
        Assert.Equal(3, result);
    }
}
