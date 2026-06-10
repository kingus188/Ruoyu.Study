using System.Net.Http.Json;
using FluentAssertions;
using Grpc.Core;
using Moq;
using Ruoyu.Study.Student.Contract.Protos;
using WebApi.Models;
using Xunit;

namespace WebApi.Tests;

public class UploadRecordControllerTests : TestBase
{
    public UploadRecordControllerTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task PendingList_WithValidStudentId_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new UploadRecordsPageResult { TotalCount = 1 };
        grpcResponse.Items.Add(new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Processing,
            CreatedAt = "2024-01-01T00:00:00Z",
            Comments = "test"
        });
        grpcResponse.Items[0].ImagePaths.Add("uploads/image1.jpg");

        Factory.MockStudentLearningClient
            .Setup(x => x.GetUploadRecordsAsync(
                It.IsAny<GetUploadRecordsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/pending/list?studentId=student-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<PendingListResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task PendingList_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.GetAsync("/api/pending/list");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PendingList_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentLearningClient
            .Setup(x => x.GetUploadRecordsAsync(
                It.IsAny<GetUploadRecordsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.GetAsync("/api/pending/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task UploadRecordList_WithCategoryPending_ReturnsFilteredRecords()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new UploadRecordsPageResult { TotalCount = 1 };
        grpcResponse.Items.Add(new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Pending,
            CreatedAt = "2024-01-01T00:00:00Z",
        });

        Factory.MockStudentLearningClient
            .Setup(x => x.GetUploadRecordsAsync(
                It.IsAny<GetUploadRecordsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/upload-record/list?studentId=student-1&category=pending");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<UploadRecordListResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
    }

    [Fact]
    public async Task UploadRecordList_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.GetAsync("/api/upload-record/list");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetUploadRecord_ExistingId_ReturnsDetail()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Processing,
            CreatedAt = "2024-01-01T00:00:00Z",
        };
        grpcResponse.ImagePaths.Add("uploads/image1.jpg");

        Factory.MockStudentLearningClient
            .Setup(x => x.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<UploadRecordDetailResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Id.Should().Be("record-1");
    }

    [Fact]
    public async Task GetUploadRecord_NonExistentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentLearningClient
            .Setup(x => x.GetUploadRecordAsync(
                It.IsAny<GetUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        // Act
        var response = await Client.GetAsync("/api/upload-record/nonexistent?studentId=student-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<UploadRecordDetailResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteUploadRecord_ExistingRecord_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new Ruoyu.Study.Student.Contract.Protos.BoolResponse { Success = true };

        Factory.MockStudentLearningClient
            .Setup(x => x.DeleteUploadRecordAsync(
                It.IsAny<DeleteUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<UploadRecordDeleteResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteUploadRecord_LockedRecord_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new Ruoyu.Study.Student.Contract.Protos.BoolResponse { Success = false };

        Factory.MockStudentLearningClient
            .Setup(x => x.DeleteUploadRecordAsync(
                It.IsAny<DeleteUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1?studentId=student-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<UploadRecordDeleteResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteUploadRecord_NonExistentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentLearningClient
            .Setup(x => x.DeleteUploadRecordAsync(
                It.IsAny<DeleteUploadRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/nonexistent?studentId=student-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<UploadRecordDeleteResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteImageFromRecord_ValidIndex_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new RemoveImageFromRecordResponse
        {
            Success = true,
            Message = "删除成功",
            RecordDeleted = false,
            RemainingImageCount = 1
        };

        Factory.MockStudentLearningClient
            .Setup(x => x.RemoveImageFromRecordAsync(
                It.IsAny<RemoveImageFromRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.DeleteAsync("/api/upload-record/record-1/image/0?studentId=student-1");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        result.GetProperty("success").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task AppendImages_ValidData_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new AppendImagesToRecordResponse
        {
            Success = true,
        };
        grpcResponse.Record = new UploadRecordDto
        {
            Id = "record-1",
            Status = UploadStatus.Pending,
        };
        grpcResponse.Record.ImagePaths.Add("uploads/new1.jpg");

        Factory.MockStudentLearningClient
            .Setup(x => x.AppendImagesToRecordAsync(
                It.IsAny<AppendImagesToRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        var request = new AppendImagesRequest
        {
            StudentId = "student-1",
            PartIds = new List<string> { "abc123", "def456" }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/upload-record/record-1/append-images", request);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AppendImagesResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
    }

    [Fact]
    public async Task AppendImages_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        var request = new AppendImagesRequest
        {
            StudentId = "",
            PartIds = new List<string> { "abc123" }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/upload-record/record-1/append-images", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AppendImages_InvalidPartId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        var request = new AppendImagesRequest
        {
            StudentId = "student-1",
            PartIds = new List<string> { "../invalid" }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/upload-record/record-1/append-images", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AppendImages_NonExistentRecord_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentLearningClient
            .Setup(x => x.AppendImagesToRecordAsync(
                It.IsAny<AppendImagesToRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        var request = new AppendImagesRequest
        {
            StudentId = "student-1",
            PartIds = new List<string> { "abc123" }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/upload-record/nonexistent/append-images", request);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AppendImagesResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
    }
}
