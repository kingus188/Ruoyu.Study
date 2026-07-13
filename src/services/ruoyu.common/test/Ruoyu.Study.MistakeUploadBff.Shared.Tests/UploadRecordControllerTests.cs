using FluentAssertions;
using Moq;
using Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure;
using Ruoyu.Study.MistakeBff.HttpClients;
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

        var mockResponse = new UploadRecordsPage { TotalCount = 1 };
        mockResponse.Items.Add(new UploadRecordDto
        {
            Id = "record-1",
            Status = 5,
            CreatedAt = "2024-01-01",
        });

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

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
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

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
        var mockResponse = new UploadRecordsPage { TotalCount = 1 };
        var record = new UploadRecordDto
        {
            Id = "record-1",
            Status = 2,
            CreatedAt = "2024-01-01",
        };
        record.ImageEntries.Add(new ImageEntryDto { Path = "uploads/student-1/img1.jpg", Type = "mistake" });
        mockResponse.Items.Add(record);

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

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

        var mockResponse = new UploadRecordsPage { TotalCount = 2 };
        mockResponse.Items.Add(new UploadRecordDto { Id = "record-1", Status = 1 });
        mockResponse.Items.Add(new UploadRecordDto { Id = "record-2", Status = 2 });

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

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

        var mockResponse = new UploadRecordsPage { TotalCount = 1 };
        mockResponse.Items.Add(new UploadRecordDto
        {
            Id = "record-1",
            Status = 2,
            CreatedAt = "2024-01-01",
        });

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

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
        var mockResponse = new UploadRecordsPage { TotalCount = 3 };
        mockResponse.Items.Add(new UploadRecordDto { Id = "r1", Status = 1, CreatedAt = "2024-01-03" });
        mockResponse.Items.Add(new UploadRecordDto { Id = "r2", Status = 2, CreatedAt = "2024-01-02" });
        mockResponse.Items.Add(new UploadRecordDto { Id = "r3", Status = 5, CreatedAt = "2024-01-01" });
        mockResponse.Items.Add(new UploadRecordDto { Id = "r4", Status = 2, CreatedAt = "2024-01-04" });

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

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
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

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
        var mockResponse = new UploadRecordsPage { TotalCount = 0 };

        int capturedPageSize = 0;
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, int, int, int, CancellationToken>((_, _, _, pageSize, _) => capturedPageSize = pageSize)
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/upload-record/list?studentId=student-1&pageSize=200");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        capturedPageSize.Should().Be(50);
    }

    // ========== GET /api/upload-record/{id} ==========

    [Fact]
    public async Task GetUploadRecord_ReturnsDetail()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadRecordDto
            {
                Id = "record-1",
                Status = 2,
                CreatedAt = "2024-01-01",
            });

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
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var response = await Client.GetAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task GetUploadRecord_NonExistentId_ReturnsError()
    {
        // Arrange — IStudentHttpClient returns empty DTO (Id="") for not-found
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadRecordDto());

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
            Status = 2,
            CreatedAt = "2024-01-01",
        };
        mockResponse.ImageEntries.Add(new ImageEntryDto { Path = "uploads/student-1/img1.jpg", Type = "mistake" });
        mockResponse.ImageEntries.Add(new ImageEntryDto { Path = "uploads/student-1/img2.jpg", Type = "mistake" });

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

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
            Status = 2,
            CreatedAt = "2024-01-01",
        };

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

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
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteRecordResult { Success = true });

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
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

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
        var mockResponse = new DeleteRecordResult { Success = false };

        Factory.MockStudentClient
            .Setup(c => c.DeleteUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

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
        // Arrange — IStudentHttpClient returns Success=false for not-found
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.DeleteUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteRecordResult { Success = false });

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/nonexistent?studentId=student-1");

        // Assert — controller returns "记录已锁定" for Success=false
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("记录已锁定，无法删除");
    }

    // ========== DELETE /api/upload-record/{id}/image/{imageIndex} ==========

    [Fact]
    public async Task DeleteSingleImage_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentClient
            .Setup(c => c.RemoveImageFromRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RemoveImageResult
            {
                Success = true,
                Message = "删除成功",
                RecordDeleted = false,
                RemainingImageCount = 1,
            });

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
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1/image/0?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task DeleteImageFromRecord_NonExistentRecord_ReturnsError()
    {
        // Arrange — IStudentHttpClient returns Success=false with error message for not-found
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.RemoveImageFromRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RemoveImageResult { Success = false, Message = "记录不存在或无权操作" });

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1/image/0?studentId=student-1");

        // Assert — controller passes through result.Message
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
            Status = 2,
        };
        recordDto.ImageEntries.Add(new ImageEntryDto { Path = "uploads/staging/part1/upload.jpg", Type = "mistake" });

        Factory.MockStudentClient
            .Setup(c => c.AppendImagesToRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<List<string>>(),
                It.IsAny<List<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppendImagesResult
            {
                Success = true,
                Record = recordDto,
            });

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
        // Arrange — IStudentHttpClient returns Success=false with error message for not-found
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.AppendImagesToRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<List<string>>(),
                It.IsAny<List<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppendImagesResult { Success = false, ErrorMessage = "记录不存在或无权操作" });

        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1", partIds = new[] { "part1" } }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/upload-record/nonexistent/append-images", content);

        // Assert — controller passes through result.ErrorMessage when Success=false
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
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<List<string>>(),
                It.IsAny<List<string>>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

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
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadRecordDto
            {
                Id = "record-1",
                Status = 5,
                CreatedAt = "2024-01-01",
            });

        Factory.MockStudentClient
            .Setup(c => c.ResetUploadRecordStatusAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResetStatusResult { Success = true });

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
            Status = 1,
            CreatedAt = "2024-01-01",
        };

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);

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
            Status = 2,
            CreatedAt = "2024-01-01",
        };

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);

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
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(emptyResponse);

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
        // Arrange — IStudentHttpClient returns empty DTO (Id="") for not-found
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadRecordDto());

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/resubmit?studentId=student-1", null);

        // Assert — controller returns "记录不存在或无权操作" when record.Id is empty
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
            Status = 5,
        };
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);
        Factory.MockStudentClient
            .Setup(c => c.ResetUploadRecordStatusAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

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
            Status = 5,
        };
        var resetResponse = new ResetStatusResult { Success = false };
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);
        Factory.MockStudentClient
            .Setup(c => c.ResetUploadRecordStatusAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(resetResponse);

        // Act
        var response = await Client.PostAsync("/api/upload-record/record-1/resubmit?studentId=student-1", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":false");
        body.Should().Contain("重置状态失败");
    }
}
