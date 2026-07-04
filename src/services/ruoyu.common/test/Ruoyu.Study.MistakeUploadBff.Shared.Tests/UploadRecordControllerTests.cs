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

public class UploadRecordControllerTests : TestBase
{
    public UploadRecordControllerTests(CustomWebApplicationFactory factory) : base(factory) { }

    // ========== GET /api/pending/list ==========

    [Fact]
    public async Task PendingList_WithStudentId_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();

        var mockResponse = new UploadRecordsPageResult { TotalCount = 1 };
        mockResponse.Items.Add(new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Returned,
            CreatedAt = "2024-01-01",
        });

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<GetUploadRecordsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.GetAsync("/api/pending/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("record-1");
        body.Should().Contain("\"success\":true");
    }

    [Fact]
    public async Task PendingList_WithoutStudentId_Returns400()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.GetAsync("/api/pending/list");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ========== POST /api/pending/batch-status ==========

    [Fact]
    public async Task BatchStatus_ReturnsStatuses()
    {
        // Arrange
        SetupAuthenticatedClient();

        var mockResponse = new UploadRecordsPageResult { TotalCount = 2 };
        mockResponse.Items.Add(new UploadRecordDto { Id = "record-1", Status = UploadStatus.Pending });
        mockResponse.Items.Add(new UploadRecordDto { Id = "record-2", Status = UploadStatus.Processing });

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<GetUploadRecordsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        var content = new StringContent(
            JsonSerializer.Serialize(new { ids = new[] { "record-1", "record-2", "record-3" } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/pending/batch-status?studentId=student-1", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":true");
        body.Should().Contain("\"exists\":true");
        body.Should().Contain("\"exists\":false");
    }

    // ========== GET /api/upload-record/list ==========

    [Fact]
    public async Task UploadRecordList_WithStudentId_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();

        var mockResponse = new UploadRecordsPageResult { TotalCount = 1 };
        mockResponse.Items.Add(new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Processing,
            CreatedAt = "2024-01-01",
        });

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<GetUploadRecordsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.GetAsync("/api/upload-record/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("record-1");
        body.Should().Contain("\"success\":true");
    }

    // ========== GET /api/upload-record/{id} ==========

    [Fact]
    public async Task GetUploadRecord_ReturnsDetail()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new UploadRecordDto
            {
                Id = "record-1",
                Status = UploadStatus.Processing,
                CreatedAt = "2024-01-01",
            }));

        // Act
        var response = await Client.GetAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("record-1");
        body.Should().Contain("\"success\":true");
    }

    // ========== DELETE /api/upload-record/{id} ==========

    [Fact]
    public async Task DeleteUploadRecord_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentClient
            .Setup(c => c.DeleteUploadRecordAsync(
                It.IsAny<DeleteUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new BoolResponse { Success = true }));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":true");
        body.Should().Contain("删除成功");
    }

    // ========== DELETE /api/upload-record/{id}/image/{imageIndex} ==========

    [Fact]
    public async Task DeleteSingleImage_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentClient
            .Setup(c => c.RemoveImageFromRecordAsync(
                It.IsAny<RemoveImageFromRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new RemoveImageFromRecordResponse
            {
                Success = true,
                Message = "删除成功",
                RecordDeleted = false,
                RemainingImageCount = 1,
            }));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1/image/0?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":true");
        body.Should().Contain("\"imageCount\":1");
    }

    // ========== POST /api/upload-record/{id}/append-images ==========

    [Fact]
    public async Task AppendImages_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();

        var recordDto = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Processing,
        };
        recordDto.ImageEntries.Add(new ImageEntry { Path = "uploads/staging/part1/upload.jpg", Type = "mistake" });

        Factory.MockStudentClient
            .Setup(c => c.AppendImagesToRecordAsync(
                It.IsAny<AppendImagesToRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new AppendImagesToRecordResponse
            {
                Success = true,
                Record = recordDto,
            }));

        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1", partIds = new[] { "part1" } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/append-images", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":true");
    }

    // ========== POST /api/upload-record/{id}/resubmit ==========

    [Fact]
    public async Task Resubmit_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new UploadRecordDto
            {
                Id = "record-1",
                Status = UploadStatus.Returned,
                CreatedAt = "2024-01-01",
            }));

        Factory.MockStudentClient
            .Setup(c => c.ResetUploadRecordStatusAsync(
                It.IsAny<ResetUploadRecordStatusRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new BoolResponse { Success = true }));

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/resubmit?studentId=student-1", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":true");
        body.Should().Contain("已重新提交");
    }
}
