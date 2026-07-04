using System.Net.Http.Json;
using FluentAssertions;
using Grpc.Core;
using Moq;
using Ruoyu.Study.MistakeUploadBff.Shared.Models;
using Ruoyu.Study.Student.Contract.Protos;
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

    var stageImageResponse = new StageImageResponse
    {
        Success = true,
        StagingPath = "uploads/staging/test-part/upload.jpg"
    };

    Factory.MockStudentClient
        .Setup(x => x.StageImageAsync(
            It.IsAny<StageImageRequest>(),
            It.IsAny<Metadata>(),
            It.IsAny<DateTime?>(),
            It.IsAny<CancellationToken>()))
        .Returns(GrpcMockHelper.CreateAsyncUnaryCall(stageImageResponse));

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
        ImageEntries = { new ImageEntry { Path = "path1", Type = "mistake" }, new ImageEntry { Path = "path2", Type = "mistake" } }
      }
    };

    Factory.MockStudentClient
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

    Factory.MockStudentClient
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
    public async Task GetImage_WithValidUploadsPath_ReturnsRedirect()
    {
        // Arrange
        var testImagePath = "uploads/test/image.jpg";

        var presignedUrlResponse = new Ruoyu.Study.Student.Contract.Protos.PresignedUrlResponse
        {
            Url = "https://oss.example.com/uploads/test/image.jpg?signature=abc"
        };

        Factory.MockStudentClient
            .Setup(x => x.GetPresignedUrlAsync(
                It.IsAny<Ruoyu.Study.Student.Contract.Protos.GetPresignedUrlRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(presignedUrlResponse));

        // Act
        var response = await Client.GetAsync($"/api/image?path={Uri.EscapeDataString(testImagePath)}");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Redirect);
        response.Headers.Location.Should().NotBeNull();
    }

    [Fact]
    public async Task GetImage_WithMistakesPath_CallsMistakeGrpc()
    {
        // Arrange
        var testImagePath = "mistakes/test/image.jpg";

        var presignedUrlResponse = new Ruoyu.Study.Mistake.Contract.Protos.PresignedUrlResponse
        {
            Url = "https://oss.example.com/mistakes/test/image.jpg?signature=abc"
        };

        Factory.MockMistakeClient
            .Setup(x => x.GetPresignedUrlAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.GetPresignedUrlRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(presignedUrlResponse));

        // Act
        var response = await Client.GetAsync($"/api/image?path={Uri.EscapeDataString(testImagePath)}");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Redirect);
        response.Headers.Location.Should().NotBeNull();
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

        Factory.MockStudentClient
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
    public async Task GetImage_WithGrpcFailure_ReturnsBadGateway()
    {
        // Arrange
        var testImagePath = "uploads/test/image.jpg";

        Factory.MockStudentClient
            .Setup(x => x.GetPresignedUrlAsync(
                It.IsAny<Ruoyu.Study.Student.Contract.Protos.GetPresignedUrlRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.GetAsync($"/api/image?path={Uri.EscapeDataString(testImagePath)}");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }
}
