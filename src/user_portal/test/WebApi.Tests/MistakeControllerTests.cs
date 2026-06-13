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
            Type = 1,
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
            Type = 1,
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
}
