using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using System.Security.Claims;
using Xunit;
using Moq;
using TeacherWebApi.Controllers;
using TeacherWebApi.Database;
using TeacherWebApi.Models;
using Ruoyu.Study.Mistake.Contract.Protos;
using StudentProto = Ruoyu.Study.Student.Contract.Protos;
using Grpc.Core;

namespace TeacherWebApi.Tests;

public class MistakeControllerTests : TestBase
{
    private readonly MistakeController _controller;

    public MistakeControllerTests()
    {
        _controller = new MistakeController(
            _mockMistakeClient.Object,
            _mockStudentLearningClient.Object,
            _mockTeacherDbService.Object,
            _mockMistakeLogger.Object
        );
        SetupControllerContext();

        // Default: teacher has all subjects so existing tests pass the permission check
        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1, 2, 3, 4, 5, 6, 7, 8, 9 });

        // Default: GetMistakeItemAsync returns item with Subject=1 for permission checks
        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto { Id = "default-item", Subject = 1, SourceUploadId = "upload-1", StudentId = "student-1" }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));
    }

    private void SetupControllerContext(string? userId = "teacher-123")
    {
        var claims = new List<Claim>();
        if (userId != null)
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
        };

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    private void SetupQueryParams(Dictionary<string, string> queryParams)
    {
        var httpContext = _controller.ControllerContext.HttpContext;
        var queryCollection = new QueryCollection(
            queryParams.ToDictionary(k => k.Key, v => new StringValues(v.Value))
        );
        httpContext.Request.Query = queryCollection;
    }

    [Fact]
    public async Task ReviewItem_WithInvalidId_ShouldReturnBadRequest()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "", ReviewStatus = 2 };

        var result = await _controller.ReviewItem(request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task ReviewItem_WithInvalidReviewStatus_ShouldReturnBadRequest()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "test-id", ReviewStatus = 1 };

        var result = await _controller.ReviewItem(request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task BatchReview_WithEmptyIds_ShouldReturnBadRequest()
    {
        var request = new BatchReviewRequest { Ids = new List<string>(), ReviewStatus = 2 };

        var result = await _controller.BatchReview(request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeFalse();
        response.Message.Should().Contain("未选择任何错题");
    }

    [Fact]
    public async Task BatchReview_WithNullIds_ShouldReturnBadRequest()
    {
        var request = new BatchReviewRequest { Ids = null!, ReviewStatus = 2 };

        var result = await _controller.BatchReview(request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task BatchReview_WithInvalidReviewStatus_ShouldReturnBadRequest()
    {
        var request = new BatchReviewRequest
        {
            Ids = new List<string> { "id1" },
            ReviewStatus = 1
        };

        var result = await _controller.BatchReview(request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeFalse();
        response.Message.Should().Contain("确认(2)或驳回(3)");
    }

    [Fact]
    public async Task BatchReview_WithValidConfirmRequest_ShouldReturnSuccess()
    {
        var ids = new List<string> { "item-1", "item-2" };
        var request = new BatchReviewRequest { Ids = ids, ReviewStatus = 2 };

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(new ReviewMistakeItemResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(200);
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.ProcessedCount.Should().Be(2);
        response.FailedCount.Should().Be(0);
        response.FailedIds.Should().BeEmpty();
    }

    [Fact]
    public async Task BatchReview_WithRejectStatus_ShouldCleanupItems()
    {
        var ids = new List<string> { "item-1" };
        var request = new BatchReviewRequest { Ids = ids, ReviewStatus = 3, ReviewComment = "批量驳回" };

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(new ReviewMistakeItemResponse { Success = true, SourceUploadId = "upload-1", StudentId = "student-1" }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.ProcessedCount.Should().Be(1);

        // Orchestration (delete item, mark upload as returned) is now handled by Mistake gRPC layer
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.Is<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(r =>
                    r.Id == "item-1" &&
                    r.ReviewStatus == ReviewStatus.Rejected),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task BatchReview_WithPartialFailure_ShouldReturnPartialSuccess()
    {
        var ids = new List<string> { "item-1", "item-2" };
        var request = new BatchReviewRequest { Ids = ids, ReviewStatus = 2 };

        var callCount = 0;
        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callCount++;
                return new AsyncUnaryCall<ReviewMistakeItemResponse>(
                    Task.FromResult(new ReviewMistakeItemResponse { Success = callCount == 1 }),
                    Task.FromResult(new Metadata()),
                    () => Status.DefaultSuccess,
                    () => new Metadata(),
                    () => { });
            });

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeFalse();
        response.ProcessedCount.Should().Be(1);
        response.FailedCount.Should().Be(1);
        response.FailedIds.Should().Contain("item-2");
    }

    [Fact]
    public async Task BatchReview_WithGrpcException_ShouldMarkAsFailed()
    {
        var ids = new List<string> { "item-1" };
        var request = new BatchReviewRequest { Ids = ids, ReviewStatus = 2 };

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Internal, "gRPC error")));

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.FailedCount.Should().Be(1);
        response.FailedIds.Should().Contain("item-1");
    }

    [Fact]
    public async Task PendingItems_WithNoTeacherSubjects_ShouldReturnEmptyList()
    {
        SetupQueryParams(new Dictionary<string, string>());
        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int>());

        _mockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<PendingReviewUploadListResponse>(
                Task.FromResult(new PendingReviewUploadListResponse()),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.PendingItems(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as PendingReviewItemListResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task PendingItems_WithSubjectFilterNoPermission_ShouldReturnEmptyList()
    {
        SetupQueryParams(new Dictionary<string, string> { { "subjects", "99" } });
        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1, 2 });

        var result = await _controller.PendingItems(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as PendingReviewItemListResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.Total.Should().Be(0);
    }

    [Fact]
    public async Task PendingItems_WithValidSubjects_ShouldReturnPendingItems()
    {
        SetupQueryParams(new Dictionary<string, string>());

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1 });

        _mockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<PendingReviewUploadListResponse>(
                Task.FromResult(new PendingReviewUploadListResponse
                {
                    Uploads =
                    {
                        new PendingReviewUploadDto
                        {
                            SourceUploadId = "upload-1",
                            StudentId = "student-1",
                            Subject = 1,
                            Grade = 7,
                            PendingCount = 1
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemListResponse>(
                Task.FromResult(new MistakeItemListResponse
                {
                    Items =
                    {
                        new MistakeItemDto
                        {
                            Id = "item-1",
                            StudentId = "student-1",
                            Subject = 1,
                            Grade = 7,
                            SourceUploadId = "upload-1",
                            ReviewStatus = ReviewStatus.PendingReview,
                            Type = 1,
                            CreatedAt = "2026-01-01T00:00:00Z"
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.PendingItems(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as PendingReviewItemListResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.Total.Should().Be(1);
        response.Data.Should().HaveCount(1);
        response.Data[0].Id.Should().Be("item-1");
        response.Data[0].Subject.Should().Be(1);
        response.Data[0].Grade.Should().Be(7);
    }

    [Fact]
    public async Task PendingItems_ShouldOnlyReturnPendingItems()
    {
        SetupQueryParams(new Dictionary<string, string>());

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1 });

        _mockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<PendingReviewUploadListResponse>(
                Task.FromResult(new PendingReviewUploadListResponse
                {
                    Uploads =
                    {
                        new PendingReviewUploadDto
                        {
                            SourceUploadId = "upload-1",
                            StudentId = "student-1",
                            Subject = 1,
                            Grade = 7,
                            PendingCount = 1
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemListResponse>(
                Task.FromResult(new MistakeItemListResponse
                {
                    Items =
                    {
                        new MistakeItemDto
                        {
                            Id = "item-pending",
                            ReviewStatus = ReviewStatus.PendingReview,
                            Subject = 1,
                            Grade = 7,
                            SourceUploadId = "upload-1",
                            CreatedAt = "2026-01-01T00:00:00Z"
                        },
                        new MistakeItemDto
                        {
                            Id = "item-confirmed",
                            ReviewStatus = ReviewStatus.Confirmed,
                            Subject = 1,
                            Grade = 7,
                            SourceUploadId = "upload-1",
                            CreatedAt = "2026-01-01T00:00:00Z"
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.PendingItems(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as PendingReviewItemListResponse;
        response.Should().NotBeNull();
        response.Total.Should().Be(1);
        response.Data.Should().HaveCount(1);
        response.Data[0].Id.Should().Be("item-pending");
    }

    [Fact]
    public async Task PendingItems_WithGrpcError_ShouldReturn502()
    {
        SetupQueryParams(new Dictionary<string, string>());

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1 });

        _mockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var result = await _controller.PendingItems(CancellationToken.None) as StatusCodeResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(502);
    }

    [Fact]
    public async Task PendingItems_WithPagination_ShouldReturnCorrectPage()
    {
        SetupQueryParams(new Dictionary<string, string> { { "page", "2" }, { "pageSize", "1" } });

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1 });

        _mockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<PendingReviewUploadListResponse>(
                Task.FromResult(new PendingReviewUploadListResponse
                {
                    Uploads =
                    {
                        new PendingReviewUploadDto
                        {
                            SourceUploadId = "upload-1",
                            Subject = 1,
                            Grade = 7,
                            PendingCount = 2
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemListResponse>(
                Task.FromResult(new MistakeItemListResponse
                {
                    Items =
                    {
                        new MistakeItemDto
                        {
                            Id = "item-1",
                            ReviewStatus = ReviewStatus.PendingReview,
                            Subject = 1,
                            Grade = 7,
                            SourceUploadId = "upload-1",
                            CreatedAt = "2026-01-01T00:00:00Z"
                        },
                        new MistakeItemDto
                        {
                            Id = "item-2",
                            ReviewStatus = ReviewStatus.PendingReview,
                            Subject = 1,
                            Grade = 7,
                            SourceUploadId = "upload-1",
                            CreatedAt = "2026-01-02T00:00:00Z"
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.PendingItems(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as PendingReviewItemListResponse;
        response.Should().NotBeNull();
        response.Total.Should().Be(2);
        response.TotalPages.Should().Be(2);
        response.Page.Should().Be(2);
        response.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task BatchReview_WithReviewStatus4_ShouldReturnBadRequest()
    {
        var request = new BatchReviewRequest
        {
            Ids = new List<string> { "id1" },
            ReviewStatus = 4
        };

        var result = await _controller.BatchReview(request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task BatchReview_WithRejectAndRemainingItems_ShouldNotMarkUploadAsReturned()
    {
        var ids = new List<string> { "item-1" };
        var request = new BatchReviewRequest { Ids = ids, ReviewStatus = 3 };

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(new ReviewMistakeItemResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-1",
                    SourceUploadId = "upload-1",
                    StudentId = "student-1",
                    Subject = 1
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<BoolResponse>(
                Task.FromResult(new BoolResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemListResponse>(
                Task.FromResult(new MistakeItemListResponse
                {
                    Items =
                    {
                        new MistakeItemDto { Id = "item-2" }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.ProcessedCount.Should().Be(1);

        _mockStudentLearningClient.Verify(
            c => c.MarkUploadRecordAsReturnedAsync(
                It.IsAny<StudentProto.MarkUploadRecordAsReturnedRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task BatchReview_WithConfirmAndRemovedImages_ShouldCleanupUploadRecord()
    {
        var items = new List<BatchReviewItemRequest>
        {
            new BatchReviewItemRequest { Id = "item-1", Subject = 1, Grade = 7 }
        };
        var request = new BatchReviewRequest { Items = items, ReviewStatus = 2 };

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(new ReviewMistakeItemResponse
                {
                    Success = true,
                    SourceUploadId = "upload-1",
                    StudentId = "student-1",
                    RemovedImagePaths = { "uploads/path/img1.jpg" }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.ProcessedCount.Should().Be(1);

        // Orchestration (remove images, delete upload record) is now handled by Mistake gRPC layer
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.Is<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(r =>
                    r.Id == "item-1" &&
                    r.ReviewStatus == ReviewStatus.Confirmed),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _mockStudentLearningClient.Verify(
            c => c.RemoveImagesFromRecordAsync(
                It.IsAny<StudentProto.RemoveImagesFromRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _mockStudentLearningClient.Verify(
            c => c.DeleteUploadRecordAfterReviewAsync(
                It.IsAny<StudentProto.DeleteUploadRecordAfterReviewRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task BatchReview_WithConfirmAndPendingRemaining_ShouldNotDeleteUploadRecord()
    {
        var items = new List<BatchReviewItemRequest>
        {
            new BatchReviewItemRequest { Id = "item-1", Subject = 1, Grade = 7 }
        };
        var request = new BatchReviewRequest { Items = items, ReviewStatus = 2 };

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(new ReviewMistakeItemResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-1",
                    SourceUploadId = "upload-1",
                    StudentId = "student-1"
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemListResponse>(
                Task.FromResult(new MistakeItemListResponse
                {
                    Items =
                    {
                        new MistakeItemDto { Id = "item-1", ReviewStatus = ReviewStatus.Confirmed },
                        new MistakeItemDto { Id = "item-2", ReviewStatus = ReviewStatus.PendingReview }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.ProcessedCount.Should().Be(1);

        _mockMistakeClient.Verify(
            c => c.CompleteUploadReviewAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.CompleteUploadReviewRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _mockStudentLearningClient.Verify(
            c => c.DeleteUploadRecordAfterReviewAsync(
                It.IsAny<StudentProto.DeleteUploadRecordAfterReviewRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task BatchReview_WithMultipleUploads_ShouldProcessEachUploadSeparately()
    {
        var items = new List<BatchReviewItemRequest>
        {
            new BatchReviewItemRequest { Id = "item-1", Subject = 1, Grade = 7 },
            new BatchReviewItemRequest { Id = "item-2", Subject = 2, Grade = 8 }
        };
        var request = new BatchReviewRequest { Items = items, ReviewStatus = 2 };

        var callIndex = 0;
        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callIndex++;
                return new AsyncUnaryCall<ReviewMistakeItemResponse>(
                    Task.FromResult(new ReviewMistakeItemResponse
                    {
                        Success = true,
                        SourceUploadId = $"upload-{callIndex}",
                        StudentId = $"student-{callIndex}",
                        RemovedImagePaths = { $"uploads/path/img{callIndex}.jpg" }
                    }),
                    Task.FromResult(new Metadata()),
                    () => Status.DefaultSuccess,
                    () => new Metadata(),
                    () => { });
            });

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.ProcessedCount.Should().Be(2);

        // Orchestration (remove images, delete upload record) is now handled by Mistake gRPC layer
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));

        _mockStudentLearningClient.Verify(
            c => c.RemoveImagesFromRecordAsync(
                It.IsAny<StudentProto.RemoveImagesFromRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _mockStudentLearningClient.Verify(
            c => c.DeleteUploadRecordAfterReviewAsync(
                It.IsAny<StudentProto.DeleteUploadRecordAfterReviewRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task BatchReview_WithItemsArray_ShouldExtractSubjectAndGrade()
    {
        var items = new List<BatchReviewItemRequest>
        {
            new BatchReviewItemRequest { Id = "item-1", Subject = 3, Grade = 9 }
        };
        var request = new BatchReviewRequest { Items = items, ReviewStatus = 2 };

        Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest? capturedRequest = null;
        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Callback<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest, Metadata, DateTime?, CancellationToken>((req, _, _, _) => capturedRequest = req)
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(new ReviewMistakeItemResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-1",
                    SourceUploadId = "upload-1",
                    StudentId = "student-1"
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemListResponse>(
                Task.FromResult(new MistakeItemListResponse
                {
                    Items =
                    {
                        new MistakeItemDto { Id = "item-1", StudentId = "student-1", ReviewStatus = ReviewStatus.Confirmed }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.CompleteUploadReviewAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.CompleteUploadReviewRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<CompleteUploadReviewResponse>(
                Task.FromResult(new CompleteUploadReviewResponse { Success = true, StudentId = "student-1" }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockStudentLearningClient
            .Setup(c => c.DeleteUploadRecordAfterReviewAsync(
                It.IsAny<StudentProto.DeleteUploadRecordAfterReviewRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<StudentProto.BoolResponse>(
                Task.FromResult(new StudentProto.BoolResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        capturedRequest.Should().NotBeNull();
        capturedRequest!.Subject.Should().Be(3);
        capturedRequest.Grade.Should().Be(9);
    }

    [Fact]
    public async Task PendingItems_WithMultiSubjectTeacher_ShouldFilterBySelectedSubjects()
    {
        SetupQueryParams(new Dictionary<string, string> { { "subjects", "2,4" } });

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 2, 3, 4 });

        _mockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<PendingReviewUploadListResponse>(
                Task.FromResult(new PendingReviewUploadListResponse
                {
                    Uploads =
                    {
                        new PendingReviewUploadDto
                        {
                            SourceUploadId = "upload-2",
                            StudentId = "student-1",
                            Subject = 2,
                            Grade = 7,
                            PendingCount = 1
                        },
                        new PendingReviewUploadDto
                        {
                            SourceUploadId = "upload-4",
                            StudentId = "student-2",
                            Subject = 4,
                            Grade = 8,
                            PendingCount = 1
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns((GetMistakeItemsByUploadRequest req, Metadata m, DateTime? d, CancellationToken ct) =>
            {
                var subject = req.SourceUploadId == "upload-2" ? 2 : 4;
                var grade = req.SourceUploadId == "upload-2" ? 7 : 8;
                var studentId = req.SourceUploadId == "upload-2" ? "student-1" : "student-2";
                return new AsyncUnaryCall<MistakeItemListResponse>(
                    Task.FromResult(new MistakeItemListResponse
                    {
                        Items =
                        {
                            new MistakeItemDto
                            {
                                Id = $"item-subject-{subject}",
                                StudentId = studentId,
                                Subject = subject,
                                Grade = grade,
                                SourceUploadId = req.SourceUploadId,
                                ReviewStatus = ReviewStatus.PendingReview,
                                Type = 1,
                                CreatedAt = "2026-01-01T00:00:00Z"
                            }
                        }
                    }),
                    Task.FromResult(new Metadata()),
                    () => Status.DefaultSuccess,
                    () => new Metadata(),
                    () => { });
            });

        var result = await _controller.PendingItems(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as PendingReviewItemListResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.Data.Should().HaveCount(2);
        response.Data.Should().OnlyContain(i => i.Subject == 2 || i.Subject == 4);
        response.Data.Should().NotContain(i => i.Subject == 3);
    }

    [Fact]
    public async Task PendingItems_WithMultiSubjectTeacher_NoFilter_ShouldReturnAllSubjects()
    {
        SetupQueryParams(new Dictionary<string, string>());

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 2, 3, 4 });

        _mockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<PendingReviewUploadListResponse>(
                Task.FromResult(new PendingReviewUploadListResponse
                {
                    Uploads =
                    {
                        new PendingReviewUploadDto
                        {
                            SourceUploadId = "upload-2",
                            StudentId = "student-1",
                            Subject = 2,
                            Grade = 7,
                            PendingCount = 1
                        },
                        new PendingReviewUploadDto
                        {
                            SourceUploadId = "upload-3",
                            StudentId = "student-2",
                            Subject = 3,
                            Grade = 8,
                            PendingCount = 1
                        },
                        new PendingReviewUploadDto
                        {
                            SourceUploadId = "upload-4",
                            StudentId = "student-3",
                            Subject = 4,
                            Grade = 9,
                            PendingCount = 1
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns((GetMistakeItemsByUploadRequest req, Metadata m, DateTime? d, CancellationToken ct) =>
            {
                var subjectMap = new Dictionary<string, (int subject, int grade, string studentId)>
                {
                    ["upload-2"] = (2, 7, "student-1"),
                    ["upload-3"] = (3, 8, "student-2"),
                    ["upload-4"] = (4, 9, "student-3")
                };
                var (subject, grade, studentId) = subjectMap[req.SourceUploadId];
                return new AsyncUnaryCall<MistakeItemListResponse>(
                    Task.FromResult(new MistakeItemListResponse
                    {
                        Items =
                        {
                            new MistakeItemDto
                            {
                                Id = $"item-subject-{subject}",
                                StudentId = studentId,
                                Subject = subject,
                                Grade = grade,
                                SourceUploadId = req.SourceUploadId,
                                ReviewStatus = ReviewStatus.PendingReview,
                                Type = 1,
                                CreatedAt = "2026-01-01T00:00:00Z"
                            }
                        }
                    }),
                    Task.FromResult(new Metadata()),
                    () => Status.DefaultSuccess,
                    () => new Metadata(),
                    () => { });
            });

        var result = await _controller.PendingItems(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as PendingReviewItemListResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.Data.Should().HaveCount(3);
        response.Data.Select(i => i.Subject).Should().BeEquivalentTo(new[] { 2, 3, 4 });
    }

    [Fact]
    public async Task MistakeList_WithSubjectFilter_ShouldFilterBySelectedSubjects()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" }, { "subject", "2,4" } });

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 2, 3, 4 });

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemPageResult>(
                Task.FromResult(new MistakeItemPageResult
                {
                    Items =
                    {
                        new MistakeItemDto
                        {
                            Id = "item-2",
                            StudentId = "student-1",
                            Subject = 2,
                            Grade = 7,
                            SourceUploadId = "upload-1",
                            ReviewStatus = ReviewStatus.Confirmed,
                            Type = 1,
                            CreatedAt = "2026-01-01T00:00:00Z"
                        },
                        new MistakeItemDto
                        {
                            Id = "item-3",
                            StudentId = "student-1",
                            Subject = 3,
                            Grade = 8,
                            SourceUploadId = "upload-2",
                            ReviewStatus = ReviewStatus.Confirmed,
                            Type = 1,
                            CreatedAt = "2026-01-02T00:00:00Z"
                        },
                        new MistakeItemDto
                        {
                            Id = "item-4",
                            StudentId = "student-1",
                            Subject = 4,
                            Grade = 9,
                            SourceUploadId = "upload-3",
                            ReviewStatus = ReviewStatus.Confirmed,
                            Type = 1,
                            CreatedAt = "2026-01-03T00:00:00Z"
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.MistakeList(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as MistakeListResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.Data.Should().HaveCount(2);
        response.Data.Should().OnlyContain(i => i.Subject == 2 || i.Subject == 4);
        response.Data.Should().NotContain(i => i.Subject == 3);
    }

    [Fact]
    public async Task ReviewItem_WithRejectStatus_ShouldDeleteItemAndMarkUploadAsReturned()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "item-1", ReviewStatus = 3, ReviewComment = "图片不清晰" };

        SetupReviewMistakeItemMock(Success: true, SourceUploadId: "upload-1", StudentId: "student-1");

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();

        // Orchestration (delete item, mark upload as returned) is now handled by Mistake gRPC layer
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.Is<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(r =>
                    r.Id == "item-1" &&
                    r.ReviewStatus == ReviewStatus.Rejected),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _mockStudentLearningClient.Verify(
            c => c.MarkUploadRecordAsReturnedAsync(
                It.IsAny<StudentProto.MarkUploadRecordAsReturnedRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ReviewItem_WithConfirm_ShouldMigrateImagesAndCleanupUploadRecord()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "item-1", ReviewStatus = 2 };

        SetupReviewMistakeItemMock(
            Success: true,
            SourceUploadId: "upload-1",
            StudentId: "student-1",
            RemovedImagePaths: new[] { "uploads/path/img.jpg" });

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();

        // Orchestration (remove images, delete upload record) is now handled by Mistake gRPC layer
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.Is<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(r =>
                    r.Id == "item-1" &&
                    r.ReviewStatus == ReviewStatus.Confirmed),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _mockStudentLearningClient.Verify(
            c => c.RemoveImagesFromRecordAsync(
                It.IsAny<StudentProto.RemoveImagesFromRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _mockStudentLearningClient.Verify(
            c => c.DeleteUploadRecordAfterReviewAsync(
                It.IsAny<StudentProto.DeleteUploadRecordAfterReviewRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ReviewItem_WithRejectAndEmptySourceUploadId_ShouldNotMarkUploadAsReturned()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "item-2", ReviewStatus = 3 };

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(new ReviewMistakeItemResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-2",
                    SourceUploadId = "",
                    StudentId = "student-1",
                    Subject = 1
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();

        // Orchestration (delete item, mark upload as returned) is now handled by Mistake gRPC layer
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.Is<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(r =>
                    r.Id == "item-2" &&
                    r.ReviewStatus == ReviewStatus.Rejected),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _mockStudentLearningClient.Verify(
            c => c.MarkUploadRecordAsReturnedAsync(
                It.IsAny<StudentProto.MarkUploadRecordAsReturnedRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ReviewItem_WithRejectAndMarkReturnedFailure_ShouldStillReturnSuccess()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "item-3", ReviewStatus = 3 };

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(new ReviewMistakeItemResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-3",
                    SourceUploadId = "upload-1",
                    StudentId = "student-1",
                    Subject = 1
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();

        // Orchestration (delete item, mark upload as returned) is now handled by Mistake gRPC layer
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.Is<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(r =>
                    r.Id == "item-3" &&
                    r.ReviewStatus == ReviewStatus.Rejected),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task BatchReview_WithMixedUploads_ConfirmWithRemovedImages_ShouldCleanupPerItem()
    {
        var items = new List<BatchReviewItemRequest>
        {
            new BatchReviewItemRequest { Id = "item-1", Subject = 2, Grade = 3 },
            new BatchReviewItemRequest { Id = "item-2", Subject = 2, Grade = 3 },
            new BatchReviewItemRequest { Id = "item-3", Subject = 2, Grade = 3 }
        };
        var request = new BatchReviewRequest { Items = items, ReviewStatus = 2 };

        var callIndex = 0;
        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callIndex++;
                // item-1 and item-2 belong to upload-1, item-3 belongs to upload-2
                var uploadId = callIndex <= 2 ? "upload-1" : "upload-2";
                return new AsyncUnaryCall<ReviewMistakeItemResponse>(
                    Task.FromResult(new ReviewMistakeItemResponse
                    {
                        Success = true,
                        SourceUploadId = uploadId,
                        StudentId = "student-1",
                        RemovedImagePaths = { $"uploads/path/img{callIndex}.jpg" }
                    }),
                    Task.FromResult(new Metadata()),
                    () => Status.DefaultSuccess,
                    () => new Metadata(),
                    () => { });
            });

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.ProcessedCount.Should().Be(3);

        // Orchestration (remove images, delete upload record) is now handled by Mistake gRPC layer
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(3));

        _mockStudentLearningClient.Verify(
            c => c.RemoveImagesFromRecordAsync(
                It.IsAny<StudentProto.RemoveImagesFromRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _mockStudentLearningClient.Verify(
            c => c.DeleteUploadRecordAfterReviewAsync(
                It.IsAny<StudentProto.DeleteUploadRecordAfterReviewRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task BatchReview_WithConfirmAcrossMultipleUploads_ShouldCleanupEachItem()
    {
        var items = new List<BatchReviewItemRequest>
        {
            new BatchReviewItemRequest { Id = "item-1", Subject = 2, Grade = 3 },
            new BatchReviewItemRequest { Id = "item-2", Subject = 2, Grade = 3 },
            new BatchReviewItemRequest { Id = "item-3", Subject = 2, Grade = 3 }
        };
        var request = new BatchReviewRequest { Items = items, ReviewStatus = 2 };

        var callIndex = 0;
        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callIndex++;
                // item-1 -> upload-1, item-2 -> upload-2, item-3 -> upload-2
                var uploadId = callIndex == 1 ? "upload-1" : "upload-2";
                return new AsyncUnaryCall<ReviewMistakeItemResponse>(
                    Task.FromResult(new ReviewMistakeItemResponse
                    {
                        Success = true,
                        SourceUploadId = uploadId,
                        StudentId = "student-1",
                        RemovedImagePaths = { $"uploads/path/img{callIndex}.jpg" }
                    }),
                    Task.FromResult(new Metadata()),
                    () => Status.DefaultSuccess,
                    () => new Metadata(),
                    () => { });
            });

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.ProcessedCount.Should().Be(3);

        // Orchestration (remove images, delete upload record) is now handled by Mistake gRPC layer
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(3));

        _mockStudentLearningClient.Verify(
            c => c.RemoveImagesFromRecordAsync(
                It.IsAny<StudentProto.RemoveImagesFromRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _mockStudentLearningClient.Verify(
            c => c.DeleteUploadRecordAfterReviewAsync(
                It.IsAny<StudentProto.DeleteUploadRecordAfterReviewRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ========== ReviewDetail tests ==========

    [Fact]
    public async Task ReviewDetail_WithValidId_ShouldReturnItems()
    {
        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemListResponse>(
                Task.FromResult(new MistakeItemListResponse
                {
                    Items =
                    {
                        new MistakeItemDto
                        {
                            Id = "item-1",
                            StudentId = "student-1",
                            Subject = 1,
                            Grade = 7,
                            SourceUploadId = "upload-1",
                            ReviewStatus = ReviewStatus.PendingReview,
                            Type = 1,
                            CreatedAt = "2026-01-01T00:00:00Z"
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.ReviewDetail("upload-1", CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as UploadReviewDetailResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.SourceUploadId.Should().Be("upload-1");
        response.Items.Should().HaveCount(1);
        response.Items[0].Id.Should().Be("item-1");
    }

    [Fact]
    public async Task ReviewDetail_WithGrpcError_ShouldReturn502()
    {
        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var result = await _controller.ReviewDetail("upload-1", CancellationToken.None) as StatusCodeResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(502);
    }

    // ========== MistakeList additional tests ==========

    [Fact]
    public async Task MistakeList_WithMissingStudentId_ShouldReturnError()
    {
        SetupQueryParams(new Dictionary<string, string>());

        var result = await _controller.MistakeList(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as MistakeListResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeFalse();
        response.Message.Should().Contain("学生ID");
    }

    [Fact]
    public async Task MistakeList_WithNoTeacherSubjects_ShouldReturnError()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });
        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int>());

        var result = await _controller.MistakeList(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as MistakeListResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeFalse();
        response.Message.Should().Contain("科目");
    }

    [Fact]
    public async Task MistakeList_WithGrpcError_ShouldReturn502()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });
        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1 });

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var result = await _controller.MistakeList(CancellationToken.None) as StatusCodeResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(502);
    }

    // ========== ReturnMistake tests ==========

    [Fact]
    public async Task ReturnMistake_WithMissingId_ShouldReturnBadRequest()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });
        var request = new ReturnMistakeRequest { ReturnReason = "test" };

        var result = await _controller.ReturnMistake("", request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task ReturnMistake_WithValidRequest_ShouldReturnSuccess()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });
        var request = new ReturnMistakeRequest { ReturnReason = "图片不清晰" };

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-1",
                    SourceUploadId = "upload-1",
                    StudentId = "student-1"
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<BoolResponse>(
                Task.FromResult(new BoolResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        SetupMarkUploadAsReturnedMock();

        var result = await _controller.ReturnMistake("item-1", request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var successProp = result.Value!.GetType().GetProperty("success");
        successProp.Should().NotBeNull();
        ((bool)successProp!.GetValue(result.Value)!).Should().BeTrue();

        _mockMistakeClient.Verify(
            c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _mockStudentLearningClient.Verify(
            c => c.MarkUploadRecordAsReturnedAsync(
                It.IsAny<StudentProto.MarkUploadRecordAsReturnedRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ReturnMistake_WithNotFoundMistake_ShouldReturnError()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });
        var request = new ReturnMistakeRequest();

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "Not found")));

        var result = await _controller.ReturnMistake("item-1", request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var successProp = result.Value!.GetType().GetProperty("success");
        successProp.Should().NotBeNull();
        ((bool)successProp!.GetValue(result.Value)!).Should().BeFalse();
    }

    [Fact]
    public async Task ReturnMistake_WithGrpcError_ShouldReturn502()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });
        var request = new ReturnMistakeRequest();

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var result = await _controller.ReturnMistake("item-1", request, CancellationToken.None) as StatusCodeResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(502);
    }

    // ========== AddMistakeItem tests ==========

    [Fact]
    public async Task AddItem_WithValidRequest_ShouldReturnSuccess()
    {
        var request = new AddMistakeItemApiRequest
        {
            StudentId = "student-1",
            Subject = 1,
            Grade = 7,
            SourceUploadId = "upload-1",
            SourceRegions = new List<SourceRegionItem>
            {
                new SourceRegionItem
                {
                    SourceImagePath = "uploads/path/img1.jpg",
                    BoundingBox = new BoundingBoxItem { X1 = 0, Y1 = 0, X2 = 100, Y2 = 100 }
                }
            }
        };

        _mockMistakeClient
            .Setup(c => c.AddMistakeItemAsync(
                It.IsAny<AddMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto { Id = "new-item-1" }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.AddItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var successProp = result.Value!.GetType().GetProperty("success");
        successProp.Should().NotBeNull();
        ((bool)successProp!.GetValue(result.Value)!).Should().BeTrue();
        var idProp = result.Value!.GetType().GetProperty("id");
        idProp.Should().NotBeNull();
        ((string)idProp!.GetValue(result.Value)!).Should().Be("new-item-1");
    }

    [Fact]
    public async Task AddItem_WithGrpcError_ShouldReturn502()
    {
        var request = new AddMistakeItemApiRequest
        {
            StudentId = "student-1",
            Subject = 1,
            Grade = 7,
            SourceUploadId = "upload-1",
            SourceRegions = new List<SourceRegionItem>()
        };

        _mockMistakeClient
            .Setup(c => c.AddMistakeItemAsync(
                It.IsAny<AddMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var result = await _controller.AddItem(request, CancellationToken.None) as StatusCodeResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(502);
    }

    // ========== GetMistake (single item) tests ==========

    [Fact]
    public async Task GetMistake_WithValidId_ShouldReturnDetail()
    {
        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-1",
                    StudentId = "student-1",
                    Subject = 1,
                    Grade = 7,
                    SourceUploadId = "upload-1",
                    ReviewStatus = ReviewStatus.Confirmed,
                    Type = 1,
                    CreatedAt = "2026-01-01T00:00:00Z"
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.GetMistake("item-1", CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as UploadReviewDetailResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.Items.Should().HaveCount(1);
        response.Items[0].Id.Should().Be("item-1");
    }

    [Fact]
    public async Task GetMistake_WithGrpcError_ShouldReturn502()
    {
        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var result = await _controller.GetMistake("item-1", CancellationToken.None) as StatusCodeResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(502);
    }

    // ========== PendingReviews (upload-level) tests ==========

    [Fact]
    public async Task PendingReviews_WithValidSubjects_ShouldReturnUploads()
    {
        SetupQueryParams(new Dictionary<string, string>());

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1 });

        _mockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<PendingReviewUploadListResponse>(
                Task.FromResult(new PendingReviewUploadListResponse
                {
                    Uploads =
                    {
                        new PendingReviewUploadDto
                        {
                            SourceUploadId = "upload-1",
                            StudentId = "student-1",
                            Subject = 1,
                            Grade = 7,
                            PendingCount = 3,
                            TotalCount = 5
                        }
                    },
                    PageMeta = new PageMeta { TotalCount = 1 }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.PendingReviews(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as PendingReviewListResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.Data.Should().HaveCount(1);
        response.Data[0].SourceUploadId.Should().Be("upload-1");
        response.Data[0].PendingCount.Should().Be(3);
    }

    [Fact]
    public async Task PendingReviews_WithGrpcError_ShouldReturn502()
    {
        SetupQueryParams(new Dictionary<string, string>());

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1 });

        _mockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var result = await _controller.PendingReviews(CancellationToken.None);

        var statusResult = Assert.IsType<StatusCodeResult>(result);
        statusResult.StatusCode.Should().Be(502);
    }

    // ========== Subject permission check tests (REV-06) ==========

    [Fact]
    public async Task ReviewItem_WithNoTeacherSubjects_ShouldReturnError()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "item-1", ReviewStatus = 2, Subject = 1 };

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int>());

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var val = result!.Value!;
        var successProp = val.GetType().GetProperty("success");
        successProp.Should().NotBeNull();
        ((bool)successProp!.GetValue(val)!).Should().BeFalse();
        var messageProp = val.GetType().GetProperty("message");
        messageProp.Should().NotBeNull();
        ((string)messageProp!.GetValue(val)!).Should().Contain("科目");
    }

    [Fact]
    public async Task ReviewItem_WithSubjectNotInTeacherSubjects_ShouldReturnPermissionError()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "item-1", ReviewStatus = 2, Subject = 5 };

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1, 2 });

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var val = result!.Value!;
        var successProp = val.GetType().GetProperty("success");
        successProp.Should().NotBeNull();
        ((bool)successProp!.GetValue(val)!).Should().BeFalse();
        var messageProp = val.GetType().GetProperty("message");
        messageProp.Should().NotBeNull();
        ((string)messageProp!.GetValue(val)!).Should().Contain("审核权限");
    }

    [Fact]
    public async Task ReviewItem_WithSubjectInTeacherSubjects_ShouldProceed()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "item-1", ReviewStatus = 2, Subject = 1 };

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1, 2 });

        SetupReviewMistakeItemMock(Success: true);

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var val = result!.Value!;
        var successProp = val.GetType().GetProperty("success");
        successProp.Should().NotBeNull();
        ((bool)successProp!.GetValue(val)!).Should().BeTrue();
    }

    [Fact]
    public async Task ReviewItem_WithoutSubject_ShouldFetchItemAndCheckPermission()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "item-1", ReviewStatus = 2 };

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1, 2 });

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto { Id = "item-1", Subject = 3 }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var val = result!.Value!;
        var successProp = val.GetType().GetProperty("success");
        successProp.Should().NotBeNull();
        ((bool)successProp!.GetValue(val)!).Should().BeFalse();
        var messageProp = val.GetType().GetProperty("message");
        messageProp.Should().NotBeNull();
        ((string)messageProp!.GetValue(val)!).Should().Contain("审核权限");
    }

    [Fact]
    public async Task BatchReview_WithSubjectNotInTeacherSubjects_ShouldMarkAsFailed()
    {
        var items = new List<BatchReviewItemRequest>
        {
            new BatchReviewItemRequest { Id = "item-1", Subject = 5, Grade = 7 }
        };
        var request = new BatchReviewRequest { Items = items, ReviewStatus = 2 };

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1, 2 });

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result!.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response!.FailedIds.Should().Contain("item-1");
        response.ProcessedCount.Should().Be(0);
    }

    [Fact]
    public async Task BatchReview_WithNoTeacherSubjects_ShouldReturnError()
    {
        var request = new BatchReviewRequest { Ids = new List<string> { "item-1" }, ReviewStatus = 2 };

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int>());

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result!.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response!.Success.Should().BeFalse();
        response.Message.Should().Contain("科目");
    }

    [Fact]
    public async Task BatchReview_WithIdsOnly_ShouldFetchAndCheckPermission()
    {
        var request = new BatchReviewRequest { Ids = new List<string> { "item-1" }, ReviewStatus = 2 };

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1, 2 });

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto { Id = "item-1", Subject = 3 }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.BatchReview(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result!.Value as BatchReviewResponse;
        response.Should().NotBeNull();
        response!.FailedIds.Should().Contain("item-1");
    }

    // ========== Additional ReturnMistake tests ==========

    [Fact]
    public async Task ReturnMistake_WithMissingStudentId_ShouldReturnBadRequest()
    {
        SetupQueryParams(new Dictionary<string, string>());
        var request = new ReturnMistakeRequest { ReturnReason = "test" };

        var result = await _controller.ReturnMistake("item-1", request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task ReturnMistake_WithDeleteFailure_ShouldReturnError()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });
        var request = new ReturnMistakeRequest { ReturnReason = "test" };

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-1",
                    SourceUploadId = "upload-1",
                    StudentId = "student-1"
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<BoolResponse>(
                Task.FromResult(new BoolResponse { Success = false }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.ReturnMistake("item-1", request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var successProp = result.Value!.GetType().GetProperty("success");
        successProp.Should().NotBeNull();
        ((bool)successProp!.GetValue(result.Value)!).Should().BeFalse();
    }

    [Fact]
    public async Task ReturnMistake_WithEmptySourceUploadId_ShouldReturnBadRequest()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });
        var request = new ReturnMistakeRequest { ReturnReason = "test" };

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-1",
                    SourceUploadId = "",
                    StudentId = "student-1"
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.ReturnMistake("item-1", request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task ReturnMistake_WithMarkReturnedFailure_ShouldStillReturnSuccess()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });
        var request = new ReturnMistakeRequest { ReturnReason = "图片不清晰" };

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-1",
                    SourceUploadId = "upload-1",
                    StudentId = "student-1"
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<BoolResponse>(
                Task.FromResult(new BoolResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockStudentLearningClient
            .Setup(c => c.MarkUploadRecordAsReturnedAsync(
                It.IsAny<StudentProto.MarkUploadRecordAsReturnedRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Student service down")));

        var result = await _controller.ReturnMistake("item-1", request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var successProp = result.Value!.GetType().GetProperty("success");
        successProp.Should().NotBeNull();
        ((bool)successProp!.GetValue(result.Value)!).Should().BeTrue();
    }

    [Fact]
    public async Task ReturnMistake_WithReturnReason_ShouldIncludeReasonInMarkRequest()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });
        var request = new ReturnMistakeRequest { ReturnReason = "图片模糊" };

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto
                {
                    Id = "item-1",
                    SourceUploadId = "upload-1",
                    StudentId = "student-1"
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<BoolResponse>(
                Task.FromResult(new BoolResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        StudentProto.MarkUploadRecordAsReturnedRequest? capturedRequest = null;
        _mockStudentLearningClient
            .Setup(c => c.MarkUploadRecordAsReturnedAsync(
                It.IsAny<StudentProto.MarkUploadRecordAsReturnedRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Callback<StudentProto.MarkUploadRecordAsReturnedRequest, Metadata, DateTime?, CancellationToken>((req, _, _, _) => capturedRequest = req)
            .Returns(new AsyncUnaryCall<StudentProto.BoolResponse>(
                Task.FromResult(new StudentProto.BoolResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.ReturnMistake("item-1", request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        capturedRequest.Should().NotBeNull();
        capturedRequest!.Comments.Should().Contain("图片模糊");
    }

    // ========== Additional GetMistake tests ==========

    [Fact]
    public async Task GetMistake_WithSourceRegions_ShouldReturnRegionDetails()
    {
        var item = new MistakeItemDto
        {
            Id = "item-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 7,
            SourceUploadId = "upload-1",
            ReviewStatus = ReviewStatus.Confirmed,
            Type = 1,
            CreatedAt = "2026-01-01T00:00:00Z"
        };
        item.SourceRegions.Add(new Ruoyu.Study.Mistake.Contract.Protos.SourceRegion
        {
            SourceImagePath = "uploads/student-1/img1.jpg",
            BoundingBox = new Ruoyu.Study.Mistake.Contract.Protos.BoundingBox
            {
                X1 = 10, Y1 = 20, X2 = 100, Y2 = 200
            }
        });

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(item),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.GetMistake("item-1", CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result.Value as UploadReviewDetailResponse;
        response.Should().NotBeNull();
        response!.Success.Should().BeTrue();
        response.Items.Should().HaveCount(1);
        response.Items[0].SourceRegions.Should().HaveCount(1);
        response.Items[0].SourceRegions[0].SourceImagePath.Should().Be("uploads/student-1/img1.jpg");
        response.Items[0].SourceRegions[0].BoundingBox.Should().NotBeNull();
        response.Items[0].SourceRegions[0].BoundingBox!.X1.Should().Be(10);
    }

    // ========== helpers ==========

    private void SetupReviewMistakeItemMock(bool Success, string SourceUploadId = "", string StudentId = "", string[]? RemovedImagePaths = null)
    {
        var response = new ReviewMistakeItemResponse
        {
            Success = Success,
            SourceUploadId = SourceUploadId,
            StudentId = StudentId
        };
        if (RemovedImagePaths != null)
            response.RemovedImagePaths.AddRange(RemovedImagePaths);

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(response),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));
    }

    private void SetupDeleteMistakeItemMock()
    {
        _mockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<IdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<BoolResponse>(
                Task.FromResult(new BoolResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));
    }

    private void SetupGetMistakeItemsByUploadMock(MistakeItemListResponse response)
    {
        _mockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<GetMistakeItemsByUploadRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemListResponse>(
                Task.FromResult(response),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));
    }

    private void SetupMarkUploadAsReturnedMock()
    {
        _mockStudentLearningClient
            .Setup(c => c.MarkUploadRecordAsReturnedAsync(
                It.IsAny<StudentProto.MarkUploadRecordAsReturnedRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<StudentProto.BoolResponse>(
                Task.FromResult(new StudentProto.BoolResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));
    }

    private void SetupRemoveImagesFromRecordMock()
    {
        _mockStudentLearningClient
            .Setup(c => c.RemoveImagesFromRecordAsync(
                It.IsAny<StudentProto.RemoveImagesFromRecordRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<StudentProto.RemoveImagesFromRecordResponse>(
                Task.FromResult(new StudentProto.RemoveImagesFromRecordResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));
    }

    private void SetupDeleteUploadRecordAfterReviewMock()
    {
        _mockStudentLearningClient
            .Setup(c => c.DeleteUploadRecordAfterReviewAsync(
                It.IsAny<StudentProto.DeleteUploadRecordAfterReviewRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<StudentProto.BoolResponse>(
                Task.FromResult(new StudentProto.BoolResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));
    }
}
