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

    [Fact]
    public async Task PendingList_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<GetUploadRecordsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.GetAsync("/api/pending/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task PendingList_WithImages_ReturnsImageUrls()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new UploadRecordsPageResult { TotalCount = 1 };
        var record = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Processing,
            CreatedAt = "2024-01-01",
        };
        record.ImageEntries.Add(new ImageEntry { Path = "uploads/student-1/img1.jpg", Type = "mistake" });
        mockResponse.Items.Add(record);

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
        body.Should().Contain("thumbnailUrl");
        body.Should().Contain("failReason");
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

    [Fact]
    public async Task BatchStatus_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();
        var requestBody = new StringContent(
            JsonSerializer.Serialize(new { ids = new[] { "record-1" } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/pending/batch-status", requestBody);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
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

    [Fact]
    public async Task UploadRecordList_WithCategoryPending_ReturnsFilteredRecords()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new UploadRecordsPageResult { TotalCount = 3 };
        mockResponse.Items.Add(new UploadRecordDto { Id = "r1", Status = UploadStatus.Pending, CreatedAt = "2024-01-03" });
        mockResponse.Items.Add(new UploadRecordDto { Id = "r2", Status = UploadStatus.Processing, CreatedAt = "2024-01-02" });
        mockResponse.Items.Add(new UploadRecordDto { Id = "r3", Status = UploadStatus.Returned, CreatedAt = "2024-01-01" });
        mockResponse.Items.Add(new UploadRecordDto { Id = "r4", Status = UploadStatus.Processing, CreatedAt = "2024-01-04" });

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<GetUploadRecordsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.GetAsync("/api/upload-record/list?studentId=student-1&category=pending");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("r1");
        body.Should().Contain("r2");
        body.Should().Contain("r4");
        // Returned (r3) should be filtered out from pending category
        body.Should().NotContain("r3");
    }

    [Fact]
    public async Task UploadRecordList_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.GetAsync("/api/upload-record/list");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UploadRecordList_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<GetUploadRecordsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.GetAsync("/api/upload-record/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task UploadRecordList_PageSizeOver50_CappedTo50()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new UploadRecordsPageResult { TotalCount = 0 };

        GetUploadRecordsRequest? capturedRequest = null;
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<GetUploadRecordsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Callback<GetUploadRecordsRequest, Metadata, DateTime?, CancellationToken>((req, _, _, _) => capturedRequest = req)
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.GetAsync("/api/upload-record/list?studentId=student-1&pageSize=200");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        capturedRequest.Should().NotBeNull();
        capturedRequest!.PageSize.Should().Be(50);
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

    [Fact]
    public async Task GetUploadRecord_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.GetAsync("/api/upload-record/record-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetUploadRecord_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.GetAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task GetUploadRecord_NonExistentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        // Act
        var response = await Client.GetAsync("/api/upload-record/nonexistent?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("记录不存在");
    }

    [Fact]
    public async Task GetUploadRecord_WithImages_ReturnsImageUrls()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Processing,
            CreatedAt = "2024-01-01",
        };
        mockResponse.ImageEntries.Add(new ImageEntry { Path = "uploads/student-1/img1.jpg", Type = "mistake" });
        mockResponse.ImageEntries.Add(new ImageEntry { Path = "uploads/student-1/img2.jpg", Type = "mistake" });

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.GetAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("thumbnailUrl");
        body.Should().Contain("imageUrl");
    }

    [Fact]
    public async Task GetUploadRecord_WithProcessingStatus_ReturnsNoFailReason()
    {
        // Arrange - Failed status removed, Processing status should not have a fail reason
        SetupAuthenticatedClient();
        var mockResponse = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Processing,
            CreatedAt = "2024-01-01",
        };

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.GetAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"failReason\":null");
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

    [Fact]
    public async Task DeleteUploadRecord_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DeleteUploadRecord_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.DeleteUploadRecordAsync(
                It.IsAny<DeleteUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task DeleteUploadRecord_LockedRecord_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new BoolResponse { Success = false, ErrorMessage = "记录已锁定" };

        Factory.MockStudentClient
            .Setup(c => c.DeleteUploadRecordAsync(
                It.IsAny<DeleteUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("记录已锁定，无法删除");
    }

    [Fact]
    public async Task DeleteUploadRecord_NonExistentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.DeleteUploadRecordAsync(
                It.IsAny<DeleteUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/nonexistent?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("记录不存在或无权操作");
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

    [Fact]
    public async Task DeleteImageFromRecord_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1/image/0");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DeleteImageFromRecord_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.RemoveImageFromRecordAsync(
                It.IsAny<RemoveImageFromRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1/image/0?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task DeleteImageFromRecord_NonExistentRecord_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.RemoveImageFromRecordAsync(
                It.IsAny<RemoveImageFromRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1/image/0?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("记录不存在或无权操作");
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

    [Fact]
    public async Task AppendImages_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();
        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "", partIds = new[] { "part1" } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/append-images", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AppendImages_InvalidPartId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();
        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1", partIds = new[] { "../hack" } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/append-images", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AppendImages_WithEmptyPartIds_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();
        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1", partIds = new string[] { } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/append-images", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AppendImages_NonExistentRecord_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.AppendImagesToRecordAsync(
                It.IsAny<AppendImagesToRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1", partIds = new[] { "part1" } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/upload-record/nonexistent/append-images", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("记录不存在或无权操作");
    }

    [Fact]
    public async Task AppendImages_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.AppendImagesToRecordAsync(
                It.IsAny<AppendImagesToRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1", partIds = new[] { "part1" } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/append-images", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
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

    [Fact]
    public async Task ResubmitUploadRecord_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/resubmit", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ResubmitUploadRecord_PendingRecord_ReturnsStatusError()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Pending,
            CreatedAt = "2024-01-01",
        };

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/resubmit?studentId=student-1", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":false");
        body.Should().Contain("记录状态不允许再次提交");
    }

    [Fact]
    public async Task ResubmitUploadRecord_ProcessingRecord_ReturnsStatusError()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Processing,
            CreatedAt = "2024-01-01",
        };

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/resubmit?studentId=student-1", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("记录状态不允许再次提交");
    }

    [Fact]
    public async Task ResubmitUploadRecord_NonExistentRecord_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        var emptyResponse = new UploadRecordDto { Id = string.Empty };

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(emptyResponse));

        // Act
        var response = await Client.PostAsync("/api/upload-record/nonexistent/resubmit?studentId=student-1", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("记录不存在或无权操作");
    }

    [Fact]
    public async Task ResubmitUploadRecord_GrpcNotFound_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/resubmit?studentId=student-1", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("记录不存在或无权操作");
    }

    [Fact]
    public async Task ResubmitUploadRecord_GrpcError_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Returned,
        };
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));
        Factory.MockStudentClient
            .Setup(c => c.ResetUploadRecordStatusAsync(
                It.IsAny<ResetUploadRecordStatusRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/resubmit?studentId=student-1", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task ResubmitUploadRecord_ResetReturnsFalse_ReturnsFailureMessage()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Returned,
        };
        var resetResponse = new BoolResponse { Success = false, ErrorMessage = "Reset failed" };
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));
        Factory.MockStudentClient
            .Setup(c => c.ResetUploadRecordStatusAsync(
                It.IsAny<ResetUploadRecordStatusRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(resetResponse));

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/resubmit?studentId=student-1", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":false");
        body.Should().Contain("重置状态失败");
    }
}
