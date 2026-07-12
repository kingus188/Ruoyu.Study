using FluentAssertions;
using Moq;
using Ruoyu.Study.MistakeBff.GrpcClients;
using Xunit;

namespace WebApi.Tests;

public class MistakeControllerTests : TestBase
{
    public MistakeControllerTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task MistakeList_WithValidStudentId_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 1 },
        };
        mockResponse.Items.Add(new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = MistakeReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Fact]
    public async Task MistakeList_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.GetAsync("/api/mistake/list");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task MistakeList_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task GetMistake_ExistingId_ReturnsDetail()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = MistakeReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        // Regression: ErrorType 已下线，errorTypeName 不应出现在响应中
        body.Should().NotContain("errorTypeName");
    }

    [Fact]
    public async Task GetMistake_NonExistentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((MistakeItemDto?)null);

        // Act
        var response = await Client.GetAsync("/api/mistake/nonexistent");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("错题不存在或无权操作");
    }

    [Fact]
    public async Task DeleteMistake_Unconfirmed_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = MistakeReviewStatus.PendingReview,
        };
        var deleteResponse = new DeleteMistakeItemResult { Success = true };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(deleteResponse);

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("删除成功");
    }

    [Fact]
    public async Task DeleteMistake_Confirmed_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = MistakeReviewStatus.Confirmed,
        };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("该错题已确认，无法删除");
    }

    [Fact]
    public async Task DeleteMistake_NonExistentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((MistakeItemDto?)null);

        // Act
        var response = await Client.DeleteAsync("/api/mistake/nonexistent");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("错题不存在或无权操作");
    }

    [Fact]
    public async Task DeleteMistake_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task MistakeList_PageSizeOver50_CappedTo50()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 0 },
        };

        int capturedSize = 0;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, int, int, MistakeReviewStatus, int, int, CancellationToken>((_, _, _, _, _, size, _) => capturedSize = size)
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&pageSize=100");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedSize.Should().Be(50);
    }

    // ========== Additional tests ==========

    [Fact]
    public async Task MistakeList_WithSubjectFilter_PassesSubjectToGrpc()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 0 },
        };

        int capturedSubject = 0;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, int, int, MistakeReviewStatus, int, int, CancellationToken>((_, subject, _, _, _, _, _) => capturedSubject = subject)
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&subject=2");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedSubject.Should().Be(2);
    }

    [Fact]
    public async Task MistakeList_WithGradeFilter_PassesGradeToGrpc()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 0 },
        };

        int capturedGrade = 0;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, int, int, MistakeReviewStatus, int, int, CancellationToken>((_, _, grade, _, _, _, _) => capturedGrade = grade)
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&grade=7");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedGrade.Should().Be(7);
    }

    [Fact]
    public async Task MistakeList_WithSourceRegions_ReturnsImageUrls()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 1 },
        };
        var item = new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = MistakeReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        };
        item.SourceRegions.Add(new MistakeSourceRegionDto
        {
            SourceImagePath = "uploads/student-1/img1.jpg"
        });
        mockResponse.Items.Add(item);

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("thumbnailUrl");
        body.Should().Contain("imageUrl");
    }

    [Fact]
    public async Task GetMistake_WithSourceRegions_ReturnsImageUrls()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = MistakeReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        };
        mockResponse.SourceRegions.Add(new MistakeSourceRegionDto
        {
            SourceImagePath = "uploads/student-1/img1.jpg"
        });
        mockResponse.SourceRegions.Add(new MistakeSourceRegionDto
        {
            SourceImagePath = "uploads/student-1/img2.jpg"
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("imageUrls");
        body.Should().Contain("thumbnailUrls");
    }

    [Fact]
    public async Task GetMistake_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var response = await Client.GetAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task DeleteMistake_WithRejectedStatus_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = MistakeReviewStatus.Rejected,
        };
        var deleteResponse = new DeleteMistakeItemResult { Success = true };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(deleteResponse);

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("删除成功");
    }

    [Fact]
    public async Task DeleteMistake_DeleteStepFails_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = MistakeReviewStatus.PendingReview,
        };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task MistakeList_WithPagination_ReturnsCorrectPage()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 10 },
        };

        int capturedPage = 0;
        int capturedSize = 0;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, int, int, MistakeReviewStatus, int, int, CancellationToken>((_, _, _, _, page, size, _) =>
            {
                capturedPage = page;
                capturedSize = size;
            })
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&page=3&pageSize=5");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedPage.Should().Be(3);
        capturedSize.Should().Be(5);
    }
}
