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

public class PeriodicCheckInDomainServiceTests
{
    private readonly Mock<IHomeworkRepository> _mockHomeworkRepo;
    private readonly Mock<IHomeworkDetailRepository> _mockDetailRepo;
    private readonly Mock<IHomeworkProcessLogRepository> _mockLogRepo;
    private readonly Mock<IHomeworkDailySubmissionRepository> _mockDailySubRepo;
    private readonly Mock<IUnitOfWork> _mockUow;
    private readonly Mock<ILogger<HomeworkDomainService>> _mockLogger;
    private readonly HomeworkDomainService _service;

    public PeriodicCheckInDomainServiceTests()
    {
        _mockHomeworkRepo = new Mock<IHomeworkRepository>();
        _mockDetailRepo = new Mock<IHomeworkDetailRepository>();
        _mockLogRepo = new Mock<IHomeworkProcessLogRepository>();
        _mockDailySubRepo = new Mock<IHomeworkDailySubmissionRepository>();
        _mockUow = new Mock<IUnitOfWork>();
        _mockLogger = new Mock<ILogger<HomeworkDomainService>>();

        _service = new HomeworkDomainService(
            _mockHomeworkRepo.Object,
            _mockDetailRepo.Object,
            _mockLogRepo.Object,
            _mockDailySubRepo.Object,
            _mockUow.Object,
            _mockLogger.Object);
    }

