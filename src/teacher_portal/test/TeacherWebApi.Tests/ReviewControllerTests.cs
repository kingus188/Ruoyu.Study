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

/// <summary>
/// 审核编排逻辑 UT：覆盖 ReviewItem + 完成审核、多学科筛选查询参数校验。
/// 审核编排逻辑位于 TeacherWebApi.Controllers.MistakeController。
/// </summary>
public class ReviewControllerTests : TestBase
{
    private readonly MistakeController _controller;

    public ReviewControllerTests()
    {
        _controller = new MistakeController(
            _mockMistakeClient.Object,
            _mockStudentLearningClient.Object,
            _mockTeacherDbService.Object,
            _mockMistakeLogger.Object
        );
        SetupControllerContext();

        // Default: teacher has all subjects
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

    // ============================================================
    // ReviewItem 审核编排逻辑
    // ============================================================

    [Fact]
    public async Task ReviewItem_WithConfirmStatus_ShouldCallReviewMistakeItemWithConfirmed()
    {
        var request = new Models.ReviewMistakeItemRequest
        {
            Id = "item-1",
            ReviewStatus = 2,
            Subject = 1,
            ReviewComment = "确认正确"
        };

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

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.Is<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(r =>
                    r.Id == "item-1" &&
                    r.ReviewStatus == ReviewStatus.Confirmed &&
                    r.ReviewComment == "确认正确"),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ReviewItem_WithRejectStatus_ShouldCallReviewMistakeItemWithRejected()
    {
        var request = new Models.ReviewMistakeItemRequest
        {
            Id = "item-1",
            ReviewStatus = 3,
            Subject = 1,
            ReviewComment = "图片模糊"
        };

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

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.Is<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(r =>
                    r.ReviewStatus == ReviewStatus.Rejected),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ReviewItem_WhenGrpcReturnsFailure_ShouldReturnErrorMessage()
    {
        var request = new Models.ReviewMistakeItemRequest
        {
            Id = "item-1",
            ReviewStatus = 2,
            Subject = 1
        };

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(new ReviewMistakeItemResponse { Success = false, ErrorMessage = "Item not found" }),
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
    }

    [Fact]
    public async Task ReviewItem_WhenGrpcThrowsRpcException_ShouldReturn502()
    {
        var request = new Models.ReviewMistakeItemRequest
        {
            Id = "item-1",
            ReviewStatus = 2,
            Subject = 1
        };

        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var result = await _controller.ReviewItem(request, CancellationToken.None) as StatusCodeResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(502);
    }

    [Fact]
    public async Task ReviewItem_WithSubjectAndGrade_ShouldPassToGrpcRequest()
    {
        var request = new Models.ReviewMistakeItemRequest
        {
            Id = "item-1",
            ReviewStatus = 2,
            Subject = 3,
            Grade = 9
        };

        Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest? captured = null;
        _mockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Callback<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest, Metadata, DateTime?, CancellationToken>((r, _, _, _) => captured = r)
            .Returns(new AsyncUnaryCall<ReviewMistakeItemResponse>(
                Task.FromResult(new ReviewMistakeItemResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        captured.Should().NotBeNull();
        captured!.Subject.Should().Be(3);
        captured.Grade.Should().Be(9);
    }

    // ============================================================
    // 多学科筛选查询参数校验
    // ============================================================

    [Fact]
    public async Task PendingItems_WithInvalidSubjectStrings_ShouldFilterOutInvalidValues()
    {
        // subjects 参数包含非数字值，应被过滤掉
        SetupQueryParams(new Dictionary<string, string> { { "subjects", "abc,2,xyz" } });

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 2, 3 });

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
        // 只有有效的科目 2 被保留
        _mockMistakeClient.Verify(c => c.GetPendingReviewUploadsAsync(
            It.Is<GetPendingReviewUploadsRequest>(r => r.Subjects.Contains(2)),
            It.IsAny<Metadata>(),
            It.IsAny<DateTime?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PendingItems_WithZeroAndNegativeSubjects_ShouldFilterOut()
    {
        // 0 和负数应被过滤
        SetupQueryParams(new Dictionary<string, string> { { "subjects", "0,-1,2" } });

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 2 });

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
        _mockMistakeClient.Verify(c => c.GetPendingReviewUploadsAsync(
            It.Is<GetPendingReviewUploadsRequest>(r =>
                !r.Subjects.Contains(0) && !r.Subjects.Contains(-1) && r.Subjects.Contains(2)),
            It.IsAny<Metadata>(),
            It.IsAny<DateTime?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PendingReviews_WithSubjectFilterNotInTeacherSubjects_ShouldReturnEmpty()
    {
        SetupQueryParams(new Dictionary<string, string> { { "subjects", "99" } });

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1, 2 });

        var result = await _controller.PendingReviews(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result!.Value as PendingReviewListResponse;
        response.Should().NotBeNull();
        response!.Total.Should().Be(0);
        response.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task PendingReviews_WithEmptySubjectsParam_ShouldUseAllTeacherSubjects()
    {
        SetupQueryParams(new Dictionary<string, string>());

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 2, 4 });

        _mockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<GetPendingReviewUploadsRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<PendingReviewUploadListResponse>(
                Task.FromResult(new PendingReviewUploadListResponse
                {
                    PageMeta = new PageMeta { TotalCount = 0 }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.PendingReviews(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        // 应使用教师所有科目
        _mockMistakeClient.Verify(c => c.GetPendingReviewUploadsAsync(
            It.Is<GetPendingReviewUploadsRequest>(r =>
                r.Subjects.Contains(2) && r.Subjects.Contains(4)),
            It.IsAny<Metadata>(),
            It.IsAny<DateTime?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MistakeList_WithSubjectFilter_ShouldOnlyReturnSelectedSubjects()
    {
        SetupQueryParams(new Dictionary<string, string>
        {
            { "studentId", "student-1" },
            { "subject", "2,4" }
        });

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
                        new MistakeItemDto { Id = "item-2", Subject = 2, ReviewStatus = ReviewStatus.Confirmed, CreatedAt = "2026-01-01T00:00:00Z" },
                        new MistakeItemDto { Id = "item-3", Subject = 3, ReviewStatus = ReviewStatus.Confirmed, CreatedAt = "2026-01-01T00:00:00Z" },
                        new MistakeItemDto { Id = "item-4", Subject = 4, ReviewStatus = ReviewStatus.Confirmed, CreatedAt = "2026-01-01T00:00:00Z" }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.MistakeList(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result!.Value as MistakeListResponse;
        response.Should().NotBeNull();
        response!.Success.Should().BeTrue();
        response.Data.Should().OnlyContain(i => i.Subject == 2 || i.Subject == 4);
        response.Data.Should().NotContain(i => i.Subject == 3);
    }

    [Fact]
    public async Task PendingItems_PageSizeClampedToMax100()
    {
        SetupQueryParams(new Dictionary<string, string> { { "pageSize", "200" } });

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
                Task.FromResult(new PendingReviewUploadListResponse()),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.PendingItems(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result!.Value as PendingReviewItemListResponse;
        response.Should().NotBeNull();
        response!.PageSize.Should().Be(100);
    }

    [Fact]
    public async Task PendingReviews_PageSizeClampedToMax50()
    {
        SetupQueryParams(new Dictionary<string, string> { { "pageSize", "100" } });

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
                    PageMeta = new PageMeta { TotalCount = 0 }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.PendingReviews(CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = result!.Value as PendingReviewListResponse;
        response.Should().NotBeNull();
        response!.PageSize.Should().Be(50);
    }
}
