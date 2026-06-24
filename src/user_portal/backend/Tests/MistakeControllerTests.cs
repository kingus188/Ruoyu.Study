using FluentAssertions;
using Grpc.Core;
using Moq;
using Ruoyu.Study.Mistake.Contract.Protos;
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
            PageMeta = new PageMeta { TotalCount = 1 },
        };
        mockResponse.Items.Add(new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = ReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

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
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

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
            ReviewStatus = ReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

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
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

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
            ReviewStatus = ReviewStatus.PendingReview,
        };
        var deleteResponse = new BoolResponse { Success = true };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(deleteResponse));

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
            ReviewStatus = ReviewStatus.Confirmed,
        };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));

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
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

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
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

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
            PageMeta = new PageMeta { TotalCount = 0 },
        };

        GetMistakeItemListRequest? capturedRequest = null;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Callback<GetMistakeItemListRequest, Metadata, DateTime?, CancellationToken>((req, _, _, _) => capturedRequest = req)
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&pageSize=100");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedRequest.Should().NotBeNull();
        capturedRequest!.Size.Should().Be(50);
    }

    // ========== Additional tests ==========

    [Fact]
    public async Task MistakeList_WithSubjectFilter_PassesSubjectToGrpc()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new PageMeta { TotalCount = 0 },
        };

        GetMistakeItemListRequest? capturedRequest = null;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Callback<GetMistakeItemListRequest, Metadata, DateTime?, CancellationToken>((req, _, _, _) => capturedRequest = req)
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&subject=2");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedRequest.Should().NotBeNull();
        capturedRequest!.Subject.Should().Be(2);
    }

    [Fact]
    public async Task MistakeList_WithGradeFilter_PassesGradeToGrpc()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new PageMeta { TotalCount = 0 },
        };

        GetMistakeItemListRequest? capturedRequest = null;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Callback<GetMistakeItemListRequest, Metadata, DateTime?, CancellationToken>((req, _, _, _) => capturedRequest = req)
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&grade=7");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedRequest.Should().NotBeNull();
        capturedRequest!.Grade.Should().Be(7);
    }

    [Fact]
    public async Task MistakeList_WithSourceRegions_ReturnsImageUrls()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new PageMeta { TotalCount = 1 },
        };
        var item = new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = ReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        };
        item.SourceRegions.Add(new Ruoyu.Study.Mistake.Contract.Protos.SourceRegion
        {
            SourceImagePath = "uploads/student-1/img1.jpg"
        });
        mockResponse.Items.Add(item);

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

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
            ReviewStatus = ReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        };
        mockResponse.SourceRegions.Add(new Ruoyu.Study.Mistake.Contract.Protos.SourceRegion
        {
            SourceImagePath = "uploads/student-1/img1.jpg"
        });
        mockResponse.SourceRegions.Add(new Ruoyu.Study.Mistake.Contract.Protos.SourceRegion
        {
            SourceImagePath = "uploads/student-1/img2.jpg"
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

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
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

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
            ReviewStatus = ReviewStatus.Rejected,
        };
        var deleteResponse = new BoolResponse { Success = true };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(deleteResponse));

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
            ReviewStatus = ReviewStatus.PendingReview,
        };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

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
            PageMeta = new PageMeta { TotalCount = 10 },
        };

        GetMistakeItemListRequest? capturedRequest = null;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Callback<GetMistakeItemListRequest, Metadata, DateTime?, CancellationToken>((req, _, _, _) => capturedRequest = req)
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&page=3&pageSize=5");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedRequest.Should().NotBeNull();
        capturedRequest!.Page.Should().Be(3);
        capturedRequest.Size.Should().Be(5);
    }
}
