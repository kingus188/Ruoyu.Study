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
    public async Task ReviewItem_WithRejectAndEmptyReturnReason_ShouldReturnBadRequest()
    {
        // FR-05: return reason is required when rejecting (ReviewStatus == 3).
        var request = new Models.ReviewMistakeItemRequest { Id = "item-1", ReviewStatus = 3, ReturnReason = "" };

        var result = await _controller.ReviewItem(request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);

        // gRPC must NOT be called when validation fails.
        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.IsAny<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ReviewItem_WithRejectAndWhitespaceReturnReason_ShouldReturnBadRequest()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "item-1", ReviewStatus = 3, ReturnReason = "   " };

        var result = await _controller.ReviewItem(request, CancellationToken.None) as BadRequestObjectResult;

        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task ReviewItem_WithRejectAndReturnReason_ShouldPassReturnReasonToGrpc()
    {
        var request = new Models.ReviewMistakeItemRequest
        {
            Id = "item-1",
            ReviewStatus = 3,
            RootCause = "图片不清晰",
            ReturnReason = "图片模糊，请重新拍摄"
        };

        SetupReviewMistakeItemMock(Success: true, SourceUploadId: "upload-1", StudentId: "student-1");

        var result = await _controller.ReviewItem(request, CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();

        _mockMistakeClient.Verify(
            c => c.ReviewMistakeItemAsync(
                It.Is<Ruoyu.Study.Mistake.Contract.Protos.ReviewMistakeItemRequest>(r =>
                    r.Id == "item-1" &&
                    r.ReviewStatus == ReviewStatus.Rejected &&
                    r.ReturnReason == "图片模糊，请重新拍摄"),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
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
    public async Task PendingItems_WithSingleUploadMixedSubjects_ShouldFilterItemsBySubject()
    {
        // 2026-06-27 regression test: A single upload (U1) contains mixed-subject items
        // (2 math + 1 english). GetPendingReviewUploadsAsync groups by {upload, subject} so
        // it returns 2 rows with PendingCount=2 (math) and PendingCount=1 (english). The BFF
        // passes `subjects=[math]` to gRPC, so gRPC only returns the math group (PendingCount=2),
        // and `total` is correctly 2. But GetMistakeItemsByUploadAsync returns ALL items under U1
        // (regardless of subject) — the BFF must re-apply the subject filter on those items,
        // otherwise the english item leaks into the page (mismatching `total` and producing
        // extra cards).
        SetupQueryParams(new Dictionary<string, string> { { "subjects", "2" } }); // 2 = math

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 2, 3 }); // math + english

        // PendingReviewUploads: BFF passes subjects=[2], so gRPC returns only the math group.
        // (gRPC-side filtering is already tested in ruoyu.mistake; here we just simulate the
        // filtered response.)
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
                            SourceUploadId = "U1",
                            StudentId = "student-1",
                            Subject = 2, // math
                            Grade = 7,
                            PendingCount = 2
                        }
                    }
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        // GetMistakeItemsByUploadAsync returns ALL items under U1 — including english items.
        // (This mirrors the real gRPC service behavior, which does not filter by subject here.)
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
                            Id = "math-1",
                            StudentId = "student-1",
                            Subject = 2, // math
                            Grade = 7,
                            SourceUploadId = "U1",
                            ReviewStatus = ReviewStatus.PendingReview,
                            CreatedAt = "2026-01-01T00:00:00Z"
                        },
                        new MistakeItemDto
                        {
                            Id = "math-2",
                            StudentId = "student-1",
                            Subject = 2, // math
                            Grade = 7,
                            SourceUploadId = "U1",
                            ReviewStatus = ReviewStatus.PendingReview,
                            CreatedAt = "2026-01-02T00:00:00Z"
                        },
                        new MistakeItemDto
                        {
                            Id = "english-1",
                            StudentId = "student-1",
                            Subject = 3, // english — must be filtered out by BFF!
                            Grade = 7,
                            SourceUploadId = "U1",
                            ReviewStatus = ReviewStatus.PendingReview,
                            CreatedAt = "2026-01-03T00:00:00Z"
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
        response.Total.Should().Be(2, "total comes from PendingCount of the math group only");
        response.Data.Should().HaveCount(2, "only math items should be returned; english items must be filtered out");
        response.Data.Should().OnlyContain(i => i.Subject == 2, "no english items should leak into the result");
        response.Data.Should().NotContain(i => i.Id == "english-1");
    }

    [Fact]
    public async Task MistakeList_WithSubjectFilter_ShouldFilterBySelectedSubject()
    {
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" }, { "subject", "2" } });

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
                            CreatedAt = "2026-01-01T00:00:00Z"
                        }
                    },
                    PageMeta = new PageMeta { TotalCount = 1 }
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
        response.Data.Should().HaveCount(1);
        response.Data.Should().OnlyContain(i => i.Subject == 2);
    }

    [Fact]
    public async Task MistakeList_WithoutSubject_ShouldNotSetSubjectOnGrpcRequest_AndFilterByTeacherSubjects()
    {
        // 2026-06-27: 前端"全部"按钮不传 subject 参数时，BFF 不应强制设置 grpcRequest.Subject
        // 到 teacherSubjects.First()，而应保留默认 0，由 gRPC 返回全部科目数据，
        // 再由 BFF 用 teacherSubjects.Contains 过滤教师授权范围。
        SetupQueryParams(new Dictionary<string, string> { { "studentId", "student-1" } });

        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 2, 3, 4 });

        GetMistakeItemListRequest? capturedRequest = null;
        _mockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<GetMistakeItemListRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Callback<GetMistakeItemListRequest, Metadata, DateTime?, CancellationToken>((req, _, _, _) => capturedRequest = req)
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
                            CreatedAt = "2026-01-01T00:00:00Z"
                        },
                        new MistakeItemDto
                        {
                            Id = "item-3",
                            StudentId = "student-1",
                            Subject = 3,
                            Grade = 7,
                            SourceUploadId = "upload-1",
                            ReviewStatus = ReviewStatus.Confirmed,
                            CreatedAt = "2026-01-02T00:00:00Z"
                        },
                        // Subject 99 — should be filtered out by teacherSubjects.Contains
                        new MistakeItemDto
                        {
                            Id = "item-99",
                            StudentId = "student-1",
                            Subject = 99,
                            Grade = 7,
                            SourceUploadId = "upload-1",
                            ReviewStatus = ReviewStatus.Confirmed,
                            CreatedAt = "2026-01-03T00:00:00Z"
                        }
                    },
                    PageMeta = new PageMeta { TotalCount = 3 }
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
        // Subject 99 should be filtered out by teacherSubjects.Contains check
        response.Data.Should().HaveCount(2);
        response.Data.Should().OnlyContain(i => i.Subject == 2 || i.Subject == 3);
        // Critical: gRPC request must not have Subject forced to teacherSubjects.First()
        capturedRequest.Should().NotBeNull();
        capturedRequest!.Subject.Should().Be(0, "BFF must not set Subject when frontend does not pass it; gRPC service treats 0 as 'no subject filter'");
    }

    [Fact]
    public async Task ReviewItem_WithRejectStatus_ShouldDeleteItemAndMarkUploadAsReturned()
    {
        var request = new Models.ReviewMistakeItemRequest { Id = "item-1", ReviewStatus = 3, RootCause = "图片不清晰", ReturnReason = "图片模糊，请重新拍摄" };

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
        var request = new Models.ReviewMistakeItemRequest { Id = "item-2", ReviewStatus = 3, ReturnReason = "图片模糊" };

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
        var request = new Models.ReviewMistakeItemRequest { Id = "item-3", ReviewStatus = 3, ReturnReason = "图片模糊" };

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
                    CreatedAt = "2026-01-01T00:00:00Z"
                }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        var result = await _controller.GetMistake("item-1", CancellationToken.None) as OkObjectResult;

        result.Should().NotBeNull();
        var response = GetAnonymousProperty(result!.Value, "success");
        response.Should().Be(true);
        var data = GetAnonymousProperty(result.Value, "data");
        data.Should().NotBeNull();
        GetAnonymousProperty(data, "id").Should().Be("item-1");
        // Verify new fields: subjectName and gradeName should be present
        GetAnonymousProperty(data, "subjectName").Should().Be("语文");
        GetAnonymousProperty(data, "gradeName").Should().Be("初一");
        // Regression: ErrorType 已下线，errorTypeName 不应出现在响应中
        GetAnonymousProperty(data, "errorTypeName").Should().BeNull();
    }

    private static object? GetAnonymousProperty(object? obj, string propertyName)
    {
        if (obj == null) return null;
        return obj.GetType().GetProperty(propertyName)?.GetValue(obj);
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
        GetAnonymousProperty(result!.Value, "success").Should().Be(true);
        var data = GetAnonymousProperty(result.Value, "data");
        data.Should().NotBeNull();
        var sourceRegions = GetAnonymousProperty(data, "sourceRegions") as System.Collections.IEnumerable;
        sourceRegions.Should().NotBeNull();
        var regions = sourceRegions!.Cast<object>().ToList();
        regions.Should().HaveCount(1);
        GetAnonymousProperty(regions[0], "sourceImagePath").Should().Be("uploads/student-1/img1.jpg");
        var boundingBox = GetAnonymousProperty(regions[0], "boundingBox");
        boundingBox.Should().NotBeNull();
        GetAnonymousProperty(boundingBox, "x1").Should().Be(10);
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

    // ========== ReanalyzeMistake (教师专属) tests ==========

    [Fact]
    public async Task ReanalyzeMistake_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange — no studentId in query
        var request = new ReanalyzeMistakeRequest { TeacherDescription = "教师备注" };

        // Act
        var response = await _controller.ReanalyzeMistake("item-1", request, CancellationToken.None);

        // Assert
        var badRequest = response.Should().BeOfType<BadRequestObjectResult>().Subject;
        badRequest.Value.Should().BeOfType<ReanalyzeMistakeResponse>()
            .Which.Message.Should().Contain("缺少学生ID");
    }

    [Fact]
    public async Task ReanalyzeMistake_WhenDomainReturnsSuccess_Returns202WithJobId()
    {
        // Arrange — async Job flow returns jobId, not MistakeItem
        var grpcResponse = new ReanalyzeMistakeItemResponse
        {
            Success = true,
            JobId = "job-1"
        };
        _mockMistakeClient
            .Setup(c => c.ReanalyzeMistakeItemAsync(
                It.Is<ReanalyzeMistakeItemRequest>(r => r.Id == "item-1" && r.ReviewerId == "teacher-123" && r.TeacherDescription == "教师备注" && r.StudentId == "student-1"),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReanalyzeMistakeItemResponse>(
                Task.FromResult(grpcResponse),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=student-1");
        var request = new ReanalyzeMistakeRequest { TeacherDescription = "教师备注" };

        // Act
        var response = await _controller.ReanalyzeMistake("item-1", request, CancellationToken.None);

        // Assert
        var accepted = response.Should().BeOfType<ObjectResult>().Subject;
        accepted.StatusCode.Should().Be(StatusCodes.Status202Accepted);
        var body = accepted.Value.Should().BeOfType<StartReanalyzeJobResponse>().Subject;
        body.Success.Should().BeTrue();
        body.Data.Should().NotBeNull();
        body.Data!.JobId.Should().Be("job-1");
    }

    [Fact]
    public async Task ReanalyzeMistake_WhenDomainReturnsNotFound_ReturnsOkWithSuccessFalse()
    {
        // Arrange
        _mockMistakeClient
            .Setup(c => c.ReanalyzeMistakeItemAsync(
                It.IsAny<ReanalyzeMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "错题不存在")));

        _controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=student-1");

        // Act
        var response = await _controller.ReanalyzeMistake("item-1", null, CancellationToken.None);

        // Assert
        var notFound = response.Should().BeOfType<NotFoundObjectResult>().Subject;
        var body = notFound.Value.Should().BeOfType<ReanalyzeMistakeResponse>().Subject;
        body.Success.Should().BeFalse();
        body.Message.Should().Contain("错题不存在");
    }

    [Fact]
    public async Task ReanalyzeMistake_WhenDomainReturnsFailedPrecondition_ReturnsOkWithFailureMessage()
    {
        // Arrange
        var grpcResponse = new ReanalyzeMistakeItemResponse
        {
            Success = false,
            ErrorMessage = "只能对 PendingReview 或 Confirmed 状态的错题重新分析"
        };
        _mockMistakeClient
            .Setup(c => c.ReanalyzeMistakeItemAsync(
                It.IsAny<ReanalyzeMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReanalyzeMistakeItemResponse>(
                Task.FromResult(grpcResponse),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=student-1");

        // Act
        var response = await _controller.ReanalyzeMistake("item-1", null, CancellationToken.None);

        // Assert
        var ok = response.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ReanalyzeMistakeResponse>().Subject;
        body.Success.Should().BeFalse();
        body.Message.Should().Contain("PendingReview");
    }

    [Fact]
    public async Task ReanalyzeMistake_WhenGrpcServiceUnavailable_Returns502()
    {
        // Arrange
        _mockMistakeClient
            .Setup(c => c.ReanalyzeMistakeItemAsync(
                It.IsAny<ReanalyzeMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        _controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=student-1");

        // Act
        var response = await _controller.ReanalyzeMistake("item-1", null, CancellationToken.None);

        // Assert
        response.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(StatusCodes.Status502BadGateway);
    }

    [Fact]
    public async Task ReanalyzeMistake_WithNoTeacherSubjects_ReturnsError()
    {
        // Arrange — teacher has no subjects
        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int>());

        _controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=student-1");
        var request = new ReanalyzeMistakeRequest();

        // Act
        var response = await _controller.ReanalyzeMistake("item-1", request, CancellationToken.None);

        // Assert
        var ok = response.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ReanalyzeMistakeResponse>().Subject;
        body.Success.Should().BeFalse();
        body.Message.Should().Contain("科目");
    }

    [Fact]
    public async Task ReanalyzeMistake_WithSubjectNotInTeacherSubjects_ReturnsPermissionError()
    {
        // Arrange — item has Subject=5, but teacher only has [1,2]
        _mockTeacherDbService
            .Setup(s => s.GetSubjectsByUserId("teacher-123"))
            .Returns(new List<int> { 1, 2 });

        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.Is<IdRequest>(r => r.Id == "item-1"),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto { Id = "item-1", Subject = 5 }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=student-1");
        var request = new ReanalyzeMistakeRequest();

        // Act
        var response = await _controller.ReanalyzeMistake("item-1", request, CancellationToken.None);

        // Assert
        var ok = response.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ReanalyzeMistakeResponse>().Subject;
        body.Success.Should().BeFalse();
        body.Message.Should().Contain("权限");
    }

    [Fact]
    public async Task ReanalyzeMistake_WithSubjectInTeacherSubjects_ProceedsToGrpc()
    {
        // Arrange — item has Subject=2, teacher has [1,2,3]
        var grpcResponse = new ReanalyzeMistakeItemResponse
        {
            Success = true,
            JobId = "job-3"
        };
        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.Is<IdRequest>(r => r.Id == "item-1"),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<MistakeItemDto>(
                Task.FromResult(new MistakeItemDto { Id = "item-1", Subject = 2 }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _mockMistakeClient
            .Setup(c => c.ReanalyzeMistakeItemAsync(
                It.IsAny<ReanalyzeMistakeItemRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReanalyzeMistakeItemResponse>(
                Task.FromResult(grpcResponse),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=student-1");
        var request = new ReanalyzeMistakeRequest { TeacherDescription = "note" };

        // Act
        var response = await _controller.ReanalyzeMistake("item-1", request, CancellationToken.None);

        // Assert — should reach gRPC and return 202
        var accepted = response.Should().BeOfType<ObjectResult>().Subject;
        accepted.StatusCode.Should().Be(StatusCodes.Status202Accepted);
        var body = accepted.Value.Should().BeOfType<StartReanalyzeJobResponse>().Subject;
        body.Success.Should().BeTrue();
        body.Data!.JobId.Should().Be("job-3");
    }

    [Fact]
    public async Task ReanalyzeMistake_WithoutTeacherDescription_PassesEmptyStringToGrpc()
    {
        // Arrange — empty/null description is normalized to empty string for gRPC
        var grpcResponse = new ReanalyzeMistakeItemResponse
        {
            Success = true,
            JobId = "job-2"
        };
        _mockMistakeClient
            .Setup(c => c.ReanalyzeMistakeItemAsync(
                It.Is<ReanalyzeMistakeItemRequest>(r => r.TeacherDescription == string.Empty && r.StudentId == "student-1"),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<ReanalyzeMistakeItemResponse>(
                Task.FromResult(grpcResponse),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        _controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=student-1");
        var request = new ReanalyzeMistakeRequest { TeacherDescription = null };

        // Act
        var response = await _controller.ReanalyzeMistake("item-1", request, CancellationToken.None);

        // Assert
        var accepted = response.Should().BeOfType<ObjectResult>().Subject;
        accepted.StatusCode.Should().Be(StatusCodes.Status202Accepted);
        var body = accepted.Value.Should().BeOfType<StartReanalyzeJobResponse>().Subject;
        body.Success.Should().BeTrue();
        body.Data!.JobId.Should().Be("job-2");
    }

    [Fact]
    public async Task ReanalyzeMistake_WhenPermissionCheckGetItemNotFound_Returns404()
    {
        // Arrange — GetMistakeItemAsync throws NotFound during permission check
        _mockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.Is<IdRequest>(r => r.Id == "item-1"),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.NotFound, "错题不存在")));

        _controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=student-1");
        var request = new ReanalyzeMistakeRequest();

        // Act
        var response = await _controller.ReanalyzeMistake("item-1", request, CancellationToken.None);

        // Assert
        var notFound = response.Should().BeOfType<NotFoundObjectResult>().Subject;
        var body = notFound.Value.Should().BeOfType<ReanalyzeMistakeResponse>().Subject;
        body.Success.Should().BeFalse();
        body.Message.Should().Contain("错题不存在");
    }
}
