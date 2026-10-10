using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Repositories;
using Ruoyu.Study.Homework.Domain.Services;

namespace Ruoyu.Study.Homework.Domain.Tests;

/// <summary>
/// VocabularyPlan homework domain tests: creation semantics (shared batch, fixed subject,
/// plan reference), operationId idempotency, plan duplicate rejection, type guards and the
/// by-plan-id lookup.
/// </summary>
public class VocabularyPlanDomainServiceTests
{
    private readonly Mock<IHomeworkRepository> _mockHomeworkRepo;
    private readonly Mock<IHomeworkDetailRepository> _mockDetailRepo;
    private readonly Mock<IHomeworkProcessLogRepository> _mockLogRepo;
    private readonly Mock<IHomeworkDailySubmissionRepository> _mockDailySubRepo;
    private readonly Mock<IHomeworkAnnotationRepository> _mockAnnotationRepo;
    private readonly Mock<IUnitOfWork> _mockUow;
    private readonly Mock<ILogger<HomeworkDomainService>> _mockLogger;
    private readonly HomeworkDomainService _service;

    public VocabularyPlanDomainServiceTests()
    {
        _mockHomeworkRepo = new Mock<IHomeworkRepository>();
        _mockDetailRepo = new Mock<IHomeworkDetailRepository>();
        _mockLogRepo = new Mock<IHomeworkProcessLogRepository>();
        _mockDailySubRepo = new Mock<IHomeworkDailySubmissionRepository>();
        _mockAnnotationRepo = new Mock<IHomeworkAnnotationRepository>();
        _mockUow = new Mock<IUnitOfWork>();
        _mockLogger = new Mock<ILogger<HomeworkDomainService>>();

        _service = new HomeworkDomainService(
            _mockHomeworkRepo.Object,
            _mockDetailRepo.Object,
            _mockLogRepo.Object,
            _mockDailySubRepo.Object,
            _mockUow.Object,
            _mockLogger.Object,
            _mockAnnotationRepo.Object);
    }

    private static VocabularyPlanAssignmentItem Item(string studentId, Guid planId)
        => new() { StudentId = studentId, PlanId = planId };

    private static HomeworkModel MakeVocabularyRow(
        Guid id, string studentId, Guid planId, Guid operationId, Guid batchId, string? title = null)
        => new()
        {
            Id = id,
            StudentId = studentId,
            Subject = 3,
            Title = title,
            Status = (int)HomeworkStatus.Pending,
            HomeworkType = HomeworkTypeConstants.VocabularyPlan,
            TeacherId = Guid.NewGuid(),
            BatchId = batchId,
            PlanId = planId,
            OperationId = operationId,
        };

    #region CreateVocabularyPlanHomeworkAsync

