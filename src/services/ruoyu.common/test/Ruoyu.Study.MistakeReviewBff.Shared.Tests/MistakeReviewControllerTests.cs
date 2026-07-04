using FluentAssertions;
using Grpc.Core;
using Moq;
using Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure;
using Ruoyu.Study.Mistake.Contract.Protos;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Ruoyu.Study.MistakeReviewBff.Shared.Tests;

public class MistakeReviewControllerTests : TestBase
{
    public MistakeReviewControllerTests(CustomWebApplicationFactory factory) : base(factory) { }

    private void ResetMistakeMock()
    {
        Factory.MockMistakeClient.Reset();
        Factory.MockSubjectResolver.Reset();
        Factory.MockSubjectResolver
            .Setup(r => r.GetSubjectIds(It.IsAny<ClaimsPrincipal>()))
            .Returns(TestSubjectResolver.DefaultSubjects);
    }

    // ========== GET /api/mistake/pending-items ==========

    [Fact]
    public async Task PendingItems_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var uploadsResponse = new PendingReviewUploadListResponse();
        uploadsResponse.Uploads.Add(new PendingReviewUploadDto
        {
            SourceUploadId = "upload-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            PendingCount = 1,
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(uploadsResponse));

        var itemsResponse = new MistakeItemListResponse();
        itemsResponse.Items.Add(new MistakeItemDto
        {
            Id = "item-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            SourceUploadId = "upload-1",
            ReviewStatus = ReviewStatus.PendingReview,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(itemsResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/pending-items");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
        body.Should().Contain("\"success\":true");
    }

    [Fact]
    public async Task PendingItems_WithSubjectFilter_ReturnsFilteredList()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var uploadsResponse = new PendingReviewUploadListResponse();
        uploadsResponse.Uploads.Add(new PendingReviewUploadDto
        {
            SourceUploadId = "upload-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            PendingCount = 1,
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(uploadsResponse));

        var itemsResponse = new MistakeItemListResponse();
        itemsResponse.Items.Add(new MistakeItemDto
        {
            Id = "item-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            SourceUploadId = "upload-1",
            ReviewStatus = ReviewStatus.PendingReview,
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(itemsResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/pending-items?subjects=1,2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
    }

    [Fact]
    public async Task PendingItems_NoSubjects_ReturnsEmpty()
    {
        // Arrange — reviewer has no subjects assigned
        SetupAuthenticatedClient();
        ResetMistakeMock();
        Factory.MockSubjectResolver.Reset();
        Factory.MockSubjectResolver
            .Setup(r => r.GetSubjectIds(It.IsAny<ClaimsPrincipal>()))
            .Returns(new List<int>());

        // Act
        var response = await Client.GetAsync("/api/mistake/pending-items");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"total\":0");
    }

    // ========== GET /api/mistake/pending-reviews ==========

    [Fact]
    public async Task PendingReviews_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new PendingReviewUploadListResponse
        {
            PageMeta = new PageMeta { TotalCount = 1 },
        };
        grpcResponse.Uploads.Add(new PendingReviewUploadDto
        {
            SourceUploadId = "upload-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            PendingCount = 2,
            TotalCount = 5,
            EarliestCreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/pending-reviews");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("upload-1");
        body.Should().Contain("\"total\":1");
    }

    // ========== GET /api/mistake/review-detail/{sourceUploadId} ==========

    [Fact]
    public async Task ReviewDetail_ReturnsDetail()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new MistakeItemListResponse();
        grpcResponse.Items.Add(new MistakeItemDto
        {
            Id = "item-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            SourceUploadId = "upload-1",
            ReviewStatus = ReviewStatus.PendingReview,
            RootCause = "test cause",
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/review-detail/upload-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
        body.Should().Contain("upload-1");
    }

    // ========== POST /api/mistake/review-item ==========

    [Fact]
    public async Task ReviewItem_ConfirmsMistake()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        Factory.MockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new ReviewMistakeItemResponse { Success = true }));

        var body = JsonContent.Create(new { id = "item-1", reviewStatus = 2, subject = 1 });

        // Act
        var response = await Client.PostAsync("/api/mistake/review-item", body);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseBody = await response.Content.ReadAsStringAsync();
        responseBody.Should().Contain("\"success\":true");
    }

    // ========== POST /api/mistake/add-item ==========

    [Fact]
    public async Task AddItem_CreatesMistake()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        Factory.MockMistakeClient
            .Setup(c => c.AddMistakeItemAsync(
                It.IsAny<AddMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new MistakeItemDto { Id = "new-item-1" }));

        var body = JsonContent.Create(new
        {
            studentId = "student-1",
            subject = 1,
            grade = 1,
            sourceUploadId = "upload-1",
            sourceRegions = new[] { new { sourceImagePath = "uploads/img.jpg" } }
        });

        // Act
        var response = await Client.PostAsync("/api/mistake/add-item", body);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseBody = await response.Content.ReadAsStringAsync();
        responseBody.Should().Contain("new-item-1");
        responseBody.Should().Contain("\"success\":true");
    }

    // ========== GET /api/mistake/list ==========

    [Fact]
    public async Task MistakeList_WithStudentId_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new MistakeItemPageResult
        {
            PageMeta = new PageMeta { TotalCount = 1 },
        };
        grpcResponse.Items.Add(new MistakeItemDto
        {
            Id = "item-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            SourceUploadId = "upload-1",
            ReviewStatus = ReviewStatus.Confirmed,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
        body.Should().Contain("\"success\":true");
    }

    [Fact]
    public async Task MistakeList_WithoutStudentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        // Act
        var response = await Client.GetAsync("/api/mistake/list");

        // Assert — controller returns Ok with Success=false
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":false");
        body.Should().Contain("缺少学生ID");
    }

    // ========== GET /api/mistake/{id} ==========

    [Fact]
    public async Task GetMistake_ReturnsDetail()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new MistakeItemDto
            {
                Id = "item-1",
                StudentId = "student-1",
                Subject = 1,
                Grade = 1,
                SourceUploadId = "upload-1",
                ReviewStatus = ReviewStatus.Confirmed,
                RootCause = "test cause",
                CreatedAt = "2024-01-01",
            }));

