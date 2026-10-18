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

    [Fact]
    public async Task PendingList_Page2_ReturnsStudentPage2Records()
    {
        // Arrange
        SetupAuthenticatedClient();
        SetupPagedUploadRecords(
            new UploadRecordDto { Id = "r1", Status = 2, CreatedAt = "2024-01-04" },
            new UploadRecordDto { Id = "r2", Status = 2, CreatedAt = "2024-01-03" },
            new UploadRecordDto { Id = "r3", Status = 2, CreatedAt = "2024-01-02" },
            new UploadRecordDto { Id = "r4", Status = 2, CreatedAt = "2024-01-01" });

        // Act
        var response = await Client.GetAsync("/api/pending/list?studentId=student-1&page=2&pageSize=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        root.GetProperty("data").EnumerateArray()
            .Select(i => i.GetProperty("id").GetString())
            .Should().Equal("r3", "r4");
        root.GetProperty("total").GetInt32().Should().Be(4);
        root.GetProperty("totalPages").GetInt32().Should().Be(2);
        root.GetProperty("page").GetInt32().Should().Be(2);
        root.GetProperty("pageSize").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task PendingList_EveryPage_ReturnsThatPageOfStudentRecords()
    {
        // Arrange
        SetupAuthenticatedClient();
        SetupPagedUploadRecords(Enumerable.Range(1, 5)
            .Select(n => new UploadRecordDto { Id = $"r{n}", Status = 2, CreatedAt = $"2024-01-{10 - n:00}" })
            .ToArray());

        var expectedPages = new[]
        {
            new[] { "r1", "r2" },
            new[] { "r3", "r4" },
            new[] { "r5" },
        };

        for (var page = 1; page <= expectedPages.Length; page++)
        {
            // Act
            var response = await Client.GetAsync($"/api/pending/list?studentId=student-1&page={page}&pageSize=2");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = json.RootElement;
            root.GetProperty("totalPages").GetInt32().Should().Be(3);
            root.GetProperty("data").EnumerateArray()
                .Select(i => i.GetProperty("id").GetString())
                .Should().Equal(expectedPages[page - 1], $"page {page} should hold Student's page {page}");
        }
    }

    [Fact]
    public async Task PendingList_Page2_SortsByStatusWithinPage()
    {
        // Arrange: Student orders by CreatedAt desc; page 2 (pageSize 4) holds p1..p4.
        SetupAuthenticatedClient();
        SetupPagedUploadRecords(
            new UploadRecordDto { Id = "a1", Status = 2, CreatedAt = "2024-02-08" },
            new UploadRecordDto { Id = "a2", Status = 2, CreatedAt = "2024-02-07" },
            new UploadRecordDto { Id = "a3", Status = 2, CreatedAt = "2024-02-06" },
            new UploadRecordDto { Id = "a4", Status = 2, CreatedAt = "2024-02-05" },
            new UploadRecordDto { Id = "p1", Status = 2, CreatedAt = "2024-01-04" },
            new UploadRecordDto { Id = "p2", Status = 1, CreatedAt = "2024-01-03" },
            new UploadRecordDto { Id = "p3", Status = 4, CreatedAt = "2024-01-02" },
            new UploadRecordDto { Id = "p4", Status = 5, CreatedAt = "2024-01-01" });

        // Act
        var response = await Client.GetAsync("/api/pending/list?studentId=student-1&page=2&pageSize=4");

        // Assert: returned(5), failed(4), pending(1), processing(2)
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("data").EnumerateArray()
            .Select(i => i.GetProperty("id").GetString())
            .Should().Equal("p4", "p3", "p2", "p1");
    }

    [Theory]
    [InlineData("&page=3&pageSize=7", 3, 7)]
    [InlineData("&page=0", 1, 10)]
    [InlineData("&page=-2", 1, 10)]
    [InlineData("", 1, 10)]
    public async Task PendingList_ForwardsPageToStudentAndEchoesIt(string query, int expectedPage, int expectedPageSize)
    {
        // Arrange
        SetupAuthenticatedClient();
        int capturedPage = 0;
        int capturedPageSize = 0;
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, int, int, int, CancellationToken>((_, _, page, pageSize, _) =>
            {
                capturedPage = page;
                capturedPageSize = pageSize;
            })
            .ReturnsAsync(new UploadRecordsPage { TotalCount = 0 });

        // Act
        var response = await Client.GetAsync($"/api/pending/list?studentId=student-1{query}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        capturedPage.Should().Be(expectedPage);
        capturedPageSize.Should().Be(expectedPageSize);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("page").GetInt32().Should().Be(expectedPage);
        json.RootElement.GetProperty("pageSize").GetInt32().Should().Be(expectedPageSize);
    }

    /// <summary>
    /// Mocks Student's upload-record list the way the real repository pages it:
    /// CreatedAt descending, then Skip((page - 1) * pageSize).Take(pageSize).
    /// </summary>
    private void SetupPagedUploadRecords(params UploadRecordDto[] records)
    {
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordsAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, int _, int page, int pageSize, CancellationToken _) =>
            {
                var result = new UploadRecordsPage { TotalCount = records.Length };
                result.Items.AddRange(records
                    .OrderByDescending(r => r.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize));
                return result;
            });
    }

    // ========== POST /api/pending/batch-status ==========

    [Fact]
    public async Task BatchStatus_ReturnsStatuses()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordStrictAsync("student-1", "record-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadRecordDto { Id = "record-1", Status = 1 });
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordStrictAsync("student-1", "record-2", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadRecordDto { Id = "record-2", Status = 2 });
        Factory.MockStudentClient
            .Setup(c => c.GetUploadRecordStrictAsync("student-1", "record-3", It.IsAny<CancellationToken>()))
            .ReturnsAsync((UploadRecordDto?)null);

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