    [Fact]
    public async Task Create_MultipleStudents_SharesBatchIdSubjectEnglishAndPlanId()
    {
        var teacherId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        var planA = Guid.NewGuid();
        var planB = Guid.NewGuid();
        var studentA = Guid.NewGuid().ToString();
        var studentB = Guid.NewGuid().ToString();
        var created = new List<HomeworkModel>();
        _mockHomeworkRepo
            .Setup(repository => repository.AddAsync(It.IsAny<HomeworkModel>()))
            .Callback<HomeworkModel>(created.Add)
            .Returns(Task.CompletedTask);
        _mockHomeworkRepo
            .Setup(repository => repository.GetByOperationIdAsync(operationId))
            .ReturnsAsync(new List<HomeworkModel>());
        _mockHomeworkRepo
            .Setup(repository => repository.GetByPlanIdsAsync(It.IsAny<List<Guid>>()))
            .ReturnsAsync(new List<HomeworkModel>());

        var result = await _service.CreateVocabularyPlanHomeworkAsync(
            teacherId, "Words Unit 1", "  Read every day.  ",
            new List<VocabularyPlanAssignmentItem>
            {
                Item(studentA, planA),
                Item(studentB, planB),
            },
            operationId);

        result.Should().HaveCount(2);
        created.Should().HaveCount(2);
        created.Select(homework => homework.BatchId).Distinct().Should().ContainSingle(
            "all rows of one request share the same batch id");
        created.Should().OnlyContain(homework => homework.Subject == 3,
            "vocabulary plan homework is fixed to the English subject");
        created.Should().OnlyContain(homework => homework.HomeworkType == HomeworkTypeConstants.VocabularyPlan);
        created.Should().OnlyContain(homework => homework.Status == (int)HomeworkStatus.Pending);
        created.Should().OnlyContain(homework => homework.TeacherId == teacherId);
        created.Should().OnlyContain(homework => homework.OperationId == operationId);
        created.Should().OnlyContain(homework => homework.PeriodDays == null);
        created.Should().OnlyContain(homework => homework.StartDate == null);
        created.Should().OnlyContain(homework => homework.Deadline == null);
        created.Should().OnlyContain(homework => homework.GradingType == null);
        created.Should().OnlyContain(homework => homework.AssignmentInstructions == "Read every day.");
        created.Single(homework => homework.StudentId == studentA).PlanId.Should().Be(planA);
        created.Single(homework => homework.StudentId == studentB).PlanId.Should().Be(planB);
        result.Should().BeEquivalentTo(created.Select(homework => homework.Id));
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task Create_DuplicateStudentPlanPair_KeptOnce()
    {
        var studentId = Guid.NewGuid().ToString();
        var planId = Guid.NewGuid();
        var created = new List<HomeworkModel>();
        _mockHomeworkRepo
            .Setup(repository => repository.AddAsync(It.IsAny<HomeworkModel>()))
            .Callback<HomeworkModel>(created.Add)
            .Returns(Task.CompletedTask);
        _mockHomeworkRepo
            .Setup(repository => repository.GetByOperationIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new List<HomeworkModel>());
        _mockHomeworkRepo
            .Setup(repository => repository.GetByPlanIdsAsync(It.IsAny<List<Guid>>()))
            .ReturnsAsync(new List<HomeworkModel>());

        var result = await _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), null, null,
            new List<VocabularyPlanAssignmentItem> { Item(studentId, planId), Item(studentId, planId) },
            Guid.NewGuid());

