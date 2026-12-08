using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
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

public sealed class EmendaBoundaryTests : IDisposable
{
    private const string Student = "student-Alpha_1";
    private static readonly Guid JobId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid QuestionId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid ItemId = Guid.Parse("40000000-0000-0000-0000-000000000001");
    private static readonly Guid SourceId = Guid.Parse("50000000-0000-0000-0000-000000000001");
    private readonly Mock<IEmendaHttpClient> _client = new(MockBehavior.Strict);
    private readonly Mock<IStudentInfoFetcher> _students = new();
    private SigningConfiguration? _signing;

    internal sealed class SigningConfiguration : IDisposable
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"emenda-test-{Guid.NewGuid():N}.pem");
        private readonly EmendaStudentAssertionSigner _signer;
        public EmendaServiceOptions Options { get; }

        public SigningConfiguration()
        {
            using var key = RSA.Create(2048);
            File.WriteAllText(_path, key.ExportPkcs8PrivateKeyPem());
            Options = new()
            {
                Enabled = true, BaseUrl = "https://emenda.test", ApiKey = "fixture-emenda-key", StudentAssertionPrivateKeyPath = _path,
                StudentAssertionIssuer = "ruoyu-portal-test", StudentAssertionAudience = "emenda-test", CallerName = "user-portal"
            };
            _signer = new(Options);
        }

        public void Dispose()
        {
            _signer.Dispose();
            File.Delete(_path);
        }
    }

    public void Dispose() => _signing?.Dispose();

    private EmendaController Controller(bool enabled = true, bool mapped = true, int grade = 7, bool signing = false)
    {
        _students.Setup(s => s.FetchAsync("account", It.IsAny<CancellationToken>())).ReturnsAsync(mapped
            ? [new StudentInfo { Id = Student, Grade = grade, Name = "Student" }] : []);
        var authorization = new StudentAuthorizationService(_students.Object, NullLogger<StudentAuthorizationService>.Instance);
        var configuration = signing ? (_signing ??= new()).Options : new EmendaServiceOptions { Enabled = enabled };
        return new(_client.Object, configuration, authorization)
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
        return new(JobId, student, 7, "Succeeded", 1, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
            [new(SourceId, "mistakes/extractions/original.png", "image/png", 3, Hash([1, 2, 3]), 10, 10, 1)],
            [new(new(QuestionId, "12", 2, "Question across two pages", "9", "7", "", "incorrect", "Visible error", [region]), ItemId, false,
                [new("mistakes/extractions/crop.png", 10, 10, SourceId, region, 3, Hash([1, 2, 3]))])]);
    }

    [Theory]
    [InlineData("Staging", null)]
    [InlineData("Queued", null)]
    [InlineData("Running", null)]
    [InlineData("Succeeded", "Queued")]
    [InlineData("Succeeded", "Running")]
    public async Task ProcessingUploadRejectsDetailAndSiblingRemoval(string status, string? activity)
    {
        JobResponse(Job() with { Status = status, ReanalysisStatus = activity });
        var portal = Controller();
        Assert.Equal(409, Code(await portal.GetAsync(JobId, Student, default)));
        Assert.Equal(409, Code(await portal.RemoveMistakeAsync(JobId, QuestionId, Student, new(1), default)));
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemoveMistakeRequiresTheOwnedPendingItem(bool requestedCorrect)
    {
        var controller = Controller();
        var job = Job();
        var target = job.Questions.Single();
        if (requestedCorrect)
        {
            target = target with { Question = target.Question with { Outcome = "correct", IncludedByRequest = true } };
            job = job with { Questions = [target] };
        }
        JobResponse(job with { StudentId = "another-student" });
        Assert.Equal(403, Code(await controller.RemoveMistakeAsync(JobId, QuestionId, Student, new(1), default)));
        JobResponse(job with { Questions = [target with { ItemId = null }] });
        Assert.Equal(409, Code(await controller.RemoveMistakeAsync(JobId, QuestionId, Student, new(1), default)));
        JobResponse(job);
        foreach (var status in new[] { MistakeReviewStatus.Confirmed, MistakeReviewStatus.Rejected })
        {
            ItemResponse(status);
            Assert.Equal(409, Code(await controller.RemoveMistakeAsync(JobId, QuestionId, Student, new(1), default)));
        }
        ItemResponse(MistakeReviewStatus.PendingReview);
        _client.Setup(c => c.RemoveMistakeAsync(job, target, It.IsAny<CancellationToken>())).ReturnsAsync((true, false));
        var response = Assert.IsType<OkObjectResult>(await controller.RemoveMistakeAsync(JobId, QuestionId, Student, new(1), default));
        var receipt = JsonSerializer.SerializeToElement(response.Value).GetProperty("data");
        Assert.True(receipt.GetProperty("jobArchived").GetBoolean());
        Assert.False(receipt.GetProperty("jobDeleted").GetBoolean());
        Assert.Equal(503, Code(await Controller(enabled: false).RemoveMistakeAsync(JobId, QuestionId, Student, new(1), default)));
        _client.Verify(c => c.RemoveMistakeAsync(job, target, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CurrentCropAliasUsesAuthorizedCurrentVersionAndVerifiedBytes()
    {
        JobResponse();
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
    public async Task DisplaySizesReadVariantsOnlyAfterTheJobOwnershipCheck()
    {
        JobResponse();
        _client.Setup(c => c.ReadSourceVariantAsync(JobId, SourceId, "thumbnail", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaImage([255, 216, 255, 217], "image/jpeg"));
        _client.Setup(c => c.ReadCropVariantAsync(JobId, QuestionId, 1, 0, "small", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaImage([255, 216, 255, 218], "image/jpeg"));
        var source = Assert.IsType<FileContentResult>(await Controller().SourceAsync(JobId, SourceId, Student, default, "THUMBNAIL"));
        Assert.Equal("image/jpeg", source.ContentType);
        var crop = Assert.IsType<FileContentResult>(await Controller().CropAsync(JobId, QuestionId, null, 0, Student, default, "small"));
        Assert.Equal(new byte[] { 255, 216, 255, 218 }, crop.FileContents);
        Assert.Equal(400, Code(await Controller().SourceAsync(JobId, SourceId, Student, default, "huge")));
        JobResponse(Job("other"));
        Assert.Equal(403, Code(await Controller().CropAsync(JobId, QuestionId, null, 0, Student, default, "small")));
        _client.Verify(c => c.ReadSourceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _client.Verify(c => c.ReadCropVariantAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void ExtractionThumbnailUsesScopedPerMistakeImageInsteadOfRetiredSigningPath()
    {
        const string path = "mistakes/extractions/retained-current.png";
        var item = new MistakeItemDto { Id = ItemId.ToString(), StudentId = Student, SourceKind = MistakeSourceKind.Extraction,
            SourceUploadId = $"extract:{JobId:N}", QuestionId = QuestionId.ToString(),
            SourceRegions = [new() { SourceImagePath = path }] };
        Assert.Equal($"/api/mistake/{ItemId}/images/0?studentId={Student}&size=small",
            MistakeImages.Url(item, path, "small"));
        Assert.Equal($"/api/mistake/{ItemId}/images/0?studentId={Student}", MistakeImages.Url(item, path, "large"));
        // Legacy pictures keep the signed route with the same closed size vocabulary.
        var legacy = new MistakeItemDto { Id = ItemId.ToString(), StudentId = Student, SourceUploadId = "upload", SourceKind = MistakeSourceKind.Legacy,
            SourceRegions = [new() { SourceImagePath = "mistakes/2025/06/14/def/image.jpg" }] };
        Assert.Equal("/api/image?path=mistakes%2F2025%2F06%2F14%2Fdef%2Fimage.jpg&size=small",
            MistakeImages.Url(legacy, "mistakes/2025/06/14/def/image.jpg", "small"));
    }
    [Fact]
    public void PreviewSizesFollowEmendaAndDuplicatePathsRetainTheirRegionIndex()
    {
        const string path = "mistakes/extractions/crop.png";
        var route = $"/api/mistakes/{ItemId}/images/1";
        var meta = new MistakeContentImageDto { Path = path, DisplayUrl = route + "?size=small",
            ThumbnailUrl = route + "?size=thumbnail", DetailUrl = route + "?size=small",
            FullscreenUrl = route + "?size=medium", OriginalUrl = route };
        var item = new MistakeItemDto { Id = ItemId.ToString(), StudentId = Student, SourceKind = MistakeSourceKind.Extraction,
            SourceRegions = [new() { SourceImagePath = path }, new() { SourceImagePath = path }],
            Content = new() { Images = [new() { Path = path }, meta] } };
        var local = $"/api/mistake/{ItemId}/images/1?studentId={Student}";
        var links = MistakeImages.ForDisplay(item, list: true)[1];
        Assert.Equal(local + "&size=small", links.DisplayUrl);
        Assert.Equal(local + "&size=medium", links.FullscreenUrl);
        Assert.Equal(local, links.OriginalUrl);
        meta.FullscreenUrl = "/other-image?size=medium";
        Assert.Throws<EmendaFailureException>(() => MistakeImages.ForDisplay(item));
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
            Id = ItemId.ToString(), StudentId = student, QuestionId = "", Subject = 2, Grade = 7,
            ReviewStatus = status, SourceUploadId = $"extract:{JobId:N}"
        });
    }

    [Fact]
    public async Task LearnerConfirmsBoundPendingItemOnceUsingAuthenticatedAccount()
    {
        var controller = Controller(); JobResponse(); ItemResponse(MistakeReviewStatus.PendingReview);
        _client.Setup(c => c.ReviewAsync(JobId, QuestionId, 1, ItemId, 2, "account", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReviewMistakeItemResult { Success = true });
        Assert.Equal(400, Code(await controller.ReviewAsync(JobId, QuestionId, Student, new(1, 3, "reject"), default)));
        Assert.Equal(409, Code(await controller.ReviewAsync(JobId, QuestionId, Student, new(2, 2, null), default)));
        Assert.Equal(200, Code(await controller.ReviewAsync(JobId, QuestionId, Student, new(1, 2, null), default)));
        ItemResponse(MistakeReviewStatus.Confirmed);
        Assert.Equal(409, Code(await controller.ReviewAsync(JobId, QuestionId, Student, new(1, 2, null), default)));
        Assert.Equal(403, Code(await Controller(mapped: false).ReviewAsync(JobId, QuestionId, Student, new(1, 2, null), default)));
        _client.Verify(c => c.ReviewAsync(JobId, QuestionId, 1, ItemId, 2, "account", null, It.IsAny<CancellationToken>()), Times.Once);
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
    public async Task StartForwardsOnlyTheOwnedStudentsJob()
    {
        var controller = Controller();
        JobResponse(Job("other-student") with { Status = "AwaitingStart", Version = 0, Questions = [] });
        Assert.Equal(403, Code(await controller.StartAsync(JobId, Student, default)));
        _client.Verify(c => c.StartAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);

        var waiting = Job() with { Status = "AwaitingStart", Version = 0, Questions = [] };
        JobResponse(waiting);
        _client.Setup(c => c.StartAsync(JobId, It.IsAny<CancellationToken>())).ReturnsAsync(waiting with { Status = "Queued" });
        var started = Assert.IsType<OkObjectResult>(await controller.StartAsync(JobId, Student, default));
        Assert.Contains("Queued", JsonSerializer.Serialize(started.Value));
        _client.Setup(c => c.StartAsync(JobId, It.IsAny<CancellationToken>())).ReturnsAsync(Job("other-student") with { Status = "Queued" });
        Assert.Equal(502, Code(await controller.StartAsync(JobId, Student, default)));
    }

    [Fact]
    public async Task AwaitingStartJobHasNoDetailOrCropsUntilStarted()
    {
        var controller = Controller();
        JobResponse(Job() with { Status = "AwaitingStart", Version = 0, Questions = [] });
        var detail = Assert.IsType<ObjectResult>(await controller.GetAsync(JobId, Student, default));
        Assert.Equal(409, detail.StatusCode);
        Assert.Contains("EMENDA_NOT_STARTED", JsonSerializer.Serialize(detail.Value));
        Assert.Equal(409, Code(await controller.CropAsync(JobId, QuestionId, 0, 0, Student, default)));
        _client.Verify(c => c.WithResultSummaryAsync(It.IsAny<EmendaJob>(), It.IsAny<CancellationToken>(), It.IsAny<IReadOnlySet<int>?>()), Times.Never);
    }

    [Fact]
    public async Task CropRejectsOldRevisionForeignQuestionAndInvalidPartBeforeBytes()
    {
        var controller = Controller();
        JobResponse(Job() with { Version = 2 });
        Assert.Equal(404, Code(await controller.CropAsync(JobId, QuestionId, 1, 0, Student, default)));
        JobResponse();
        Assert.Equal(404, Code(await controller.CropAsync(JobId, Guid.NewGuid(), 1, 0, Student, default)));
        Assert.Equal(404, Code(await controller.CropAsync(JobId, QuestionId, 1, 1, Student, default)));
        _client.Verify(c => c.ReadCropAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AuthorizedCropChecksRetainedDigestAndNeverRedirectsToObjectPath()
    {
        var controller = Controller(); JobResponse();
        _client.Setup(c => c.ReadCropAsync(JobId, QuestionId, 1, 0, It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaImage([1, 2, 3], "image/png"));
        var result = Assert.IsType<FileContentResult>(await controller.CropAsync(JobId, QuestionId, 1, 0, Student, default));
        Assert.Equal(new byte[] { 1, 2, 3 }, result.FileContents);
        Assert.Equal("no-store", controller.Response.Headers.CacheControl);
        _client.Setup(c => c.ReadCropAsync(JobId, QuestionId, 1, 0, It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaImage([3, 2, 1], "image/png"));
        Assert.Equal(502, Code(await controller.CropAsync(JobId, QuestionId, 1, 0, Student, default)));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(0)]
    [InlineData(99)]
    public async Task UploadUsesCanonicalMappedIdentityWithoutGradeAndPreservesImageOrder(int grade)
    {
        var controller = Controller(grade: grade, signing: true);
        var first = Image("front.png", [1, 2]);
        var second = Image("back.png", [3, 4]);
        UploadForm(controller, Student.ToUpperInvariant(), new FormFileCollection { first, second });
        _client.Setup(c => c.UploadAsync(Student, It.Is<IReadOnlyList<IFormFile>>(images => images.Count == 2 && images[0] == first && images[1] == second), It.IsAny<CancellationToken>())).ReturnsAsync(Job());
        Assert.Equal(202, Code(await controller.UploadAsync(default)));
        _client.Verify(c => c.UploadAsync(Student, It.IsAny<IReadOnlyList<IFormFile>>(), It.IsAny<CancellationToken>()), Times.Once);
        _students.Verify(s => s.FetchAsync("account", It.IsAny<CancellationToken>()), Times.Once);
    }

    private static FormFile Image(string name = "page.png", byte[]? bytes = null)
    {
        bytes ??= [1, 2, 3];
        return new(new MemoryStream(bytes), 0, bytes.Length, "images", name) { Headers = new HeaderDictionary(), ContentType = "image/png" };
    }

    private static void UploadForm(EmendaController controller, string student = Student, FormFileCollection? files = null)
    {
        controller.Request.ContentType = "multipart/form-data; boundary=fixture";
        controller.Request.Form = new FormCollection(new() { ["studentId"] = student }, files ?? new FormFileCollection { Image() });
    }

    [Theory]
    [InlineData("other-student")]
    [InlineData("")]
    public async Task UploadRejectsUnmappedOrMissingSelectionBeforeUpstream(string student)
    {
        var controller = Controller(signing: true);
        UploadForm(controller, student);
        Assert.Equal(403, Code(await controller.UploadAsync(default)));
        _client.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("sourceKey")]
    [InlineData("grade")]
    [InlineData("assertion")]
    [InlineData("X-Emenda-Student-Assertion")]
    [InlineData("extra")]
    public async Task UploadRejectsEveryExtraMultipartField(string field)
    {
        var controller = Controller(signing: true);
        UploadForm(controller);
        controller.Request.Form = new FormCollection(new() { ["studentId"] = Student, [field] = "client-supplied" }, controller.Request.Form.Files);
        Assert.Equal(400, Code(await controller.UploadAsync(default)));
        _client.VerifyNoOtherCalls();
        _students.Verify(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UploadRejectsDuplicateStudentSelectionAndClientAssertionHeader()
    {
        var controller = Controller(signing: true);
        UploadForm(controller);
        controller.Request.Form = new FormCollection(new() { ["studentId"] = new Microsoft.Extensions.Primitives.StringValues([Student, Student]) }, controller.Request.Form.Files);
        Assert.Equal(400, Code(await controller.UploadAsync(default)));
        UploadForm(controller);
        controller.Request.Headers["X-Emenda-Student-Assertion"] = "client-signed-assertion";
        Assert.Equal(400, Code(await controller.UploadAsync(default)));
        _client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task MissingSigningConfigurationDisablesUploadButPreservesReads()
    {
        var controller = Controller();
        var options = System.Text.Json.JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(controller.Options()).Value);
        Assert.True(options.GetProperty("data").GetProperty("enabled").GetBoolean());
        Assert.False(options.GetProperty("data").GetProperty("canUpload").GetBoolean());
        Assert.True(options.GetProperty("data").GetProperty("canReview").GetBoolean());
        UploadForm(controller);
        Assert.Equal(503, Code(await controller.UploadAsync(default)));
        _client.VerifyNoOtherCalls();
        JobResponse();
        _client.Setup(c => c.WithResultSummaryAsync(It.IsAny<EmendaJob>(), default, null)).ReturnsAsync(Job());
        Assert.Equal(200, Code(await controller.GetAsync(JobId, Student, default)));
    }

    [Fact]
    public async Task RepeatedStudentQueryIsRejectedWithoutReadingAnyResource()
    {
        var controller = Controller(); controller.Request.QueryString = new("?studentId=" + Student + "&studentId=other");
        Assert.Equal(400, Code(await controller.GetAsync(JobId, Student, default)));
        _client.VerifyNoOtherCalls();
    }
}
