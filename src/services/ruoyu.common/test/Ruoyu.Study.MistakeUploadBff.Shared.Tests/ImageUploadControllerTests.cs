using FluentAssertions;
using Grpc.Core;
using Moq;
using Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure;
using Ruoyu.Study.Student.Contract.Protos;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Ruoyu.Study.MistakeUploadBff.Shared.Tests;

public class ImageUploadControllerTests : TestBase
{
    public ImageUploadControllerTests(CustomWebApplicationFactory factory) : base(factory) { }

    // ========== POST /api/image/check-images ==========

    [Fact]
    public async Task CheckImages_ReturnsResults()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new CheckImagesExistResponse();
        grpcResponse.Items.Add(new ImageExistenceInfo
        {
            ImageIndex = 0,
            Exists = true,
            UploadRecordId = "record-1",
            CreatedAt = "2024-01-01",
        });
        grpcResponse.Items.Add(new ImageExistenceInfo
        {
            ImageIndex = 1,
            Exists = false,
        });

        Factory.MockStudentClient
            .Setup(c => c.CheckImagesExistAsync(
                It.IsAny<CheckImagesExistRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1", imageHashes = new[] { "hash1", "hash2" } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/image/check-images", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("record-1");
        body.Should().Contain("\"exists\":true");
        body.Should().Contain("\"exists\":false");
    }

    // ========== POST /api/image/upload-part ==========

    [Fact]
    public async Task UploadPart_ReturnsPartId()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentClient
            .Setup(c => c.StageImageAsync(
                It.IsAny<StageImageRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new StageImageResponse
            {
                Success = true,
                StagingPath = "uploads/staging/part1/upload.jpg",
            }));

        using var multipart = new MultipartFormDataContent();
        var imageBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }; // minimal JPEG header
        var fileContent = new ByteArrayContent(imageBytes);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        multipart.Add(fileContent, "image", "test.jpg");

        // Act
        var response = await Client.PostAsync("/api/image/upload-part", multipart);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("part1");
        body.Should().Contain("uploads/staging/part1/upload.jpg");
    }

    // ========== POST /api/image/upload ==========

    [Fact]
    public async Task Upload_ReturnsRecordId()
    {
        // Arrange
        SetupAuthenticatedClient();

        var recordDto = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Pending,
        };
        recordDto.ImageEntries.Add(new ImageEntry { Path = "uploads/student-1/img1.jpg", Type = "mistake" });

        Factory.MockStudentClient
            .Setup(c => c.UploadImagesByPathsAsync(
                It.IsAny<UploadImagesByPathsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new UploadImagesResponse
            {
                Success = true,
                Record = recordDto,
            }));

        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1", partIds = new[] { "part1" } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/image/upload", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("record-1");
        body.Should().Contain("\"success\":true");
    }
}