        result.Should().ContainSingle();
        created.Should().ContainSingle();
    }

    [Fact]
    public async Task Create_SameStudentTwoPlans_ThrowsInvalidRequest()
    {
        var studentId = Guid.NewGuid().ToString();
        var act = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), null, null,
            new List<VocabularyPlanAssignmentItem>
            {
                Item(studentId, Guid.NewGuid()),
                Item(studentId, Guid.NewGuid()),
            },
            Guid.NewGuid());

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
        _mockHomeworkRepo.Verify(repository => repository.AddAsync(It.IsAny<HomeworkModel>()), Times.Never);
    }

    [Fact]
    public async Task Create_SamePlanTwoStudents_ThrowsPlanAlreadyAssigned()
    {
        var planId = Guid.NewGuid();
        var act = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), null, null,
            new List<VocabularyPlanAssignmentItem>
            {
                Item(Guid.NewGuid().ToString(), planId),
                Item(Guid.NewGuid().ToString(), planId),
            },
            Guid.NewGuid());

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_PLAN_ALREADY_ASSIGNED");
        _mockHomeworkRepo.Verify(repository => repository.AddAsync(It.IsAny<HomeworkModel>()), Times.Never);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Create_NullOrEmptyItems_ThrowsStudentIdsRequired(int mode)
    {
        var items = mode == 0 ? null : new List<VocabularyPlanAssignmentItem>();

        var act = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), null, null, items, Guid.NewGuid());

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_STUDENT_IDS_REQUIRED");
    }

    [Fact]
    public async Task Create_BlankOrInvalidStudentId_ThrowsStudentIdsRequired()
    {
        var act = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), null, null,
            new List<VocabularyPlanAssignmentItem> { Item("   ", Guid.NewGuid()) },
            Guid.NewGuid());

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_STUDENT_IDS_REQUIRED");

        var actNonGuid = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), null, null,
            new List<VocabularyPlanAssignmentItem> { Item("not-a-guid", Guid.NewGuid()) },
            Guid.NewGuid());

        (await actNonGuid.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_STUDENT_IDS_REQUIRED");
    }

    [Fact]
    public async Task Create_EmptyPlanId_ThrowsInvalidRequest()
    {
        var act = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), null, null,
            new List<VocabularyPlanAssignmentItem> { Item(Guid.NewGuid().ToString(), Guid.Empty) },
            Guid.NewGuid());

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
    }

    [Fact]
    public async Task Create_EmptyTeacherId_ThrowsTeacherIdRequired()
    {
        var act = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.Empty, null, null,
            new List<VocabularyPlanAssignmentItem> { Item(Guid.NewGuid().ToString(), Guid.NewGuid()) },
            Guid.NewGuid());

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_TEACHER_ID_REQUIRED");
    }

    [Fact]
    public async Task Create_EmptyOperationId_ThrowsInvalidRequest()
    {
        var act = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), null, null,
            new List<VocabularyPlanAssignmentItem> { Item(Guid.NewGuid().ToString(), Guid.NewGuid()) },
            Guid.Empty);

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
    }

    [Fact]
    public async Task Create_OperationReplaySamePayload_ReturnsOriginalIdsWithoutNewRows()
    {
        var operationId = Guid.NewGuid();
        var studentId = Guid.NewGuid().ToString();
        var planId = Guid.NewGuid();
        var batchId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var existing = new List<HomeworkModel>
        {
            MakeVocabularyRow(firstId, studentId, planId, operationId, batchId, "Words Unit 1"),
            MakeVocabularyRow(secondId, Guid.NewGuid().ToString(), Guid.NewGuid(), operationId, batchId, "Words Unit 1"),
        };
        _mockHomeworkRepo
            .Setup(repository => repository.GetByOperationIdAsync(operationId))
            .ReturnsAsync(existing);

        var result = await _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), "Words Unit 1", null,
            new List<VocabularyPlanAssignmentItem>
            {
                Item(existing[0].StudentId, planId),
                Item(existing[1].StudentId, existing[1].PlanId!.Value),
            },
            operationId);

        result.Should().BeEquivalentTo(new List<Guid> { firstId, secondId },
            "a replay must return the originally created homework ids");
        _mockHomeworkRepo.Verify(repository => repository.AddAsync(It.IsAny<HomeworkModel>()), Times.Never);
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Never);
        _mockHomeworkRepo.Verify(repository => repository.GetByPlanIdsAsync(It.IsAny<List<Guid>>()), Times.Never,
            "a consistent replay must not run the duplicate-assignment check");
    }

    [Fact]
    public async Task Create_OperationReplayDifferentTitle_ThrowsOperationConflict()
    {
        var operationId = Guid.NewGuid();
        var studentId = Guid.NewGuid().ToString();
        var existing = new List<HomeworkModel>
        {
            MakeVocabularyRow(Guid.NewGuid(), studentId, Guid.NewGuid(), operationId, Guid.NewGuid(), "Words Unit 1"),
        };
        _mockHomeworkRepo
            .Setup(repository => repository.GetByOperationIdAsync(operationId))
            .ReturnsAsync(existing);

        var act = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), "Words Unit 2", null,
            new List<VocabularyPlanAssignmentItem> { Item(studentId, existing[0].PlanId!.Value) },
            operationId);

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_OPERATION_CONFLICT");
        _mockHomeworkRepo.Verify(repository => repository.AddAsync(It.IsAny<HomeworkModel>()), Times.Never);
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Create_OperationReplayDifferentItems_ThrowsOperationConflict()
    {
        var operationId = Guid.NewGuid();
        var existing = new List<HomeworkModel>
        {
            MakeVocabularyRow(Guid.NewGuid(), Guid.NewGuid().ToString(), Guid.NewGuid(), operationId, Guid.NewGuid()),
        };
        _mockHomeworkRepo
            .Setup(repository => repository.GetByOperationIdAsync(operationId))
            .ReturnsAsync(existing);

        var act = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), null, null,
            new List<VocabularyPlanAssignmentItem> { Item(Guid.NewGuid().ToString(), Guid.NewGuid()) },
            operationId);

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_OPERATION_CONFLICT");
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Create_PlanAlreadyAssigned_ThrowsConflictWithoutWrites()
    {
        var planId = Guid.NewGuid();
        _mockHomeworkRepo
            .Setup(repository => repository.GetByOperationIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new List<HomeworkModel>());
        _mockHomeworkRepo
            .Setup(repository => repository.GetByPlanIdsAsync(It.Is<List<Guid>>(ids => ids.Contains(planId))))
            .ReturnsAsync(new List<HomeworkModel> { MakeVocabularyRow(Guid.NewGuid(), Guid.NewGuid().ToString(), planId, Guid.NewGuid(), Guid.NewGuid()) });

        var act = () => _service.CreateVocabularyPlanHomeworkAsync(
            Guid.NewGuid(), null, null,
            new List<VocabularyPlanAssignmentItem> { Item(Guid.NewGuid().ToString(), planId) },
            Guid.NewGuid());

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_PLAN_ALREADY_ASSIGNED");
        _mockHomeworkRepo.Verify(repository => repository.AddAsync(It.IsAny<HomeworkModel>()), Times.Never);
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Never,
            "a rejected request must not persist anything");
    }

    #endregion

    #region Type guards

    private HomeworkModel VocabularyHomework()
        => MakeVocabularyRow(
            Guid.NewGuid(), Guid.NewGuid().ToString(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public async Task Submit_VocabularyPlan_ThrowsNotNormalAndWritesNothing()
    {
        var homework = VocabularyHomework();
        _mockHomeworkRepo.Setup(repository => repository.GetByIdAsync(homework.Id)).ReturnsAsync(homework);

        var act = () => _service.SubmitHomeworkAsync(
            homework.Id, homework.StudentId, new List<string> { "uploads/homework/a.jpg" }, "done");

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_NOT_NORMAL");
        _mockHomeworkRepo.Verify(repository => repository.UpdateAsync(It.IsAny<HomeworkModel>()), Times.Never);
        _mockDetailRepo.Verify(repository => repository.UpdateAsync(It.IsAny<HomeworkDetailModel>()), Times.Never);
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Review_VocabularyPlan_ThrowsNotNormalAndWritesNothing()
    {
        var homework = VocabularyHomework();
        _mockHomeworkRepo.Setup(repository => repository.GetByIdAsync(homework.Id)).ReturnsAsync(homework);

        var act = () => _service.ReviewHomeworkAsync(homework.Id, Guid.NewGuid().ToString(), "good", 95m);

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_NOT_NORMAL");
        _mockHomeworkRepo.Verify(repository => repository.UpdateAsync(It.IsAny<HomeworkModel>()), Times.Never);
        _mockDetailRepo.Verify(repository => repository.UpdateAsync(It.IsAny<HomeworkDetailModel>()), Times.Never);
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task SaveAnnotation_VocabularyPlan_ThrowsNotNormalAndWritesNothing()
    {
        var homework = VocabularyHomework();
        _mockHomeworkRepo.Setup(repository => repository.GetByIdAsync(homework.Id)).ReturnsAsync(homework);

        var act = () => _service.SaveAnnotationAsync(
            homework.Id, "uploads/homework/a.jpg", "{\"version\":1,\"marks\":[]}", Guid.NewGuid(), null);

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_NOT_NORMAL");
        _mockAnnotationRepo.Verify(repository => repository.AddAsync(It.IsAny<HomeworkAnnotationModel>()), Times.Never);
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task GetCalendar_VocabularyPlan_ThrowsNotPeriodic()
    {
        var homework = VocabularyHomework();
        var studentId = Guid.Parse(homework.StudentId);
        _mockHomeworkRepo.Setup(repository => repository.GetByIdAsync(homework.Id)).ReturnsAsync(homework);

        var act = () => _service.GetCalendarAsync(homework.Id, studentId);

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_NOT_PERIODIC");
        _mockDailySubRepo.Verify(
            repository => repository.GetByHomeworkAndStudentAsync(It.IsAny<Guid>(), It.IsAny<Guid>()),
            Times.Never);
    }

    [Fact]
    public async Task DailySubmit_VocabularyPlan_ThrowsNotPeriodicAndWritesNothing()
    {
        var homework = VocabularyHomework();
        var studentId = Guid.Parse(homework.StudentId);
        _mockHomeworkRepo.Setup(repository => repository.GetByIdAsync(homework.Id)).ReturnsAsync(homework);

        var act = () => _service.DailySubmitAsync(
            homework.Id, studentId, DateOnly.FromDateTime(DateTimeOffset.UtcNow.Date),
            new List<string> { "uploads/homework_daily/a.jpg" }, 480);

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_NOT_PERIODIC");
        _mockDailySubRepo.Verify(repository => repository.AddAsync(It.IsAny<HomeworkDailySubmissionModel>()), Times.Never);
        _mockHomeworkRepo.Verify(repository => repository.UpdateAsync(It.IsAny<HomeworkModel>()), Times.Never);
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task GetStudentProgress_VocabularyPlan_ThrowsNotPeriodic()
    {
        var homework = VocabularyHomework();
        _mockHomeworkRepo.Setup(repository => repository.GetByIdAsync(homework.Id)).ReturnsAsync(homework);

        var act = () => _service.GetStudentProgressAsync(homework.Id, Guid.NewGuid());

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_NOT_PERIODIC");
        _mockHomeworkRepo.Verify(repository => repository.GetSiblingsByBatchAsync(It.IsAny<HomeworkModel>()), Times.Never);
    }

    [Fact]
    public async Task GetStudentCalendarForTeacher_VocabularyPlan_ThrowsNotPeriodic()
    {
        var homework = VocabularyHomework();
        _mockHomeworkRepo.Setup(repository => repository.GetByIdAsync(homework.Id)).ReturnsAsync(homework);

        var act = () => _service.GetStudentCalendarForTeacherAsync(homework.Id, Guid.NewGuid());

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_NOT_PERIODIC");
        _mockHomeworkRepo.Verify(repository => repository.GetSiblingsByBatchAsync(It.IsAny<HomeworkModel>()), Times.Never);
    }

    [Fact]
    public async Task Delete_PendingVocabularyPlan_SucceedsLikeOtherTypes()
    {
        var homework = VocabularyHomework();
        _mockHomeworkRepo.Setup(repository => repository.GetByIdAsync(homework.Id)).ReturnsAsync(homework);

        var result = await _service.DeleteHomeworkAsync(homework.Id);

        result.Should().BeTrue("deletion keeps reusing the shared Pending-only rule");
        _mockHomeworkRepo.Verify(repository => repository.Remove(homework), Times.Once);
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Once);
    }

    #endregion

    #region GetVocabularyPlanByPlanIdsAsync

    [Fact]
    public async Task GetByPlanIds_EmptyList_ThrowsInvalidRequest()
    {
        var act = () => _service.GetVocabularyPlanByPlanIdsAsync(new List<Guid>());

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
    }

    [Fact]
    public async Task GetByPlanIds_MoreThan100_ThrowsInvalidRequest()
    {
        var planIds = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToList();

        var act = () => _service.GetVocabularyPlanByPlanIdsAsync(planIds);

        (await act.Should().ThrowAsync<HomeworkValidationException>())
            .Which.ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
        _mockHomeworkRepo.Verify(repository => repository.GetByPlanIdsAsync(It.IsAny<List<Guid>>()), Times.Never);
    }

    [Fact]
    public async Task GetByPlanIds_ValidList_DelegatesToRepository()
    {
        var planIds = new List<Guid> { Guid.NewGuid() };
        var rows = new List<HomeworkModel> { MakeVocabularyRow(Guid.NewGuid(), Guid.NewGuid().ToString(), planIds[0], Guid.NewGuid(), Guid.NewGuid()) };
        _mockHomeworkRepo
            .Setup(repository => repository.GetByPlanIdsAsync(planIds))
            .ReturnsAsync(rows);

        var result = await _service.GetVocabularyPlanByPlanIdsAsync(planIds);

        result.Should().BeEquivalentTo(rows);
    }

    #endregion
}
