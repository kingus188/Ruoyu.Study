using System.Net.Http.Json;
using FluentAssertions;
using Grpc.Core;
using Moq;
using Ruoyu.Study.Mistake.Contract.Protos;
using WebApi.Models;
using Xunit;

namespace WebApi.Tests;

public class MistakeControllerTests : TestBase
{
    public MistakeControllerTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task MistakeList_WithValidStudentId_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new MistakeItemPageResult
        {
            PageMeta = new PageMeta { TotalCount = 1 }
        };
        grpcResponse.Items.Add(new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = ReviewStatus.Confirmed,
            CreatedAt = "2024-01-01T00:00:00Z",
            Subject = 1,
            Grade = 1,
            Type = 1,
            ReviewComment = "test comment"
        });
        grpcResponse.Items[0].SourceRegions.Add(new SourceRegion
        {
            SourceImagePath = "uploads/mistake1/image.jpg"
        });

        Factory.MockMistakeClient
            .Setup(x => x.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<MistakeListResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
        result.Data[0].Id.Should().Be("mistake-1");
        result.Data[0].SubjectName.Should().NotBeNullOrEmpty();
        result.Data[0].ThumbnailUrl.Should().NotBeNullOrEmpty();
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
            .Setup(x => x.GetMistakeItemListAsync(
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
    public async Task MistakeList_PageSizeOver50_CappedTo50()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new MistakeItemPageResult
        {
            PageMeta = new PageMeta { TotalCount = 0 }
        };

        Factory.MockMistakeClient
            .Setup(x => x.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&pageSize=100");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<MistakeListResponse>();
        result.Should().NotBeNull();
        result!.PageSize.Should().Be(50);
    }

    [Fact]
    public async Task GetMistake_ExistingId_ReturnsDetail()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = ReviewStatus.Confirmed,
            CreatedAt = "2024-01-01T00:00:00Z",
            Subject = 1,
            Grade = 1,
            Type = 1,
            ReviewComment = "test comment"
        };
        grpcResponse.SourceRegions.Add(new SourceRegion
        {
            SourceImagePath = "uploads/mistake1/image.jpg"
        });

        Factory.MockMistakeClient
            .Setup(x => x.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/mistake-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<MistakeDetailResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Id.Should().Be("mistake-1");
        result.Data.StatusName.Should().NotBeNullOrEmpty();
        result.Data.ImageUrls.Should().NotBeNullOrEmpty();
        result.Data.ThumbnailUrls.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetMistake_NonExistentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockMistakeClient
            .Setup(x => x.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        // Act
        var response = await Client.GetAsync("/api/mistake/nonexistent-id");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<MistakeDetailResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Message.Should().Be("错题不存在或无权操作");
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

        Factory.MockMistakeClient
            .Setup(x => x.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));

        Factory.MockMistakeClient
            .Setup(x => x.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new BoolResponse { Success = true }));

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<MistakeDeleteResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Message.Should().Be("删除成功");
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
            .Setup(x => x.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<MistakeDeleteResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Message.Should().Be("该错题已确认，无法删除");
    }

    [Fact]
    public async Task DeleteMistake_NonExistentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockMistakeClient
            .Setup(x => x.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        // Act
        var response = await Client.DeleteAsync("/api/mistake/nonexistent-id");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<MistakeDeleteResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Message.Should().Be("错题不存在或无权操作");
    }

    [Fact]
    public async Task DeleteMistake_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();

        var getResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            ReviewStatus = ReviewStatus.PendingReview,
        };

        Factory.MockMistakeClient
            .Setup(x => x.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(getResponse));

        Factory.MockMistakeClient
            .Setup(x => x.DeleteMistakeItemAsync(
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
}