        // Act
        var response = await Client.GetAsync("/api/mistake/item-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
        body.Should().Contain("\"success\":true");
    }

    // ========== POST /api/mistake/{id}/reanalyze ==========

    [Fact]
    public async Task Reanalyze_WithStudentId_Returns202()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new MistakeItemDto
            {
                Id = "item-1",
                Subject = 1,
                SourceUploadId = "upload-1",
            }));

        Factory.MockMistakeClient
            .Setup(c => c.ReanalyzeMistakeItemAsync(
                It.IsAny<ReanalyzeMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new ReanalyzeMistakeItemResponse
            {
                Success = true,
                JobId = "job-1",
            }));

        var body = JsonContent.Create(new { teacherDescription = "test" });

        // Act
        var response = await Client.PostAsync("/api/mistake/item-1/reanalyze?studentId=student-1", body);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var responseBody = await response.Content.ReadAsStringAsync();
        responseBody.Should().Contain("job-1");
    }

    [Fact]
    public async Task Reanalyze_WithoutStudentId_Returns400()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var body = JsonContent.Create(new { teacherDescription = "test" });

        // Act
        var response = await Client.PostAsync("/api/mistake/item-1/reanalyze", body);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var responseBody = await response.Content.ReadAsStringAsync();
        responseBody.Should().Contain("缺少学生ID");
    }

    // ========== GET /api/mistake/reanalyze/jobs ==========

    [Fact]
    public async Task GetReanalyzeJobs_ReturnsJobs()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new GetReanalyzeJobsResponse { Success = true };
        grpcResponse.Jobs.Add(new ReanalyzeJobDto
        {
            JobId = "job-1",
            ItemId = "item-1",
            StudentId = "student-1",
            Status = ReanalyzeJobStatus.Completed,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetReanalyzeJobsAsync(
                It.IsAny<GetReanalyzeJobsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/reanalyze/jobs?ids=job-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("job-1");
        body.Should().Contain("\"success\":true");
    }

    // ========== GET /api/mistake/reanalyze/active-jobs ==========

    [Fact]
    public async Task GetActiveReanalyzeJobs_ReturnsJobs()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new GetActiveReanalyzeJobsResponse { Success = true };
        grpcResponse.Jobs.Add(new ReanalyzeJobDto
        {
            JobId = "job-1",
            ItemId = "item-1",
            StudentId = "student-1",
            Status = ReanalyzeJobStatus.Running,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetActiveReanalyzeJobsAsync(
                It.IsAny<GetActiveReanalyzeJobsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        // Act
        var response = await Client.GetAsync("/api/mistake/reanalyze/active-jobs");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("job-1");
        body.Should().Contain("\"success\":true");
    }

    // ========== POST /api/mistake/{id}/return ==========

    [Fact]
    public async Task ReturnMistake_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new MistakeItemDto
            {
                Id = "item-1",
                Subject = 1,
                SourceUploadId = "upload-1",
            }));

        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new BoolResponse { Success = true }));

        Factory.MockStudentClient
            .Setup(c => c.MarkUploadRecordAsReturnedAsync(
                It.IsAny<Ruoyu.Study.Student.Contract.Protos.MarkUploadRecordAsReturnedRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(new Ruoyu.Study.Student.Contract.Protos.BoolResponse { Success = true }));

        var body = JsonContent.Create(new { returnReason = "test reason" });

        // Act
        var response = await Client.PostAsync("/api/mistake/item-1/return?studentId=student-1", body);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseBody = await response.Content.ReadAsStringAsync();
        responseBody.Should().Contain("\"success\":true");
        responseBody.Should().Contain("退回成功");
    }
}
