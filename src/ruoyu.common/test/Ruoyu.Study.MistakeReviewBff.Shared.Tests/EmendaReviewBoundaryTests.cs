using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

namespace Ruoyu.Study.MistakeReviewBff.Shared.Tests;

public sealed class EmendaReviewBoundaryTests
{
    private const string Student = "10000000-0000-0000-0000-000000000001";
    private readonly Guid _job = Guid.NewGuid(), _question = Guid.NewGuid(), _item = Guid.NewGuid(), _source = Guid.NewGuid();
    private readonly Mock<IEmendaHttpClient> _client = new(MockBehavior.Strict);
    private readonly Mock<IStudentInfoFetcher> _students = new();
    private readonly Mock<ISubjectResolver> _subjects = new();
    private readonly Mock<IRoleStore> _staff = new();
    private bool _reanalysisEnabled;
    private EmendaReviewController Controller(bool enrolled = true, bool linked = true, params int[] subjects)
    {
        _staff.Setup(s => s.IsRoleByUserIdAsync("teacher-account", It.IsAny<CancellationToken>())).ReturnsAsync(enrolled);
        _students.Setup(s => s.FetchAsync("teacher-account", It.IsAny<CancellationToken>())).ReturnsAsync(linked ? [new StudentInfo { Id = Student, Grade = 7 }] : []);
        _subjects.Setup(s => s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns(subjects.ToList());
        return new(_client.Object, new() { Enabled = true, TaskReanalysisEnabled = _reanalysisEnabled }, _students.Object, _subjects.Object, _staff.Object)
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "teacher-account"), new Claim(ClaimTypes.Role, "teacher")], "Test")) } }
        };
    }

    private EmendaQuestionView Question(Guid id, int subject, string? number = "12")
    {
        var region = new EmendaRegion(_source, 0, 0, 1, 1);
        return new(new(id, number, subject, "Question", "9", "7", "", "incorrect", "visible evidence", [region]), _item, false,
            [new("mistakes/crop.png", 10, 10, _source, region, 3, new string('a', 64))]);
    }
    private EmendaJob Job(params EmendaQuestionView[] questions) => new(_job, Student, 7, "Succeeded", 1, null,
        DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, [new(_source, "mistakes/original.png", "image/png", 3, new string('a', 64), 10, 10, 1)],
        questions.ToList());
    private void SetupJob(params EmendaQuestionView[] questions) => _client.Setup(c => c.GetJobAsync(_job, It.IsAny<CancellationToken>())).ReturnsAsync(Job(questions));
    private void SetupItem(int subject = 2, MistakeReviewStatus status = MistakeReviewStatus.PendingReview) => _client.Setup(c => c.GetMistakeAsync(_item, It.IsAny<CancellationToken>())).ReturnsAsync(new MistakeItemDto
    {
        Id = _item.ToString(), StudentId = Student, QuestionId = _question.ToString(), Subject = subject, Grade = 7,
        SourceUploadId = $"extract:{_job:N}", ReviewStatus = status
    });
    private static int Code(IActionResult value) => value is ObjectResult result ? result.StatusCode ?? 200 : 200;
    private static T Data<T>(IActionResult value)
    {
        var payload = Assert.IsType<OkObjectResult>(value).Value!;
        return (T)payload.GetType().GetProperty("data")!.GetValue(payload)!;
    }

    [Fact]
    public async Task ReviewBatchChecksVersionAndPassesOnlyAssignedQuestions()
    {
        var controller = Controller(true, true, 2);
        SetupJob(Question(_question, 2), Question(Guid.NewGuid(), 3));
        Assert.Equal(409, Code(await controller.ReviewItemsAsync(_job, Student, 2, default)));
        _client.Setup(c => c.GetReviewItemsAsync(It.Is<EmendaJob>(job =>
            job.Questions.Count == 1 && job.Questions[0].Question.Id == _question), default))
            .ReturnsAsync(new Dictionary<Guid, EmendaReviewItem>());
        Assert.Equal(200, Code(await controller.ReviewItemsAsync(_job, Student, 1, default)));
        Assert.Equal(403, Code(await Controller(true, false, 2).ReviewItemsAsync(_job, Student, 1, default)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemovalChecksTheJobSubjectOutcomeAndVersionBeforeCallingEmenda(bool requestedCorrect)
    {
        var controller = Controller(true, true, 2);
        var target = Question(_question, 2);
        if (requestedCorrect) target = target with { Question = target.Question with { Outcome = "correct", IncludedByRequest = true } };
        var foreign = Question(Guid.NewGuid(), 3);
        var correct = Question(Guid.NewGuid(), 2);
        correct = correct with { Question = correct.Question with { Outcome = "correct" } };
        var job = Job(target, foreign, correct);
        _client.Setup(c => c.GetJobAsync(_job, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        SetupItem();
        _client.Setup(c => c.RemoveMistakeAsync(job, target, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        Assert.Equal(403, Code(await controller.RemoveMistakeAsync(_job, foreign.Question.Id, Student, new(1), default)));
        Assert.Equal(409, Code(await controller.RemoveMistakeAsync(_job, correct.Question.Id, Student, new(1), default)));
        Assert.Equal(409, Code(await controller.RemoveMistakeAsync(_job, _question, Student, new(2), default)));
        Assert.Equal(404, Code(await controller.RemoveMistakeAsync(_job, Guid.NewGuid(), Student, new(1), default)));
        Assert.Equal(200, Code(await controller.RemoveMistakeAsync(_job, _question, Student, new(1), default)));
        Assert.Equal(403, Code(await Controller(true, false, 2).RemoveMistakeAsync(_job, _question, Student, new(1), default)));
        _client.Verify(c => c.RemoveMistakeAsync(job, target, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AdjustmentChecksTheLinkedPendingItemAndPassesOnlyTheInstruction()
    {
        var controller = Controller(true, true, 2);
        var target = Question(_question, 2);
        var other = Question(Guid.NewGuid(), 3);
        var job = Job(target, other);
        _client.Setup(c => c.GetJobAsync(_job, default)).ReturnsAsync(job);
        var key = Guid.NewGuid();
        var body = new EmendaInstructionRequest(1, key, " Include the last line. ");
        Assert.Equal(400, Code(await controller.AdjustQuestionAsync(_job, _question, Student, body with { Instruction = " " }, default)));
        Assert.Equal(403, Code(await controller.AdjustQuestionAsync(_job, other.Question.Id, Student, body, default)));
        Assert.Equal(409, Code(await controller.AdjustQuestionAsync(_job, _question, Student, body with { ExpectedVersion = 2 }, default)));
        SetupItem(status: MistakeReviewStatus.Confirmed);
        Assert.Equal(409, Code(await controller.AdjustQuestionAsync(_job, _question, Student, body, default)));
        SetupItem();
        _client.Setup(c => c.AdjustQuestionAsync(job, target, 1, key, "Include the last line.", default)).ReturnsAsync(2);
        Assert.Equal(200, Code(await controller.AdjustQuestionAsync(_job, _question, Student, body, default)));
        Assert.Equal(403, Code(await Controller(true, false, 2).AdjustQuestionAsync(_job, _question, Student, body, default)));
    }

    [Fact]
    public async Task UncertainQuestionIsRemovedAndAdjustedLikeAnyPendingMistake()
    {
        var controller = Controller(true, true, 2);
        var target = Question(_question, 2);
        target = target with { Question = target.Question with { Outcome = "unknown", StudentAnswer = null, Evidence = "" } };
        var job = Job(target);
        _client.Setup(c => c.GetJobAsync(_job, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        SetupItem();
        var key = Guid.NewGuid();
        _client.Setup(c => c.AdjustQuestionAsync(job, target, 1, key, "Include the last line.", It.IsAny<CancellationToken>())).ReturnsAsync(2);
        _client.Setup(c => c.RemoveMistakeAsync(job, target, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        Assert.Equal(200, Code(await controller.AdjustQuestionAsync(_job, _question, Student, new(1, key, "Include the last line."), default)));
        Assert.Equal(200, Code(await controller.RemoveMistakeAsync(_job, _question, Student, new(1), default)));
        _client.Verify(c => c.RemoveMistakeAsync(job, target, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AdjustmentReturnsPublicationConflictWithoutRetrying()
    {
        var controller = Controller(true, true, 2);
        var target = Question(_question, 2);
        var job = Job(target);
        _client.Setup(c => c.GetJobAsync(_job, default)).ReturnsAsync(job);
        SetupItem();
        var key = Guid.NewGuid();
        _client.Setup(c => c.AdjustQuestionAsync(job, target, 1, key, "Include all work.", default))
            .ThrowsAsync(new EmendaFailureException(409, "EMENDA_CONFLICT"));
        Assert.Equal(409, Code(await controller.AdjustQuestionAsync(_job, _question, Student, new(1, key, "Include all work."), default)));
        _client.Verify(c => c.AdjustQuestionAsync(job, target, 1, key, "Include all work.", default), Times.Once);
    }

    [Fact]
    public async Task ReanalysisRequiresAnEnabledLinkedJobAndServerDerivedSubjects()
    {
        var key = Guid.NewGuid();
        var body = new EmendaInstructionRequest(1, key, " Read both pages together. ");
        Assert.Equal(503, Code(await Controller(true, true, 2).ReanalyzeAsync(_job, Student, body, default)));
        _reanalysisEnabled = true;
        var controller = Controller(true, true, 2);
        var job = Job(Question(_question, 2), Question(Guid.NewGuid(), 3));
        _client.Setup(c => c.GetJobAsync(_job, default)).ReturnsAsync(job);
        _client.Setup(c => c.ReanalyzeAsync(job, 1, key, "Read both pages together.",
            It.Is<int[]>(s => s.SequenceEqual(new[] { 2 })), default)).ReturnsAsync(2);
        Assert.Equal(400, Code(await controller.ReanalyzeAsync(_job, Student, body with { Instruction = " " }, default)));
        Assert.Equal(409, Code(await controller.ReanalyzeAsync(_job, Student, body with { ExpectedVersion = 2 }, default)));
        Assert.Equal(200, Code(await controller.ReanalyzeAsync(_job, Student, body, default)));
        Assert.Equal(403, Code(await Controller(true, false, 2).ReanalyzeAsync(_job, Student, body, default)));
    }

    [Fact]
    public async Task AddMistakeRequiresAMatchingRecognizedSubject()
    {
        var controller = Controller(true, true, 2);
        var job = Job(Question(_question, 2));
        var key = Guid.NewGuid();
        _client.Setup(c => c.GetJobAsync(_job, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        _client.Setup(c => c.AddMistakeAsync(job, key, "Include question 6 even though it was correct.",
            It.Is<int[]>(subjects => subjects.SequenceEqual(new[] { 2 })), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaAddedMistake(_job, Student, key, _question, _item, 2));
        var body = new EmendaAddMistakeRequest(key, " Include question 6 even though it was correct. ");
        Assert.Equal(200, Code(await controller.AddMistakeAsync(_job, Student, body, default)));
        Assert.Equal(400, Code(await controller.AddMistakeAsync(_job, Student, body with { Instruction = "  " }, default)));
        Assert.Equal(400, Code(await controller.AddMistakeAsync(_job, Student, body with { RequestKey = Guid.Empty }, default)));
        SetupJob();
        Assert.Equal(403, Code(await controller.AddMistakeAsync(_job, Student, body, default)));
        SetupJob(Question(_question, 3));
        Assert.Equal(403, Code(await controller.AddMistakeAsync(_job, Student, body, default)));
        Assert.Equal(403, Code(await Controller(true, false, 2).AddMistakeAsync(_job, Student, body, default)));
    }

    [Fact]
    public async Task ForgedTeacherRoleWithoutEnrollmentCannotReadOrReview()
    {
        var controller = Controller(enrolled: false, linked: true, 2);
        Assert.Equal(403, Code(await controller.GetAsync(_job, Student, default)));
        Assert.Equal(403, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, null), default)));
        _client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EnrolledTeacherCannotAccessUnlinkedStudent()
    {
        var controller = Controller(enrolled: true, linked: false, 2);
        Assert.Equal(403, Code(await controller.ListAsync(Student, 1)));
        Assert.Equal(403, Code(await controller.GetAsync(_job, Student, default)));
        _client.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 2)]
    public async Task MixedUploadShowsBothOriginalsAndOnlyAssignedQuestions(int assigned, int other)
    {
        var controller = Controller(true, true, assigned);
        var own = Question(_question, assigned);
        var foreign = Question(Guid.NewGuid(), other);
        var job = Job(own, foreign);
        byte[] original = [1, 2, 3];
        var page = job.Sources.Single() with { Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(original)) };
        job = job with { Sources = [page, page with { Id = Guid.NewGuid() }] };
        _client.Setup(c => c.ListJobsAsync(Student, 1, default)).ReturnsAsync([Job(), Job(foreign), job]);
        _client.Setup(c => c.GetJobAsync(_job, default)).ReturnsAsync(job);
        _client.Setup(c => c.WithResultSummaryAsync(job, default, It.Is<IReadOnlySet<int>>(s => s.SetEquals(new[] { assigned }))))
            .ReturnsAsync(job with { Questions = [own] });
        var listed = Assert.Single(Data<List<EmendaJob>>(await controller.ListAsync(Student)));
        var detail = Data<EmendaJob>(await controller.GetAsync(_job, Student, default));
        foreach (var visible in new[] { listed, detail })
        {
            Assert.Equal(own, Assert.Single(visible.Questions));
            Assert.Equal(job.Sources, visible.Sources);
        }

        foreach (var source in job.Sources)
        {
            _client.Setup(c => c.ReadSourceAsync(_job, source.Id, default)).ReturnsAsync(new EmendaImage(original, "image/png"));
            _client.Setup(c => c.ReadSourceVariantAsync(_job, source.Id, "thumbnail", default)).ReturnsAsync(new EmendaImage([1], "image/jpeg"));
            Assert.IsType<FileContentResult>(await controller.SourceAsync(_job, source.Id, Student, default));
            Assert.IsType<FileContentResult>(await controller.SourceAsync(_job, source.Id, Student, default, "thumbnail"));
        }

        _client.Setup(c => c.ReadCropVariantAsync(_job, _question, 1, 0, "small", default)).ReturnsAsync(new EmendaImage([2], "image/jpeg"));
        Assert.IsType<FileContentResult>(await controller.CropAsync(_job, _question, null, 0, Student, default, "small"));
        Assert.Equal(403, Code(await controller.CropAsync(_job, foreign.Question.Id, 1, 0, Student, default)));
        Assert.Equal(403, Code(await controller.CropAsync(_job, foreign.Question.Id, null, 0, Student, default, "small")));
        SetupItem(assigned);
        Assert.IsType<OkObjectResult>(await controller.MistakeAsync(_job, _question, Student, default));
        Assert.Equal(403, Code(await controller.MistakeAsync(_job, foreign.Question.Id, Student, default)));
        Assert.Equal(403, Code(await controller.ReviewAsync(_job, foreign.Question.Id, Student, new(1, 2, null), default)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NoMatchingRecognizedSubjectDeniesDirectTaskAndImageReads(bool empty)
    {
        var controller = Controller(true, true, 2);
        SetupJob(empty ? [] : [Question(_question, 3)]);
        Assert.Equal(403, Code(await controller.GetAsync(_job, Student, default)));
        Assert.Equal(403, Code(await controller.SourceAsync(_job, _source, Student, default, "thumbnail")));
        Assert.Equal(403, Code(await controller.CropAsync(_job, _question, 1, 0, Student, default)));
    }

    [Fact]
    public async Task ForeignSubjectCannotReviewOrReadMistake()
    {
        var controller = Controller(true, true, 3);
        SetupJob(Question(_question, 2));
        Assert.Equal(403, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, null), default)));
        Assert.Equal(403, Code(await controller.MistakeAsync(_job, _question, Student, default)));
        _client.Verify(c => c.GetMistakeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _client.Verify(c => c.ReviewAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReviewBindsVersionItemAndAuthenticatedActorAndChecksBusinessSuccess()
    {
        var controller = Controller(true, true, 2); SetupJob(Question(_question, 2)); SetupItem();
        _client.Setup(c => c.ReviewAsync(_job, _question, 1, _item, 2, "teacher-account", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReviewMistakeItemResult { Success = false });
        Assert.Equal(409, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, null), default)));
        _client.Setup(c => c.ReviewAsync(_job, _question, 1, _item, 2, "teacher-account", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReviewMistakeItemResult { Success = true });
        Assert.Equal(200, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, null), default)));
        Assert.Equal(400, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 3, " "), default)));
    }

    [Fact]
    public async Task ForeignItemBindingDoesNotWriteEvenForAuthorizedSubjectAndStudent()
    {
        var controller = Controller(true, true, 2); SetupJob(Question(_question, 2)); SetupItem(subject: 3);
        Assert.Equal(502, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, null), default)));
        _client.Verify(c => c.ReviewAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(0, 400)]
    [InlineData(2, 409)]
    public async Task StaleOrMissingInspectedVersionCannotReviewNewContent(int expectedVersion, int status)
    {
        var controller = Controller(true, true, 2); SetupJob(Question(_question, 2));
        Assert.Equal(status, Code(await controller.ReviewAsync(_job, _question, Student, new(expectedVersion, 2, null), default)));
        _client.Verify(c => c.GetMistakeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RevisionAfterOwnershipPreflightIsAnUpstreamConflictNotSuccessfulReview()
    {
        var controller = Controller(true, true, 2); SetupJob(Question(_question, 2)); SetupItem();
        _client.Setup(c => c.ReviewAsync(_job, _question, 1, _item, 2, "teacher-account", null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new EmendaFailureException(409, "EMENDA_CONFLICT"));
        Assert.Equal(409, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, null), default)));
    }

    [Fact]
    public async Task StaffDependencyFailureIsNotAnEmptySuccessfulQueue()
    {
        var controller = Controller(true, true, 2);
        _staff.Setup(s => s.IsRoleByUserIdAsync("teacher-account", It.IsAny<CancellationToken>())).ThrowsAsync(new HttpRequestException());
        Assert.Equal(503, Code(await controller.ListAsync(Student, 1)));
        _client.VerifyNoOtherCalls();
    }
}
