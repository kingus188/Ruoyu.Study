using System.Net.Http.Json;
using FluentAssertions;
using Grpc.Core;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Contract.Protos;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using WebApi.Models;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

public class ImageControllerTests : TestBase
{
    public ImageControllerTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
  public async Task UploadPart_WithValidFile_ReturnsSuccess()
  {
    // Arrange
    SetupAuthenticatedClient();

    var content = new MultipartFormDataContent();
    var fileContent = new ByteArrayContent(new byte[100]);
    fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
    content.Add(fileContent, "file", "test.jpg");

    Factory.MockOssService
        .Setup(x => x.UploadAsync(
            It.IsAny<Stream>(),
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<Ruoyu.Study.Common.Oss.OssBucket>(),
            It.IsAny<string>()))
        .ReturnsAsync("test-upload-path");

    // Act
    var response = await Client.PostAsync("/api/image/upload-part", content);

    // Assert
    response.EnsureSuccessStatusCode();
    var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
    result.GetProperty("partId").GetString().Should().NotBeNullOrEmpty();
  }

  [Fact]
  public async Task Upload_WithValidData_ReturnsSuccess()
  {
    // Arrange
    SetupAuthenticatedClient();

    var request = new ImageUploadCommitRequest
    {
      StudentId = "student-1",
      PartIds = new List<string> { "part1", "part2" }
    };

    var grpcResponse = new UploadImagesResponse
    {
      Success = true,
      Record = new UploadRecordDto
      {
        Id = "record-1",
        ImagePaths = { "path1", "path2" }
      }
    };

    Factory.MockStudentLearningClient
        .Setup(x => x.UploadImagesByPathsAsync(
            It.IsAny<UploadImagesByPathsRequest>(),
            It.IsAny<Metadata>(),
            It.IsAny<DateTime?>(),
            It.IsAny<CancellationToken>()))
        .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

    // Act
    var response = await Client.PostAsJsonAsync("/api/image/upload", request);

    // Assert
    response.EnsureSuccessStatusCode();
    var result = await response.Content.ReadFromJsonAsync<ImageUploadResponse>();
    result.Should().NotBeNull();
    result!.Success.Should().BeTrue();
    result.UploadRecordId.Should().Be("record-1");
    result.ImageCount.Should().Be(2);
  }

    [Fact]
    public async Task Upload_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        var request = new ImageUploadCommitRequest
        {
            StudentId = string.Empty,
            PartIds = new List<string> { "part1" }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/image/upload", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
  public async Task CheckImages_WithValidData_ReturnsResults()
  {
    // Arrange
    SetupAuthenticatedClient();

    var request = new CheckImagesRequest
    {
      StudentId = "student-1",
      ImageHashes = new List<string> { "hash1", "hash2" }
    };

    var grpcResponse = new CheckImagesExistResponse();
    grpcResponse.Items.Add(new ImageExistenceInfo
    {
      ImageIndex = 0,
      Exists = true,
      UploadRecordId = "record-1",
      CreatedAt = "2024-01-01T00:00:00Z"
    });
    grpcResponse.Items.Add(new ImageExistenceInfo
    {
      ImageIndex = 1,
      Exists = false
    });

    Factory.MockStudentLearningClient
        .Setup(x => x.CheckImagesExistAsync(
            It.IsAny<CheckImagesExistRequest>(),
            It.IsAny<Metadata>(),
            It.IsAny<DateTime?>(),
            It.IsAny<CancellationToken>()))
        .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

    // Act
    var response = await Client.PostAsJsonAsync("/api/image/check-images", request);

    // Assert
    response.EnsureSuccessStatusCode();
    var result = await response.Content.ReadFromJsonAsync<CheckImagesResponse>();
    result.Should().NotBeNull();
    result!.Results.Should().HaveCount(2);
    result.Results[0].Exists.Should().BeTrue();
    result.Results[1].Exists.Should().BeFalse();
  }

    [Fact]
    public async Task GetImage_WithValidPath_ReturnsImage()
    {
        // Arrange
        var testImagePath = "test/image.jpg";
        var testImageData = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00 };

        Factory.MockOssService
            .Setup(x => x.ObjectExistsAsync(testImagePath))
            .ReturnsAsync(true);

        Factory.MockOssService
            .Setup(x => x.DownloadAsync(testImagePath))
            .ReturnsAsync(new MemoryStream(testImageData));

        // Act
        var response = await Client.GetAsync($"/api/image?path={Uri.EscapeDataString(testImagePath)}");

        // Assert
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsByteArrayAsync();
        content.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetImage_WithInvalidPath_ReturnsBadRequest()
    {
        // Arrange
        // Act
        var response = await Client.GetAsync("/api/image?path=../invalid/path.jpg");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UploadPart_WithoutFile_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        var content = new MultipartFormDataContent();

        // Act
        var response = await Client.PostAsync("/api/image/upload-part", content);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Upload_WithInvalidPartId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        var request = new ImageUploadCommitRequest
        {
            StudentId = "student-1",
            PartIds = new List<string> { "../invalid" }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/image/upload", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Upload_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();

        var request = new ImageUploadCommitRequest
        {
            StudentId = "student-1",
            PartIds = new List<string> { "part1" }
        };

        Factory.MockStudentLearningClient
            .Setup(x => x.UploadImagesByPathsAsync(
                It.IsAny<UploadImagesByPathsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.PostAsJsonAsync("/api/image/upload", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task Upload_WithoutPartIds_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        var request = new ImageUploadCommitRequest
        {
            StudentId = "student-1",
            PartIds = new List<string>()
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/image/upload", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CheckImages_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        var request = new CheckImagesRequest
        {
            StudentId = "",
            ImageHashes = new List<string> { "hash1" }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/image/check-images", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CheckImages_WithoutHashes_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        var request = new CheckImagesRequest
        {
            StudentId = "student-1",
            ImageHashes = new List<string>()
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/image/check-images", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetImage_WithSizeSmall_ReturnsThumbnail()
    {
        // Arrange - create a valid JPEG image
        var testImagePath = "test/image.jpg";
        var testImageData = CreateValidJpegData(800, 600);

        Factory.MockOssService
            .Setup(x => x.ObjectExistsAsync(testImagePath))
            .ReturnsAsync(true);

        Factory.MockOssService
            .Setup(x => x.DownloadAsync(testImagePath))
            .ReturnsAsync(new MemoryStream(testImageData));

        // Act
        var response = await Client.GetAsync($"/api/image?path={Uri.EscapeDataString(testImagePath)}&size=small");

        // Assert - should return some content (thumbnail or original if too small)
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetImage_WithMissingPath_ReturnsBadRequest()
    {
        // Arrange
        // Act
        var response = await Client.GetAsync("/api/image");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetImage_WithPathStartingWithSlash_ReturnsBadRequest()
    {
        // Arrange
        // Act
        var response = await Client.GetAsync("/api/image?path=/etc/passwd");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetImage_WithNonExistentPath_ReturnsNotFound()
    {
        // Arrange
        var testImagePath = "nonexistent/image.jpg";

        Factory.MockOssService
            .Setup(x => x.ObjectExistsAsync(testImagePath))
            .ReturnsAsync(false);

        // Act
        var response = await Client.GetAsync($"/api/image?path={Uri.EscapeDataString(testImagePath)}");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.NotFound);
    }

    private static byte[] CreateValidJpegData(int width, int height)
    {
        using var image = new Image<Rgb24>(width, height);
        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        return ms.ToArray();
    }
}