    private static DateOnly UserToday(int timezoneOffsetMinutes = 0)
    {
        var userLocalNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(timezoneOffsetMinutes));
        return DateOnly.FromDateTime(userLocalNow.Date);
    }

    #region CreatePeriodicTaskAsync

    [Fact]
    public async Task CreatePeriodicTaskAsync_WithValidData_CreatesHomeworkPerStudent()
    {
        var studentIds = new List<string> { "student-1", "student-2" };
        var teacherId = Guid.NewGuid();

        var result = await _service.CreatePeriodicTaskAsync(
            studentIds, teacherId, 1, "Daily English", 10, new DateOnly(2026, 7, 1));

        result.Should().HaveCount(2);
        _mockHomeworkRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkModel>()), Times.Exactly(2));
        _mockUow.Verify(x => x.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task CreatePeriodicTaskAsync_EmptyStudentIds_ThrowsValidation()
    {
        var act = () => _service.CreatePeriodicTaskAsync(
            new List<string>(), Guid.NewGuid(), 1, "Test", 10, new DateOnly(2026, 7, 1));

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*Student IDs*");
    }

    [Fact]
    public async Task CreatePeriodicTaskAsync_InvalidPeriodDays_ThrowsValidation()
    {
        var act = () => _service.CreatePeriodicTaskAsync(
            new List<string> { "s1" }, Guid.NewGuid(), 1, "Test", 0, new DateOnly(2026, 7, 1));

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*Period days*");
    }

    [Fact]
    public async Task CreatePeriodicTaskAsync_InvalidSubject_ThrowsValidation()
    {
        var act = () => _service.CreatePeriodicTaskAsync(
            new List<string> { "s1" }, Guid.NewGuid(), 99, "Test", 10, new DateOnly(2026, 7, 1));

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*Subject value invalid*");
    }

    #endregion

    #region DailySubmitAsync

    [Fact]
    public async Task DailySubmitAsync_NewSubmission_CreatesSuccessfully()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var today = UserToday();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = studentId.ToString(),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            StartDate = today.AddDays(-2),
            PeriodDays = 10,
            Status = (int)HomeworkStatus.Pending
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDailySubRepo.Setup(x => x.GetAsync(homeworkId, studentId, today))
            .ReturnsAsync((HomeworkDailySubmissionModel?)null);

        var result = await _service.DailySubmitAsync(
            homeworkId, studentId, today, new List<string> { "img1.jpg" }, 0);

        result.Should().NotBeNull();
        result.Status.Should().Be(SubmissionStatusConstants.Submitted);
        _mockDailySubRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkDailySubmissionModel>()), Times.Once);
        _mockHomeworkRepo.Verify(x => x.UpdateAsync(It.IsAny<HomeworkModel>()), Times.Once);
    }

    [Fact]
    public async Task DailySubmitAsync_ExistingSubmission_UpdatesIdempotently()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var today = UserToday();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = studentId.ToString(),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            StartDate = today.AddDays(-1),
            PeriodDays = 10
        };

        var existing = new HomeworkDailySubmissionModel
        {
            Id = Guid.NewGuid(),
            HomeworkId = homeworkId,
            StudentId = studentId,
            SubDate = today,
            ImagePaths = new List<string> { "old.jpg" },
            Status = SubmissionStatusConstants.Submitted
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDailySubRepo.Setup(x => x.GetAsync(homeworkId, studentId, today)).ReturnsAsync(existing);

        var result = await _service.DailySubmitAsync(
            homeworkId, studentId, today, new List<string> { "new1.jpg", "new2.jpg" }, 0);

        result.ImagePaths.Should().HaveCount(2);
        result.ImagePaths.Should().ContainInOrder("new1.jpg", "new2.jpg");
        _mockDailySubRepo.Verify(x => x.UpdateAsync(It.IsAny<HomeworkDailySubmissionModel>()), Times.Once);
        _mockDailySubRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkDailySubmissionModel>()), Times.Never);
    }

    [Fact]
    public async Task DailySubmitAsync_WrongStudent_ThrowsValidation()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = "student-1",
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            StartDate = UserToday(),
            PeriodDays = 10
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var act = () => _service.DailySubmitAsync(
            homeworkId, Guid.NewGuid(), UserToday(), new List<string> { "img.jpg" }, 0);

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*not the owner*");
    }

    [Fact]
    public async Task DailySubmitAsync_NormalHomework_ThrowsValidation()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = studentId.ToString(),
            HomeworkType = HomeworkTypeConstants.Normal,
            StartDate = UserToday(),
            PeriodDays = 10
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var act = () => _service.DailySubmitAsync(
            homeworkId, studentId, UserToday(), new List<string> { "img.jpg" }, 0);

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*not PeriodicCheckIn*");
    }

    [Fact]
    public async Task DailySubmitAsync_OutOfRange_ThrowsValidation()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var today = UserToday();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = studentId.ToString(),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            StartDate = today,
            PeriodDays = 10
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var act = () => _service.DailySubmitAsync(
            homeworkId, studentId, today.AddDays(10), new List<string> { "img.jpg" }, 0);

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*out of task range*");
    }

    [Fact]
    public async Task DailySubmitAsync_NotToday_ThrowsValidation()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var today = UserToday();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = studentId.ToString(),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            StartDate = today.AddDays(-5),
            PeriodDays = 10
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var act = () => _service.DailySubmitAsync(
            homeworkId, studentId, today.AddDays(-1), new List<string> { "img.jpg" }, 0);

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*Can only submit for today*");
    }

    #endregion

    #region GetCalendarAsync

    [Fact]
    public async Task GetCalendarAsync_ReturnsCorrectDayEntries()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var startDate = new DateOnly(2026, 7, 1);
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            StartDate = startDate,
            PeriodDays = 3
        };

        var submissions = new List<HomeworkDailySubmissionModel>
        {
            new()
            {
                HomeworkId = homeworkId,
                StudentId = studentId,
                SubDate = new DateOnly(2026, 7, 1),
                Status = SubmissionStatusConstants.Submitted,
                ImagePaths = new List<string> { "a.jpg" }
            }
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDailySubRepo.Setup(x => x.GetByHomeworkAndStudentAsync(homeworkId, studentId))
            .ReturnsAsync(submissions);

        var result = await _service.GetCalendarAsync(homeworkId, studentId);

        result.RequiredDays.Should().Be(3);
        result.WindowStart.Should().Be(startDate);
        result.WindowEnd.Should().Be(new DateOnly(2026, 7, 3));
        result.Submissions.Should().HaveCount(3);

        result.Submissions[0].Date.Should().Be(new DateOnly(2026, 7, 1));
        result.Submissions[0].Status.Should().Be(SubmissionStatusConstants.Submitted);
        result.Submissions[0].ImageCount.Should().Be(1);

        result.Submissions[1].Date.Should().Be(new DateOnly(2026, 7, 2));
        result.Submissions[1].Status.Should().Be(SubmissionStatusConstants.Absent);

        result.Submissions[2].Date.Should().Be(new DateOnly(2026, 7, 3));
        result.Submissions[2].Status.Should().Be(SubmissionStatusConstants.Absent);
    }

    [Fact]
    public async Task GetCalendarAsync_NonPeriodicHomework_ThrowsValidation()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            HomeworkType = HomeworkTypeConstants.Normal
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var act = () => _service.GetCalendarAsync(homeworkId, Guid.NewGuid());

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*not PeriodicCheckIn*");
    }

    #endregion

    #region GetStudentsProgressAsync

    [Fact]
    public async Task GetStudentsProgressAsync_CalculatesProgressCorrectly()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var teacherId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = studentId.ToString(),
            TeacherId = teacherId,
            Title = "10-day vocab",
            StartDate = new DateOnly(2026, 7, 1),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            PeriodDays = 10,
            Status = 1
        };

        var submissions = new List<HomeworkDailySubmissionModel>
        {
            new() { HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 1), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
            new() { HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 2), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
            new() { HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 3), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow }
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockHomeworkRepo.Setup(x => x.GetSiblingsByTaskConfigAsync(homework))
            .ReturnsAsync(new List<HomeworkModel> { homework });
        _mockDailySubRepo.Setup(x => x.GetByHomeworkIdsAsync(It.Is<List<Guid>>(l => l.Contains(homeworkId))))
            .ReturnsAsync(submissions);

        var result = await _service.GetStudentsProgressAsync(homeworkId);

        result.Should().HaveCount(1);
        result[0].StudentId.Should().Be(studentId.ToString());
        result[0].ActualDays.Should().Be(3);
        result[0].RequiredDays.Should().Be(10);
        result[0].CompletionRate.Should().BeApproximately(0.3, 0.01);
        result[0].LastSubmittedOn.Should().Be(new DateOnly(2026, 7, 3));
    }

    [Fact]
    public async Task GetStudentsProgressAsync_MultipleStudentsInBatch_ReturnsAllStudents()
    {
        var teacherId = Guid.NewGuid();
        var student1Id = Guid.NewGuid();
        var student2Id = Guid.NewGuid();
        var homework1Id = Guid.NewGuid();
        var homework2Id = Guid.NewGuid();

        var homework1 = new HomeworkModel
        {
            Id = homework1Id,
            StudentId = student1Id.ToString(),
            TeacherId = teacherId,
            Title = "10-day vocab",
            StartDate = new DateOnly(2026, 7, 1),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            PeriodDays = 10,
            Status = 1
        };
        var homework2 = new HomeworkModel
        {
            Id = homework2Id,
            StudentId = student2Id.ToString(),
            TeacherId = teacherId,
            Title = "10-day vocab",
            StartDate = new DateOnly(2026, 7, 1),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            PeriodDays = 10,
            Status = 1
        };

        var siblings = new List<HomeworkModel> { homework1, homework2 };

        var submissions = new List<HomeworkDailySubmissionModel>
        {
            new() { HomeworkId = homework1Id, StudentId = student1Id, SubDate = new DateOnly(2026, 7, 1), Status = SubmissionStatusConstants.Submitted },
            new() { HomeworkId = homework1Id, StudentId = student1Id, SubDate = new DateOnly(2026, 7, 2), Status = SubmissionStatusConstants.Submitted },
            new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 1), Status = SubmissionStatusConstants.Submitted },
            new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 2), Status = SubmissionStatusConstants.Submitted },
            new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 3), Status = SubmissionStatusConstants.Submitted }
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homework1Id)).ReturnsAsync(homework1);
        _mockHomeworkRepo.Setup(x => x.GetSiblingsByTaskConfigAsync(homework1)).ReturnsAsync(siblings);
        _mockDailySubRepo.Setup(x => x.GetByHomeworkIdsAsync(It.Is<List<Guid>>(l => l.Contains(homework1Id) && l.Contains(homework2Id))))
            .ReturnsAsync(submissions);

        var result = await _service.GetStudentsProgressAsync(homework1Id);

        result.Should().HaveCount(2);
        result.Should().Contain(p => p.StudentId == student1Id.ToString() && p.ActualDays == 2);
        result.Should().Contain(p => p.StudentId == student2Id.ToString() && p.ActualDays == 3);
        result.Single(p => p.StudentId == student1Id.ToString()).CompletionRate.Should().BeApproximately(0.2, 0.01);
        result.Single(p => p.StudentId == student2Id.ToString()).CompletionRate.Should().BeApproximately(0.3, 0.01);
    }

    [Fact]
    public async Task GetStudentsProgressAsync_NoSubmissions_ReturnsStudentWithZeroProgress()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = studentId.ToString(),
            TeacherId = Guid.NewGuid(),
            Title = "Solo task",
            StartDate = new DateOnly(2026, 7, 1),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            PeriodDays = 5,
            Status = 1
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockHomeworkRepo.Setup(x => x.GetSiblingsByTaskConfigAsync(homework))
            .ReturnsAsync(new List<HomeworkModel> { homework });
        _mockDailySubRepo.Setup(x => x.GetByHomeworkIdsAsync(It.IsAny<List<Guid>>()))
            .ReturnsAsync(new List<HomeworkDailySubmissionModel>());

        var result = await _service.GetStudentsProgressAsync(homeworkId);

        result.Should().ContainSingle();
        result[0].StudentId.Should().Be(studentId.ToString());
        result[0].ActualDays.Should().Be(0);
        result[0].CompletionRate.Should().Be(0);
    }

    #endregion
}
