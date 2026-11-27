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
    private bool _revisionsEnabled;
    private EmendaReviewController Controller(bool enrolled = true, bool linked = true, params int[] subjects)
    {
        _staff.Setup(s => s.IsRoleByUserIdAsync("teacher-account", It.IsAny<CancellationToken>())).ReturnsAsync(enrolled);
        _students.Setup(s => s.FetchAsync("teacher-account", It.IsAny<CancellationToken>())).ReturnsAsync(linked ? [new StudentInfo { Id = Student, Grade = 7 }] : []);
        _subjects.Setup(s => s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns(subjects.ToList());
        return new(_client.Object, new() { Enabled = true, CallerRevisionsEnabled = _revisionsEnabled }, _students.Object, _subjects.Object, _staff.Object)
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
    private void SetupItem(int subject = 2) => _client.Setup(c => c.GetMistakeAsync(_item, It.IsAny<CancellationToken>())).ReturnsAsync(new MistakeItemDto
    {
        Id = _item.ToString(), StudentId = Student, QuestionId = _question.ToString(), Subject = subject, Grade = 7,
        SourceUploadId = $"extract:{_job:N}", ReviewStatus = MistakeReviewStatus.PendingReview
    });
    private static int Code(IActionResult value) => value is ObjectResult result ? result.StatusCode ?? 200 : 200;
    private static T Data<T>(IActionResult value)
    {
        var payload = Assert.IsType<OkObjectResult>(value).Value!;
        return (T)payload.GetType().GetProperty("data")!.GetValue(payload)!;
    }

    [Fact]
    public async Task CorrectingJudgmentWritesOnlyTheAuthorizedPendingQuestion()
    {
        _revisionsEnabled = true;
        var controller = Controller(true, true, 2);
        var target = Question(_question, 2);
        var job = Job(target, Question(Guid.NewGuid(), 3));
        var key = Guid.NewGuid();
        var body = new EmendaQuestionEdit(1, key, null, null, 0, null, null, null, null, "The original answer is correct.");
        _client.Setup(c => c.GetJobAsync(_job, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        SetupItem();
        _client.Setup(c => c.UpdateQuestionAsync(job, key, "Correct mistake judgment",
            It.Is<EmendaQuestion>(q => q.Id == _question && q.Outcome == "correct" && q.Evidence == body.Reason),
            It.IsAny<CancellationToken>())).Returns((EmendaJob _, Guid _, string _, EmendaQuestion q, CancellationToken _) =>
                Task.FromResult(target with { Question = q, Images = [] }));
        Assert.Equal(200, Code(await controller.CorrectJudgmentAsync(_job, _question, Student, body, default)));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    [InlineData(true, 32)]
    public async Task AuthorizedEditUsesItsOwnOperationAndReturnsTheSavedQuestion(bool add, int initialCount)
    {
        _revisionsEnabled = true;
        var controller = Controller(true, true, 2);
        var current = Question(_question, 2, "1");
        var siblings = Enumerable.Range(2, initialCount - 1).Select(n => Question(Guid.NewGuid(), 3, n.ToString())).ToArray();
        var job = Job([current, ..siblings]);
        _client.Setup(c => c.GetJobAsync(_job, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        var key = Guid.NewGuid();
        var regions = new List<EmendaRegion> { new(_source, .1, .2, .9, .7) };
        var body = new EmendaQuestionEdit(1, key, regions, (initialCount + 1).ToString(), 2, "Equation", "11", "6", "Visible sign error", null);
        if (add)
        {
            _client.Setup(c => c.AddMissingQuestionAsync(job, key,
                It.Is<EmendaQuestion>(q => q.Id != current.Question.Id && q.Regions.SequenceEqual(regions)), It.IsAny<CancellationToken>()))
                .Returns((EmendaJob _, Guid _, EmendaQuestion q, CancellationToken _) =>
                    Task.FromResult(new EmendaQuestionView(q, Guid.NewGuid(), false, [])));
        }
        else
        {
            _client.Setup(c => c.UpdateQuestionAsync(job, key, "Update question crops",
                It.Is<EmendaQuestion>(q => q.Id == current.Question.Id && q.Regions.SequenceEqual(regions)), It.IsAny<CancellationToken>()))
                .Returns((EmendaJob _, Guid _, string _, EmendaQuestion q, CancellationToken _) =>
                    Task.FromResult(current with { Question = q }));
        }
        Assert.Equal(403, Code(await controller.RecropAsync(_job, siblings[0].Question.Id, Student, body, default)));
        Assert.Equal(403, Code(await controller.AddQuestionAsync(_job, Student, body with { Subject = 3 }, default)));
        Assert.Equal(409, Code(await controller.AddQuestionAsync(_job, Student, body with { ExpectedVersion = 2 }, default)));
        var saved = add ? await controller.AddQuestionAsync(_job, Student, body, default) :
            await controller.RecropAsync(_job, _question, Student, body, default);
        Assert.Equal(200, Code(saved));
        var data = ((OkObjectResult)saved).Value!.GetType().GetProperty("data")!.GetValue(((OkObjectResult)saved).Value)!;
        var id = (Guid)data.GetType().GetProperty("questionId")!.GetValue(data)!;
        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal(!add, id == _question);
    }

    [Fact]
    public async Task ForgedTeacherRoleWithoutEnrollmentCannotReadOrReview()
    {
        var controller = Controller(enrolled: false, linked: true, 2);
        Assert.Equal(403, Code(await controller.GetAsync(_job, Student, default)));
        Assert.Equal(403, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, "cause", null), default)));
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

    [Fact]
    public async Task JobAndCropReadsEnforceCurrentSubject()
    {
        var controller = Controller(true, true, 2);
        var hidden = Guid.NewGuid();
        SetupJob(Question(_question, 2), Question(hidden, 3, "12"));
        var job = Data<EmendaJob>(await controller.GetAsync(_job, Student, default));
        Assert.Equal(_question, Assert.Single(job.Questions).Question.Id);
        Assert.Equal(403, Code(await controller.CropAsync(_job, hidden, 1, 0, Student, default)));
        Assert.Equal(403, Code(await controller.CropAsync(_job, hidden, null, 0, Student, default)));
        _client.Verify(c => c.ReadCropAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ForeignSubjectCannotReviewOrReadMistake()
    {
        var controller = Controller(true, true, 3);
        SetupJob(Question(_question, 2));
        Assert.Equal(403, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, "cause", null), default)));
        Assert.Equal(403, Code(await controller.MistakeAsync(_job, _question, Student, default)));
        _client.Verify(c => c.GetMistakeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _client.Verify(c => c.ReviewAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReviewBindsVersionItemAndAuthenticatedActorAndChecksBusinessSuccess()
    {
        var controller = Controller(true, true, 2); SetupJob(Question(_question, 2)); SetupItem();
        _client.Setup(c => c.ReviewAsync(_job, _question, 1, _item, 2, "teacher-account", "cause", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReviewMistakeItemResult { Success = false });
        Assert.Equal(409, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, "cause", null), default)));
        _client.Setup(c => c.ReviewAsync(_job, _question, 1, _item, 2, "teacher-account", "cause", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReviewMistakeItemResult { Success = true });
        Assert.Equal(200, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, "cause", null), default)));
        Assert.Equal(400, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 3, null, " "), default)));
    }

    [Fact]
    public async Task ForeignItemBindingDoesNotWriteEvenForAuthorizedSubjectAndStudent()
    {
        var controller = Controller(true, true, 2); SetupJob(Question(_question, 2)); SetupItem(subject: 3);
        Assert.Equal(502, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, "cause", null), default)));
        _client.Verify(c => c.ReviewAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(0, 400)]
    [InlineData(2, 409)]
    public async Task StaleOrMissingInspectedVersionCannotReviewNewContent(int expectedVersion, int status)
    {
        var controller = Controller(true, true, 2); SetupJob(Question(_question, 2));
        Assert.Equal(status, Code(await controller.ReviewAsync(_job, _question, Student, new(expectedVersion, 2, "old decision", null), default)));
        _client.Verify(c => c.GetMistakeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RevisionAfterOwnershipPreflightIsAnUpstreamConflictNotSuccessfulReview()
    {
        var controller = Controller(true, true, 2); SetupJob(Question(_question, 2)); SetupItem();
        _client.Setup(c => c.ReviewAsync(_job, _question, 1, _item, 2, "teacher-account", "old decision", null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new EmendaFailureException(409, "EMENDA_CONFLICT"));
        Assert.Equal(409, Code(await controller.ReviewAsync(_job, _question, Student, new(1, 2, "old decision", null), default)));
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
