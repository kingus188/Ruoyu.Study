using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Repositories;
using Ruoyu.Study.Homework.Domain.Services;

namespace Ruoyu.Study.Homework.Domain.Tests;

public class HomeworkAnnotationDomainServiceTests
{
    private readonly Mock<IHomeworkRepository> _homeworks = new();
    private readonly Mock<IHomeworkDetailRepository> _details = new();
    private readonly Mock<IHomeworkProcessLogRepository> _logs = new();
    private readonly Mock<IHomeworkDailySubmissionRepository> _daily = new();
    private readonly Mock<IHomeworkAnnotationRepository> _annotations = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly HomeworkDomainService _service;

    public HomeworkAnnotationDomainServiceTests()
    {
        _service = new HomeworkDomainService(
            _homeworks.Object, _details.Object, _logs.Object, _daily.Object,
            _unitOfWork.Object, Mock.Of<ILogger<HomeworkDomainService>>(), _annotations.Object);
    }

    [Fact]
    public async Task SaveAnnotation_FirstRevision_PreservesSourceAndCreatesCurrentRevision()
    {
        var fixture = SetupHomework(HomeworkStatus.Submitted);
        _annotations.Setup(x => x.GetByHomeworkAndSourceAsync(fixture.HomeworkId, fixture.SourcePath))
            .ReturnsAsync((HomeworkAnnotationModel?)null);
        var revisionId = Guid.NewGuid();

        var result = await _service.SaveAnnotationRevisionAsync(
            fixture.HomeworkId, revisionId, fixture.SourcePath,
            RenderedPath(fixture, revisionId), Document(), fixture.TeacherId, 0);

        result.RevisionNumber.Should().Be(1);
        result.Id.Should().Be(revisionId);
        _annotations.Verify(x => x.AddAsync(It.Is<HomeworkAnnotationModel>(a =>
            a.HomeworkId == fixture.HomeworkId && a.SourceImagePath == fixture.SourcePath)), Times.Once);
        _annotations.Verify(x => x.AddRevisionAsync(It.Is<HomeworkAnnotationRevisionModel>(r =>
            r.Id == revisionId && r.RevisionNumber == 1)), Times.Once);
        _details.Verify(x => x.UpdateAsync(It.IsAny<HomeworkDetailModel>()), Times.Never);
        _unitOfWork.Verify(x => x.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task SaveAnnotation_ReviewedHomework_IsAllowed()
    {
        var fixture = SetupHomework(HomeworkStatus.Reviewed);
        _annotations.Setup(x => x.GetByHomeworkAndSourceAsync(fixture.HomeworkId, fixture.SourcePath))
            .ReturnsAsync((HomeworkAnnotationModel?)null);
        var revisionId = Guid.NewGuid();

        var result = await _service.SaveAnnotationRevisionAsync(
            fixture.HomeworkId, revisionId, fixture.SourcePath,
            RenderedPath(fixture, revisionId), Document(), fixture.TeacherId, 0);

        result.RevisionNumber.Should().Be(1);
    }

    [Fact]
    public async Task SaveAnnotation_MarkRevert_PersistsChangeKind()
    {
        var fixture = SetupHomework(HomeworkStatus.Submitted);
        _annotations.Setup(x => x.GetByHomeworkAndSourceAsync(fixture.HomeworkId, fixture.SourcePath))
            .ReturnsAsync((HomeworkAnnotationModel?)null);
        var revisionId = Guid.NewGuid();

        var result = await _service.SaveAnnotationRevisionAsync(
            fixture.HomeworkId, revisionId, fixture.SourcePath,
            RenderedPath(fixture, revisionId), Document(), fixture.TeacherId, 0, "mark_revert");

        result.ChangeKind.Should().Be("mark_revert");
        _annotations.Verify(x => x.AddRevisionAsync(It.Is<HomeworkAnnotationRevisionModel>(r =>
            r.ChangeKind == "mark_revert")), Times.Once);
    }

    [Fact]
    public async Task SaveAnnotation_UnsupportedChangeKind_IsRejectedWithoutWriting()
    {
        var fixture = SetupHomework(HomeworkStatus.Submitted);
        var revisionId = Guid.NewGuid();

        var action = () => _service.SaveAnnotationRevisionAsync(
            fixture.HomeworkId, revisionId, fixture.SourcePath,
            RenderedPath(fixture, revisionId), Document(), fixture.TeacherId, 0, "unknown");

        (await action.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_INVALID_ANNOTATION");
        _annotations.Verify(x => x.AddRevisionAsync(It.IsAny<HomeworkAnnotationRevisionModel>()), Times.Never);
    }

    [Fact]
    public async Task SaveAnnotation_StaleBaseRevision_RejectsWithoutWriting()
    {
        var fixture = SetupHomework(HomeworkStatus.Submitted);
        _annotations.Setup(x => x.GetByHomeworkAndSourceAsync(fixture.HomeworkId, fixture.SourcePath))
            .ReturnsAsync(new HomeworkAnnotationModel
            {
                Id = Guid.NewGuid(), HomeworkId = fixture.HomeworkId,
                SourceImagePath = fixture.SourcePath, CurrentRevisionNumber = 3
            });
        var revisionId = Guid.NewGuid();

        var action = () => _service.SaveAnnotationRevisionAsync(
            fixture.HomeworkId, revisionId, fixture.SourcePath,
            RenderedPath(fixture, revisionId), Document(), fixture.TeacherId, 2);

        (await action.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_ANNOTATION_CONFLICT");
        _annotations.Verify(x => x.AddRevisionAsync(It.IsAny<HomeworkAnnotationRevisionModel>()), Times.Never);
    }

    [Fact]
    public async Task SaveAnnotation_SourceImageOutsideSubmission_IsRejected()
    {
        var fixture = SetupHomework(HomeworkStatus.Submitted);
        var revisionId = Guid.NewGuid();

        var action = () => _service.SaveAnnotationRevisionAsync(
            fixture.HomeworkId, revisionId, "uploads/homework/other.jpg",
            RenderedPath(fixture, revisionId), Document(), fixture.TeacherId, 0);

        (await action.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_INVALID_IMAGE_PATH");
    }

    [Fact]
    public async Task GetAnnotationRevision_RevisionBelongsToAnotherAnnotation_IsRejected()
    {
        var fixture = SetupHomework(HomeworkStatus.Submitted);
        var annotationId = Guid.NewGuid();
        var revisionId = Guid.NewGuid();
        _annotations.Setup(x => x.GetByIdAsync(annotationId)).ReturnsAsync(new HomeworkAnnotationModel
        {
            Id = annotationId, HomeworkId = fixture.HomeworkId, SourceImagePath = fixture.SourcePath
        });
        _annotations.Setup(x => x.GetRevisionAsync(revisionId)).ReturnsAsync(new HomeworkAnnotationRevisionModel
        {
            Id = revisionId, AnnotationId = Guid.NewGuid(), DocumentJson = Document()
        });

        var action = () => _service.GetAnnotationRevisionAsync(
            fixture.HomeworkId, annotationId, revisionId, fixture.TeacherId);

        (await action.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_ANNOTATION_NOT_FOUND");
    }

    private Fixture SetupHomework(HomeworkStatus status)
    {
        var homeworkId = Guid.NewGuid();
        var teacherId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var sourcePath = $"uploads/homework/{homeworkId:D}/{studentId:D}/source.jpg";
        _homeworks.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(new HomeworkModel
        {
            Id = homeworkId, StudentId = studentId.ToString(), TeacherId = teacherId,
            HomeworkType = HomeworkTypeConstants.Normal, Status = (int)status
        });
        _details.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync(new HomeworkDetailModel
        {
            Id = Guid.NewGuid(), HomeworkId = homeworkId, ImagePaths = new List<string> { sourcePath }
        });
        return new Fixture(homeworkId, teacherId, studentId, sourcePath);
    }

    private static string RenderedPath(Fixture fixture, Guid revisionId)
        => $"uploads/homework/{fixture.HomeworkId:D}/{fixture.StudentId:D}/reviews/{revisionId:D}.jpg";
    private static string Document() => "{\"version\":1,\"marks\":[{\"id\":\"m1\",\"batchId\":\"b1\",\"type\":\"check\"}]}";
    private sealed record Fixture(Guid HomeworkId, Guid TeacherId, Guid StudentId, string SourcePath);
}
