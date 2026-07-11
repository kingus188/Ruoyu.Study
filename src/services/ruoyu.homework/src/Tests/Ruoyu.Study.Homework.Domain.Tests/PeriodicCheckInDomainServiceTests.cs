using System;
using System.Collections.Generic;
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

    #region CalculateScore — Scoring Engine

    [Fact]
    public void CalculateScore_FullAttendanceNoPenalty_ReturnsMaxScore()
    {
        // 10/10 days, avg score 1.0, penalty 0, all on time
        var result = HomeworkDomainService.CalculateScore(10, 10, new List<double> { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, 0, true);

        result.FinalScore.Should().Be(95);   // 60 + 30 + 5
        result.CompletionRate.Should().Be(1.0);
        result.Bonus.Should().Be(5);
        result.TotalPenalty.Should().Be(0);
    }

    [Fact]
    public void CalculateScore_HalfAttendance_ReturnsHalfCompletion()
    {
        // 5/10 days, avg score 0.8, penalty 5 (5 absences * 1.0), not all on time
        var result = HomeworkDomainService.CalculateScore(10, 5, new List<double> { 0.8, 0.8, 0.8, 0.8, 0.8 }, 5.0, false);

        result.FinalScore.Should().BeApproximately(49, 0.01); // (0.5*60) + (0.8*30) - 5 + 0 = 30+24-5 = 49
        result.CompletionRate.Should().Be(0.5);
        result.Bonus.Should().Be(0);
    }

    [Fact]
    public void CalculateScore_WithPenalty_DeductsFromScore()
    {
        // 8/10 days, avg score 0.9, penalty 2 (2 absences), not all on time
        var result = HomeworkDomainService.CalculateScore(10, 8, new List<double> { 0.9, 0.9, 0.9, 0.9, 0.9, 0.9, 0.9, 0.9 }, 2.0, false);

        // (0.8*60) + (0.9*30) - 2 + 0 = 48 + 27 - 2 = 73
        result.FinalScore.Should().Be(73);
        result.Bonus.Should().Be(0);
    }

    [Fact]
    public void CalculateScore_AllOnTimeButNotFullAttendance_NoBonus()
    {
        // 8/10 days (not full), all on time, no penalty
        var result = HomeworkDomainService.CalculateScore(10, 8, new List<double> { 1, 1, 1, 1, 1, 1, 1, 1 }, 0, true);

        // (0.8*60) + (1*30) - 0 + 0 = 48 + 30 = 78
        result.FinalScore.Should().Be(78);
        result.Bonus.Should().Be(0);
    }

    [Fact]
    public void CalculateScore_FullAttendanceButLate_NoBonus()
    {
        // 10/10 days, all on time = false
        var result = HomeworkDomainService.CalculateScore(10, 10, new List<double> { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, 0, false);

        result.FinalScore.Should().Be(90); // 60 + 30 + 0 (no bonus)
        result.Bonus.Should().Be(0);
    }

    [Fact]
    public void CalculateScore_ZeroDays_ReturnsZero()
    {
        var result = HomeworkDomainService.CalculateScore(10, 0, new List<double>(), 10, false);

        result.FinalScore.Should().Be(-10); // 0 + 0 - 10 + 0
        result.CompletionRate.Should().Be(0);
    }

    [Fact]
    public void CalculateScore_NoDailyScores_AvgIsZero()
    {
        var result = HomeworkDomainService.CalculateScore(10, 5, new List<double>(), 0, false);

        // (0.5*60) + (0*30) - 0 + 0 = 30
        result.FinalScore.Should().Be(30);
        result.AvgDailyScore.Should().Be(0);
    }

    [Fact]
    public void CalculateScore_PeriodDaysZero_ReturnsZeroCompletion()
    {
        var result = HomeworkDomainService.CalculateScore(0, 0, new List<double>(), 0, true);

        result.CompletionRate.Should().Be(0);
        result.Bonus.Should().Be(0); // periodDays == 0, no bonus
    }

    #endregion

    #region CreatePeriodicTaskAsync

    [Fact]
    public async Task CreatePeriodicTaskAsync_WithValidData_CreatesHomeworkPerStudent()
    {
        var studentIds = new List<string> { "student-1", "student-2" };
        var teacherId = Guid.NewGuid();

        var result = await _service.CreatePeriodicTaskAsync(
            studentIds, teacherId, 1, 3, "Daily English",
            PeriodModeConstants.WindowGrace, 10, 14,
            new DateOnly(2026, 7, 1));

        result.Should().HaveCount(2);
        _mockHomeworkRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkModel>()), Times.Exactly(2));
        _mockUow.Verify(x => x.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task CreatePeriodicTaskAsync_EmptyStudentIds_ThrowsValidation()
    {
        var act = () => _service.CreatePeriodicTaskAsync(
            new List<string>(), Guid.NewGuid(), 1, 3, "Test",
            PeriodModeConstants.WindowGrace, 10, 14, new DateOnly(2026, 7, 1));

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*Student IDs*");
    }

    [Fact]
    public async Task CreatePeriodicTaskAsync_InvalidPeriodDays_ThrowsValidation()
    {
        var act = () => _service.CreatePeriodicTaskAsync(
            new List<string> { "s1" }, Guid.NewGuid(), 1, 3, "Test",
            PeriodModeConstants.WindowGrace, 0, 14, new DateOnly(2026, 7, 1));

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*Period days*");
    }

    [Fact]
    public async Task CreatePeriodicTaskAsync_WindowLessThanPeriod_ThrowsValidation()
    {
        var act = () => _service.CreatePeriodicTaskAsync(
            new List<string> { "s1" }, Guid.NewGuid(), 1, 3, "Test",
            PeriodModeConstants.WindowGrace, 14, 10, new DateOnly(2026, 7, 1));

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*Window days*");
    }

    #endregion

    #region DailySubmitAsync

    [Fact]
    public async Task DailySubmitAsync_NewSubmission_CreatesSuccessfully()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = studentId.ToString(),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            StartDate = new DateOnly(2026, 7, 1),
            PeriodDays = 10,
            WindowDays = 14
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDailySubRepo.Setup(x => x.GetAsync(homeworkId, studentId, new DateOnly(2026, 7, 5)))
            .ReturnsAsync((HomeworkDailySubmissionModel?)null);

        var result = await _service.DailySubmitAsync(
            homeworkId, studentId, new DateOnly(2026, 7, 5),
            new List<string> { "img1.jpg" });

        result.Should().NotBeNull();
        result.Status.Should().Be(SubmissionStatusConstants.Submitted);
        result.Penalty.Should().Be(0);
        _mockDailySubRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkDailySubmissionModel>()), Times.Once);
    }

    [Fact]
    public async Task DailySubmitAsync_ExistingSubmission_UpdatesIdempotently()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var subDate = new DateOnly(2026, 7, 5);
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = studentId.ToString(),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            StartDate = new DateOnly(2026, 7, 1),
            PeriodDays = 10,
            WindowDays = 14
        };

        var existing = new HomeworkDailySubmissionModel
        {
            Id = Guid.NewGuid(),
            HomeworkId = homeworkId,
            StudentId = studentId,
            SubDate = subDate,
            ImagePaths = new List<string> { "old.jpg" },
            Status = SubmissionStatusConstants.Submitted
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDailySubRepo.Setup(x => x.GetAsync(homeworkId, studentId, subDate))
            .ReturnsAsync(existing);

        var result = await _service.DailySubmitAsync(
            homeworkId, studentId, subDate,
            new List<string> { "new1.jpg", "new2.jpg" });

        result.ImagePaths.Should().HaveCount(2);
        result.ImagePaths.Should().Contain("new1.jpg");
        _mockDailySubRepo.Verify(x => x.UpdateAsync(It.IsAny<HomeworkDailySubmissionModel>()), Times.Once);
        _mockDailySubRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkDailySubmissionModel>()), Times.Never);
    }

    [Fact]
    public async Task DailySubmitAsync_LateSubmission_SetsLateStatusAndPenalty()
    {
        var homeworkId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = studentId.ToString(),
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn,
            StartDate = new DateOnly(2026, 7, 1),
            PeriodDays = 10,
            WindowDays = 14 // window ends 7/14
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDailySubRepo.Setup(x => x.GetAsync(homeworkId, studentId, new DateOnly(2026, 7, 16)))
            .ReturnsAsync((HomeworkDailySubmissionModel?)null);

        var result = await _service.DailySubmitAsync(
            homeworkId, studentId, new DateOnly(2026, 7, 16), // past window end
            new List<string> { "late.jpg" });

        result.Status.Should().Be(SubmissionStatusConstants.Late);
        result.Penalty.Should().Be(0.5f);
    }

    [Fact]
    public async Task DailySubmitAsync_WrongStudent_ThrowsValidation()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = "student-1",
            HomeworkType = HomeworkTypeConstants.PeriodicCheckIn
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var act = () => _service.DailySubmitAsync(
            homeworkId, Guid.NewGuid(), new DateOnly(2026, 7, 5),
            new List<string> { "img.jpg" });

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*not the owner*");
    }

    [Fact]
    public async Task DailySubmitAsync_NormalHomework_ThrowsValidation()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = "student-1",
            HomeworkType = HomeworkTypeConstants.Normal
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var act = () => _service.DailySubmitAsync(
            homeworkId, Guid.Parse("student-1" == "student-1" ? Guid.NewGuid().ToString() : "student-1"),
            new DateOnly(2026, 7, 5), new List<string> { "img.jpg" });

        await act.Should().ThrowAsync<HomeworkValidationException>()
            .WithMessage("*not PeriodicCheckIn*");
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
            PeriodDays = 3,
            WindowDays = 5
        };

        var submissions = new List<HomeworkDailySubmissionModel>
        {
            new()
            {
                HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 1),
                Status = SubmissionStatusConstants.Submitted, ImagePaths = new List<string> { "a.jpg" }
            },
            new()
            {
                HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 3),
                Status = SubmissionStatusConstants.Late, Penalty = 0.5f, ImagePaths = new List<string> { "b.jpg" }
            }
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDailySubRepo.Setup(x => x.GetByHomeworkAndStudentAsync(homeworkId, studentId))
            .ReturnsAsync(submissions);

        var result = await _service.GetCalendarAsync(homeworkId, studentId);

        result.RequiredDays.Should().Be(3);
        result.WindowStart.Should().Be(startDate);
        result.WindowEnd.Should().Be(new DateOnly(2026, 7, 5));
        result.Submissions.Should().HaveCount(5); // 5 window days

        result.Submissions[0].Date.Should().Be(new DateOnly(2026, 7, 1));
        result.Submissions[0].Status.Should().Be(SubmissionStatusConstants.Submitted);
        result.Submissions[0].ImageCount.Should().Be(1);

        result.Submissions[1].Date.Should().Be(new DateOnly(2026, 7, 2));
        result.Submissions[1].Status.Should().Be(SubmissionStatusConstants.Absent);

        result.Submissions[2].Date.Should().Be(new DateOnly(2026, 7, 3));
        result.Submissions[2].Status.Should().Be(SubmissionStatusConstants.Late);
        result.Submissions[2].Penalty.Should().Be(0.5f);

        result.Submissions[3].Status.Should().Be(SubmissionStatusConstants.Absent);
        result.Submissions[4].Status.Should().Be(SubmissionStatusConstants.Absent);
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
            Status = 1 // Pending
        };

        var submissions = new List<HomeworkDailySubmissionModel>
        {
            new() { HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 1), Status = SubmissionStatusConstants.Submitted, Score = 0.8f },
            new() { HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 2), Status = SubmissionStatusConstants.Submitted, Score = 0.9f },
            new() { HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 3), Status = SubmissionStatusConstants.Late, Penalty = 0.5f },
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockHomeworkRepo.Setup(x => x.GetSiblingsByTaskConfigAsync(homework)).ReturnsAsync(new List<HomeworkModel> { homework });
        _mockDailySubRepo.Setup(x => x.GetByHomeworkIdsAsync(It.Is<List<Guid>>(l => l.Contains(homeworkId)))).ReturnsAsync(submissions);

        var result = await _service.GetStudentsProgressAsync(homeworkId);

        result.Should().HaveCount(1);
        result[0].StudentId.Should().Be(studentId.ToString());
        result[0].ActualDays.Should().Be(3);
        result[0].CompletionRate.Should().BeApproximately(0.3, 0.01);
        result[0].FinalScore.Should().BeGreaterThan(0);
        result[0].Status.Should().Be("in_progress");
    }

    [Fact]
    public async Task GetStudentsProgressAsync_MultipleStudentsInBatch_ReturnsAllStudents()
    {
        // R1 修复验证：教师指派 2 个学生的 PeriodicCheckIn 批次，应返回 2 个学生进度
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
            WindowDays = 14,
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
            WindowDays = 14,
            Status = 1
        };

        var siblings = new List<HomeworkModel> { homework1, homework2 };

        var submissions = new List<HomeworkDailySubmissionModel>
        {
            // student1 提交 2 天
            new() { HomeworkId = homework1Id, StudentId = student1Id, SubDate = new DateOnly(2026, 7, 1), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
            new() { HomeworkId = homework1Id, StudentId = student1Id, SubDate = new DateOnly(2026, 7, 2), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
            // student2 提交 5 天
            new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 1), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
            new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 2), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
            new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 3), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
            new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 4), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
            new() { HomeworkId = homework2Id, StudentId = student2Id, SubDate = new DateOnly(2026, 7, 5), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow },
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homework1Id)).ReturnsAsync(homework1);
        _mockHomeworkRepo.Setup(x => x.GetSiblingsByTaskConfigAsync(homework1)).ReturnsAsync(siblings);
        _mockDailySubRepo.Setup(x => x.GetByHomeworkIdsAsync(It.Is<List<Guid>>(l => l.Contains(homework1Id) && l.Contains(homework2Id))))
            .ReturnsAsync(submissions);

        var result = await _service.GetStudentsProgressAsync(homework1Id);

        result.Should().HaveCount(2);
        result.Should().Contain(p => p.StudentId == student1Id.ToString() && p.ActualDays == 2);
        result.Should().Contain(p => p.StudentId == student2Id.ToString() && p.ActualDays == 5);
        // 两个学生 completion_rate 都基于同一 periodDays=10
        result.Single(p => p.StudentId == student1Id.ToString()).CompletionRate.Should().BeApproximately(0.2, 0.01);
        result.Single(p => p.StudentId == student2Id.ToString()).CompletionRate.Should().BeApproximately(0.5, 0.01);
    }

    [Fact]
    public async Task GetStudentsProgressAsync_SingleStudent_NoSiblings_DegradedToCurrentBehavior()
    {
        // 边界：若 sibling 查询只返回自身，退化为单学生行为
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

        var submissions = new List<HomeworkDailySubmissionModel>
        {
            new() { HomeworkId = homeworkId, StudentId = studentId, SubDate = new DateOnly(2026, 7, 1), Status = SubmissionStatusConstants.Submitted, SubmittedAt = DateTimeOffset.UtcNow }
        };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockHomeworkRepo.Setup(x => x.GetSiblingsByTaskConfigAsync(homework)).ReturnsAsync(new List<HomeworkModel> { homework });
        _mockDailySubRepo.Setup(x => x.GetByHomeworkIdsAsync(It.IsAny<List<Guid>>())).ReturnsAsync(submissions);

        var result = await _service.GetStudentsProgressAsync(homeworkId);

        result.Should().HaveCount(1);
        result[0].StudentId.Should().Be(studentId.ToString());
        result[0].ActualDays.Should().Be(1);
        result[0].CompletionRate.Should().BeApproximately(0.2, 0.01);
    }

    #endregion
}
