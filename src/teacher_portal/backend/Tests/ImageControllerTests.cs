using FluentAssertions;
using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Moq;
using Ruoyu.Study.Student.Contract.Protos;
using MistakeProto = Ruoyu.Study.Mistake.Contract.Protos;
using TeacherWebApi.Controllers;
using Xunit;

namespace TeacherWebApi.Tests;

public class ImageControllerTests : TestBase
{
    private readonly ImageController _controller;
    private readonly Mock<StudentLearningGrpcService.StudentLearningGrpcServiceClient> _mockStudentClient;
    private readonly Mock<MistakeProto.MistakeGrpcService.MistakeGrpcServiceClient> _mockMistakeClient;
    private readonly Mock<ILogger<ImageController>> _mockLogger;

    public ImageControllerTests()
    {
        _mockStudentClient = new Mock<StudentLearningGrpcService.StudentLearningGrpcServiceClient>();
        _mockMistakeClient = new Mock<MistakeProto.MistakeGrpcService.MistakeGrpcServiceClient>();
        _mockLogger = new Mock<ILogger<ImageController>>();

        _controller = new ImageController(
            _mockStudentClient.Object,
            _mockMistakeClient.Object,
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

    private static AsyncUnaryCall<T> CreateAsyncCall<T>(T response) where T : class
    {
        return new AsyncUnaryCall<T>(
            Task.FromResult(response),
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { });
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
    public async Task GetImage_WithUploadsPath_ShouldReturnRedirect()
    {
        // Arrange
        SetupQueryParams(new Dictionary<string, string> { { "path", "uploads/image.jpg" } });

        var presignedUrlResponse = new PresignedUrlResponse
        {
            Url = "https://oss.example.com/uploads/image.jpg?signature=abc"
        };

        _mockStudentClient
            .Setup(c => c.GetPresignedUrlAsync(
                It.IsAny<GetPresignedUrlRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(CreateAsyncCall(presignedUrlResponse));

        // Act
        var result = await _controller.GetImage(CancellationToken.None) as RedirectResult;

        // Assert
        result.Should().NotBeNull();
        result.Url.Should().Contain("oss.example.com");
    }

    [Fact]
    public async Task GetImage_WithMistakesPath_ShouldCallMistakeGrpc()
    {
        // Arrange
        SetupQueryParams(new Dictionary<string, string> { { "path", "mistakes/image.jpg" } });

        var presignedUrlResponse = new MistakeProto.PresignedUrlResponse
        {
            Url = "https://oss.example.com/mistakes/image.jpg?signature=abc"
        };

        _mockMistakeClient
            .Setup(c => c.GetPresignedUrlAsync(
                It.IsAny<MistakeProto.GetPresignedUrlRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(CreateAsyncCall(presignedUrlResponse));

        // Act
        var result = await _controller.GetImage(CancellationToken.None) as RedirectResult;

        // Assert
        result.Should().NotBeNull();
        result.Url.Should().Contain("mistakes");

        _mockMistakeClient.Verify(c => c.GetPresignedUrlAsync(
            It.IsAny<MistakeProto.GetPresignedUrlRequest>(),
            It.IsAny<Metadata>(),
            It.IsAny<DateTime?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetImage_WithGrpcNotFound_ShouldReturnNotFound()
    {
        // Arrange
        SetupQueryParams(new Dictionary<string, string> { { "path", "uploads/nonexistent.jpg" } });

        _mockStudentClient
            .Setup(c => c.GetPresignedUrlAsync(
                It.IsAny<GetPresignedUrlRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        // Act
        var result = await _controller.GetImage(CancellationToken.None) as NotFoundResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task GetImage_WithGrpcUnavailable_ShouldReturn502()
    {
        // Arrange
        SetupQueryParams(new Dictionary<string, string> { { "path", "uploads/image.jpg" } });

        _mockStudentClient
            .Setup(c => c.GetPresignedUrlAsync(
                It.IsAny<GetPresignedUrlRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var result = await _controller.GetImage(CancellationToken.None) as StatusCodeResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(502);
    }
}
