using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Controllers;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

public sealed class EmendaBoundaryTests
{
    private const string Student = "10000000-0000-0000-0000-000000000001";
    private static readonly Guid JobId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid QuestionId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid ItemId = Guid.Parse("40000000-0000-0000-0000-000000000001");
    private static readonly Guid SourceId = Guid.Parse("50000000-0000-0000-0000-000000000001");
    private readonly Mock<IEmendaHttpClient> _client = new(MockBehavior.Strict);
    private readonly Mock<IStudentInfoFetcher> _students = new();

    private EmendaController Controller(bool enabled = true, bool mapped = true)
    {
        _students.Setup(s => s.FetchAsync("account", It.IsAny<CancellationToken>())).ReturnsAsync(mapped
            ? [new StudentInfo { Id = Student, Grade = 7, Name = "Student" }] : []);
        var authorization = new StudentAuthorizationService(_students.Object, NullLogger<StudentAuthorizationService>.Instance);
        return new(_client.Object, new() { Enabled = enabled }, authorization)
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "account")], "Test"))
            } }
        };
    }

    private static EmendaJob Job(string student = Student)
    {
        var region = new EmendaRegion(SourceId, 0, 0, 1, 1);
        return new(JobId, student, 7, "Succeeded", 1, 1, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
            [new(SourceId, "mistakes/extractions/original.png", "image/png", 3, Hash([1, 2, 3]), 10, 10, 1)],
            [new(new(QuestionId, "12", 2, "Question across two pages", "9", "7", "", "incorrect", "Visible error", [region]), ItemId, false,
                [new("mistakes/extractions/crop.png", 10, 10, SourceId, region, 3, Hash([1, 2, 3]))])],
            [new(1, Guid.NewGuid(), "automatic", "initial", "fixture", DateTimeOffset.UtcNow)]);
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    [Fact]
    public async Task CurrentCropAliasUsesAuthorizedCurrentVersionAndVerifiedBytes()
    {
        JobResponse();
        _client.Setup(c => c.GetVersionAsync(JobId, 1, It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaSnapshot(Job().Questions));
        _client.Setup(c => c.ReadCropAsync(JobId, QuestionId, 1, 0, It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaImage([1, 2, 3], "image/png"));
        var result = Assert.IsType<FileContentResult>(await Controller().CropAsync(JobId, QuestionId, null, 0, Student, default));
        Assert.Equal(new byte[] { 1, 2, 3 }, result.FileContents);
        _client.Verify(c => c.ReadCropAsync(JobId, QuestionId, 1, 0, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CurrentCropAliasRejectsUnlinkedOrForeignStudent(bool mapped)
    {
        if (mapped) JobResponse(Job("other"));
        Assert.Equal(403, Code(await Controller(mapped: mapped).CropAsync(JobId, QuestionId, null, 0, Student, default)));
        _client.Verify(c => c.ReadCropAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ExtractionThumbnailUsesScopedCurrentImageInsteadOfRetiredSigningPath()
    {
        const string path = "mistakes/extractions/retained-current.png";
        var item = new MistakeItemDto { Id = ItemId.ToString(), StudentId = Student,
            SourceUploadId = $"extract:{JobId:N}", QuestionId = QuestionId.ToString(),
            SourceRegions = [new() { SourceImagePath = path }] };
        Assert.Equal($"/api/emenda/extractions/{JobId}/questions/{QuestionId}/images/0?studentId={Student}",
            ConversationMistakeImages.Url(item, path, "small"));
    }
    private static int Code(IActionResult result) => result switch
    {
        ObjectResult value => value.StatusCode ?? 200,
        StatusCodeResult value => value.StatusCode,
        _ => 200
    };
    private void JobResponse(EmendaJob? job = null) => _client.Setup(c => c.GetJobAsync(JobId, It.IsAny<CancellationToken>())).ReturnsAsync(job ?? Job());
    private void ItemResponse(MistakeReviewStatus status = MistakeReviewStatus.Confirmed, string student = Student)
    {
        _client.Setup(c => c.GetMistakeAsync(ItemId, It.IsAny<CancellationToken>())).ReturnsAsync(new MistakeItemDto
        {
            Id = ItemId.ToString(), StudentId = student, QuestionId = QuestionId.ToString(), Subject = 2, Grade = 7,
            ReviewStatus = status, SourceUploadId = $"extract:{JobId:N}"
        });
    }

    [Fact]
    public async Task LearnerConfirmsBoundPendingItemOnceUsingAuthenticatedAccount()
    {
        var controller = Controller(); JobResponse(); ItemResponse(MistakeReviewStatus.PendingReview);
        _client.Setup(c => c.ReviewAsync(JobId, QuestionId, 1, ItemId, 2, "account", null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReviewMistakeItemResult { Success = true });
        Assert.Equal(400, Code(await controller.ReviewAsync(JobId, QuestionId, Student, new(1, 3, null, "reject"), default)));
        Assert.Equal(409, Code(await controller.ReviewAsync(JobId, QuestionId, Student, new(2, 2, null, null), default)));
        Assert.Equal(200, Code(await controller.ReviewAsync(JobId, QuestionId, Student, new(1, 2, null, null), default)));
        ItemResponse(MistakeReviewStatus.Confirmed);
        Assert.Equal(409, Code(await controller.ReviewAsync(JobId, QuestionId, Student, new(1, 2, null, null), default)));
        Assert.Equal(403, Code(await Controller(mapped: false).ReviewAsync(JobId, QuestionId, Student, new(1, 2, null, null), default)));
        _client.Verify(c => c.ReviewAsync(JobId, QuestionId, 1, ItemId, 2, "account", null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DisabledFeature_IsExplicitAndDoesNotContactDependencies()
    {
        var controller = Controller(enabled: false);
        Assert.Equal(503, Code(await controller.ListAsync(Student, 1)));
        _client.VerifyNoOtherCalls();
        _students.Verify(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("other-student")]
    [InlineData(null)]
    public async Task UnmappedOrMissingStudent_IsDeniedBeforeAnyUpstreamRequest(string? student)
    {
        var result = await Controller().GetAsync(JobId, student, default);
        Assert.Equal(403, Code(result));
        _client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task OwnedStudentCannotReadOrRetryAnotherStudentsJob()
    {
        var controller = Controller();
        JobResponse(Job("other-student"));
        Assert.Equal(403, Code(await controller.GetAsync(JobId, Student, default)));
        Assert.Equal(403, Code(await controller.RetryAsync(JobId, Student, new(Guid.NewGuid()), default)));
        _client.Verify(c => c.RetryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HistoricalImagePreflightRejectsForeignQuestionAndInvalidPartBeforeBytes()
    {
        var controller = Controller(); JobResponse();
        _client.Setup(c => c.GetVersionAsync(JobId, 1, It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaSnapshot(Job().Questions));
        Assert.Equal(404, Code(await controller.CropAsync(JobId, Guid.NewGuid(), 1, 0, Student, default)));
        Assert.Equal(404, Code(await controller.CropAsync(JobId, QuestionId, 1, 1, Student, default)));
        _client.Verify(c => c.ReadCropAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AuthorizedCropChecksRetainedDigestAndNeverRedirectsToObjectPath()
    {
        var controller = Controller(); JobResponse();
        _client.Setup(c => c.GetVersionAsync(JobId, 1, It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaSnapshot(Job().Questions));
        _client.Setup(c => c.ReadCropAsync(JobId, QuestionId, 1, 0, It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaImage([1, 2, 3], "image/png"));
        var result = Assert.IsType<FileContentResult>(await controller.CropAsync(JobId, QuestionId, 1, 0, Student, default));
        Assert.Equal(new byte[] { 1, 2, 3 }, result.FileContents);
        Assert.Equal("no-store", controller.Response.Headers.CacheControl);
        _client.Setup(c => c.ReadCropAsync(JobId, QuestionId, 1, 0, It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaImage([3, 2, 1], "image/png"));
        Assert.Equal(502, Code(await controller.CropAsync(JobId, QuestionId, 1, 0, Student, default)));
    }

    [Fact]
    public async Task UploadTakesCanonicalGradeAndIdentityAndPreservesImageOrderAndSourceKey()
    {
        var controller = Controller();
        var first = new FormFile(new MemoryStream([1, 2]), 0, 2, "images", "front.png") { Headers = new HeaderDictionary(), ContentType = "image/png" };
        var second = new FormFile(new MemoryStream([3, 4]), 0, 2, "images", "back.png") { Headers = new HeaderDictionary(), ContentType = "image/png" };
        var files = new FormFileCollection { first, second };
        controller.Request.ContentType = "multipart/form-data; boundary=fixture";
        controller.Request.Form = new FormCollection(new() { ["studentId"] = Student.ToUpperInvariant(), ["sourceKey"] = "front-back" }, files);
        _client.Setup(c => c.UploadAsync(Student, 7, "front-back", It.Is<IReadOnlyList<IFormFile>>(images => images[0] == first && images[1] == second), It.IsAny<CancellationToken>())).ReturnsAsync(Job());
        var result = await controller.UploadAsync(default);
        Assert.Equal(202, Code(result));
        _client.Verify(c => c.UploadAsync(Student, 7, "front-back", It.IsAny<IReadOnlyList<IFormFile>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PracticeRequiresConfirmedItemAndExplicitSelfReportedCorrectness()
    {
        var controller = Controller(); JobResponse(); ItemResponse(MistakeReviewStatus.PendingReview);
        Assert.Equal(409, Code(await controller.PracticeAsync(JobId, QuestionId, Student, new("7", true, null), default)));
        ItemResponse();
        Assert.Equal(400, Code(await controller.PracticeAsync(JobId, QuestionId, Student, new("7", null, null), default)));
        _client.Setup(c => c.AddPracticeAsync(ItemId, Student, "7", true, "checked", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaPractice(Guid.NewGuid(), ItemId, Student, DateTimeOffset.UtcNow, [], "7", true, "checked"));
        Assert.Equal(200, Code(await controller.PracticeAsync(JobId, QuestionId, Student, new("7", true, "checked"), default)));
        _client.Verify(c => c.AddPracticeAsync(ItemId, Student, "7", true, "checked", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TamperedQuestionToItemBindingCannotReadOrWritePractices()
    {
        var controller = Controller(); JobResponse(); ItemResponse(student: "other-student");
        Assert.Equal(502, Code(await controller.PracticeAsync(JobId, QuestionId, Student, new("7", true, null), default)));
        _client.Verify(c => c.AddPracticeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RepeatedStudentQueryIsRejectedWithoutReadingAnyResource()
    {
        var controller = Controller(); controller.Request.QueryString = new("?studentId=" + Student + "&studentId=other");
        Assert.Equal(400, Code(await controller.GetAsync(JobId, Student, default)));
        _client.VerifyNoOtherCalls();
    }
}
