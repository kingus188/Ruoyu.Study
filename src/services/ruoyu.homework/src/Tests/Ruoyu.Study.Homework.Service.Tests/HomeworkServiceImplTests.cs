using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.Homework.Contract.Protos;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Repositories;
using Ruoyu.Study.Homework.Domain.Services;
using Ruoyu.Study.Homework.Service;

namespace Ruoyu.Study.Homework.Service.Tests;

public class HomeworkServiceImplTests
{
    private readonly Mock<IHomeworkRepository> _mockHomeworkRepo;
    private readonly Mock<IHomeworkDetailRepository> _mockDetailRepo;
    private readonly Mock<IHomeworkProcessLogRepository> _mockLogRepo;
    private readonly Mock<IHomeworkDailySubmissionRepository> _mockDailySubRepo;
    private readonly Mock<IUnitOfWork> _mockUow;
    private readonly Mock<ILogger<HomeworkDomainService>> _mockLogger;
    private readonly HomeworkDomainService _domainService;
    private readonly HomeworkServiceImpl _service;

    public HomeworkServiceImplTests()
    {
        _mockHomeworkRepo = new Mock<IHomeworkRepository>();
        _mockDetailRepo = new Mock<IHomeworkDetailRepository>();
        _mockLogRepo = new Mock<IHomeworkProcessLogRepository>();
        _mockDailySubRepo = new Mock<IHomeworkDailySubmissionRepository>();
        _mockUow = new Mock<IUnitOfWork>();
        _mockLogger = new Mock<ILogger<HomeworkDomainService>>();

        _domainService = new HomeworkDomainService(
            _mockHomeworkRepo.Object,
            _mockDetailRepo.Object,
            _mockLogRepo.Object,
            _mockDailySubRepo.Object,
            _mockUow.Object,
            _mockLogger.Object);

        _service = new HomeworkServiceImpl(_domainService);
    }

    private static ServerCallContext CreateContext() => TestServerCallContextImpl.Create();

    // ==================== CreateHomework ====================

    [Fact]
    public async Task CreateHomework_WithEmptyStudentId_ThrowsInvalidArgument()
    {
        var request = new CreateHomeworkRequest
        {
            StudentId = "",
            Subject = 1,
            Grade = 3,
            ImagePaths = { "img.jpg" }
        };

        var act = async () => await _service.CreateHomework(request, CreateContext());

        var ex = (await act.Should().ThrowAsync<RpcException>()).Subject.Single();
        ex.StatusCode.Should().Be(StatusCode.InvalidArgument);
        ex.Status.Detail.Should().Contain("学生ID");
    }

    [Fact]
    public async Task CreateHomework_WithWhitespaceStudentId_ThrowsInvalidArgument()
    {
        var request = new CreateHomeworkRequest
        {
            StudentId = "   ",
            Subject = 1,
            Grade = 3,
            ImagePaths = { "img.jpg" }
        };

        var act = async () => await _service.CreateHomework(request, CreateContext());

        var ex = (await act.Should().ThrowAsync<RpcException>()).Subject.Single();
        ex.StatusCode.Should().Be(StatusCode.InvalidArgument);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10)]
    public async Task CreateHomework_WithInvalidSubject_ThrowsInvalidArgument(int subject)
    {
        var request = new CreateHomeworkRequest
        {
            StudentId = "student-1",
            Subject = subject,
            Grade = 3,
            ImagePaths = { "img.jpg" }
        };

        var act = async () => await _service.CreateHomework(request, CreateContext());

        var ex = (await act.Should().ThrowAsync<RpcException>()).Subject.Single();
        ex.StatusCode.Should().Be(StatusCode.InvalidArgument);
        ex.Status.Detail.Should().Contain("学科");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(13)]
    public async Task CreateHomework_WithInvalidGrade_ThrowsInvalidArgument(int grade)
    {
        var request = new CreateHomeworkRequest
        {
            StudentId = "student-1",
            Subject = 1,
            Grade = grade,
            ImagePaths = { "img.jpg" }
        };

        var act = async () => await _service.CreateHomework(request, CreateContext());

        var ex = (await act.Should().ThrowAsync<RpcException>()).Subject.Single();
        ex.StatusCode.Should().Be(StatusCode.InvalidArgument);
        ex.Status.Detail.Should().Contain("年级");
    }

    [Fact]
    public async Task CreateHomework_WithoutImagesAndComments_ThrowsInvalidArgument()
    {
        var request = new CreateHomeworkRequest
        {
            StudentId = "student-1",
            Subject = 1,
            Grade = 3
        };

        var act = async () => await _service.CreateHomework(request, CreateContext());

        var ex = (await act.Should().ThrowAsync<RpcException>()).Subject.Single();
        ex.StatusCode.Should().Be(StatusCode.InvalidArgument);
        ex.Status.Detail.Should().Contain("不能同时为空");
    }

    [Fact]
    public async Task CreateHomework_WithOnlyComments_Succeeds()
    {
        var request = new CreateHomeworkRequest
        {
            StudentId = "student-1",
            Subject = 1,
            Grade = 3,
            Comments = "only comments"
        };

        var response = await _service.CreateHomework(request, CreateContext());

        response.Success.Should().BeTrue();
        response.HomeworkId.Should().NotBeEmpty();
        _mockHomeworkRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkModel>()), Times.Once);
        _mockDetailRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkDetailModel>()), Times.Once);
        _mockUow.Verify(x => x.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task CreateHomework_WithOnlyImages_Succeeds()
    {
        var request = new CreateHomeworkRequest
        {
            StudentId = "student-1",
            Subject = 1,
            Grade = 3,
            ImagePaths = { "img1.jpg", "img2.jpg" }
        };

        var response = await _service.CreateHomework(request, CreateContext());

        response.Success.Should().BeTrue();
        response.HomeworkId.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CreateHomework_WithDeadline_ParsesDeadline()
    {
        var request = new CreateHomeworkRequest
        {
            StudentId = "student-1",
            Subject = 1,
            Grade = 3,
            Comments = "with deadline",
            Deadline = "2026-12-31T23:59:59Z"
        };

        HomeworkModel? capturedHomework = null;
        _mockHomeworkRepo.Setup(x => x.AddAsync(It.IsAny<HomeworkModel>()))
            .Callback<HomeworkModel>(h => capturedHomework = h)
            .Returns(Task.CompletedTask);

        var response = await _service.CreateHomework(request, CreateContext());

        response.Success.Should().BeTrue();
        capturedHomework.Should().NotBeNull();
        capturedHomework!.Deadline.Should().NotBeNull();
        capturedHomework.Deadline!.Value.Year.Should().Be(2026);
    }

    [Fact]
    public async Task CreateHomework_WhenDomainValidationFails_ThrowsInvalidArgument()
    {
        // Domain 层会校验图片不超过 9 张，触发 HomeworkValidationException
        var request = new CreateHomeworkRequest
        {
            StudentId = "student-1",
            Subject = 1,
            Grade = 3,
            ImagePaths = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10" }
        };

        var act = async () => await _service.CreateHomework(request, CreateContext());

        var ex = (await act.Should().ThrowAsync<RpcException>()).Subject.Single();
        ex.StatusCode.Should().Be(StatusCode.InvalidArgument);
        ex.Status.Detail.Should().Contain("不能超过9张");
    }

    [Fact]
    public async Task CreateHomework_WithValidInput_ReturnsHomeworkId()
    {
        var request = new CreateHomeworkRequest
        {
            StudentId = "student-1",
            Subject = 2,
            Grade = 5,
            Title = "Math Homework",
            ImagePaths = { "img1.jpg" },
            Comments = "test comments",
            Deadline = "2026-12-31T23:59:59Z"
        };

        var response = await _service.CreateHomework(request, CreateContext());

        response.Success.Should().BeTrue();
        Guid.Parse(response.HomeworkId).Should().NotBe(Guid.Empty);
    }

    // ==================== GetHomework ====================

    [Fact]
    public async Task GetHomework_WhenNotExists_ThrowsNotFound()
    {
        var homeworkId = Guid.NewGuid();
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync((HomeworkModel?)null);

        var request = new GetHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-1"
        };

        var act = async () => await _service.GetHomework(request, CreateContext());

        var ex = (await act.Should().ThrowAsync<RpcException>()).Subject.Single();
        ex.StatusCode.Should().Be(StatusCode.NotFound);
    }

    [Fact]
    public async Task GetHomework_WhenStudentIdMismatch_ThrowsNotFound()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId, StudentId = "student-1" };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDetailRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync((HomeworkDetailModel?)null);

        var request = new GetHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-2"
        };

        var act = async () => await _service.GetHomework(request, CreateContext());

        var ex = (await act.Should().ThrowAsync<RpcException>()).Subject.Single();
        ex.StatusCode.Should().Be(StatusCode.NotFound);
    }

    [Fact]
    public async Task GetHomework_WhenExistsButNoDetail_ReturnsHomeworkOnly()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = "student-1",
            Subject = 1,
            Grade = 3,
            Title = "Test",
            Status = (int)HomeworkStatus.Pending,
            CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDetailRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync((HomeworkDetailModel?)null);

        var request = new GetHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-1"
        };

        var response = await _service.GetHomework(request, CreateContext());

        response.Homework.Should().NotBeNull();
        response.Homework.StudentId.Should().Be("student-1");
        response.Homework.Subject.Should().Be(1);
        response.Homework.Status.Should().Be(HomeworkStatus.Pending);
        response.Detail.Should().BeNull();
    }

    [Fact]
    public async Task GetHomework_WhenExistsWithDetail_ReturnsBoth()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = "student-1",
            Subject = 2,
            Grade = 4,
            Title = "WithTitle",
            Status = (int)HomeworkStatus.Submitted,
            Deadline = new DateTimeOffset(2026, 6, 30, 12, 0, 0, TimeSpan.Zero),
            CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            UpdatedAt = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero)
        };
        var detail = new HomeworkDetailModel
        {
            HomeworkId = homeworkId,
            ImagePaths = new List<string> { "img1.jpg", "img2.jpg" },
            Comments = "some comments"
        };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDetailRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync(detail);

        var request = new GetHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-1"
        };

        var response = await _service.GetHomework(request, CreateContext());

        response.Homework.Should().NotBeNull();
        response.Homework.Title.Should().Be("WithTitle");
        response.Homework.Deadline.Should().NotBeEmpty();
        response.Homework.CreatedAt.Should().NotBeEmpty();
        response.Homework.UpdatedAt.Should().NotBeEmpty();
        response.Detail.Should().NotBeNull();
        response.Detail!.HomeworkId.Should().Be(homeworkId.ToString());
        response.Detail.ImagePaths.Should().HaveCount(2);
        response.Detail.Comments.Should().Be("some comments");
    }

    [Fact]
    public async Task GetHomework_WhenCreatedAtMinValue_ReturnsEmptyCreatedAtString()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = homeworkId,
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            Status = (int)HomeworkStatus.Pending,
            CreatedAt = DateTimeOffset.MinValue
        };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDetailRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync((HomeworkDetailModel?)null);

        var request = new GetHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-1"
        };

        var response = await _service.GetHomework(request, CreateContext());

        response.Homework.CreatedAt.Should().BeEmpty();
        response.Homework.Deadline.Should().BeEmpty();
        response.Homework.UpdatedAt.Should().BeEmpty();
    }

    // ==================== GetHomeworkList ====================

    [Fact]
    public async Task GetHomeworkList_WithMultipleItems_ReturnsItemsAndPageMeta()
    {
        var items = new List<HomeworkModel>
        {
            new() { Id = Guid.NewGuid(), StudentId = "student-1", Subject = 1, Grade = 3 },
            new() { Id = Guid.NewGuid(), StudentId = "student-1", Subject = 2, Grade = 4 }
        };
        _mockHomeworkRepo.Setup(x => x.GetListAsync("student-1", 0, 0, 0, 1, 10))
            .ReturnsAsync((items, 2));

        var request = new GetHomeworkListRequest
        {
            StudentId = "student-1",
            Page = 1,
            Size = 10
        };

        var response = await _service.GetHomeworkList(request, CreateContext());

        response.Items.Should().HaveCount(2);
        response.PageMeta.Page.Should().Be(1);
        response.PageMeta.Size.Should().Be(10);
        response.PageMeta.TotalCount.Should().Be(2);
        response.PageMeta.TotalPages.Should().Be(1);
    }

    [Fact]
    public async Task GetHomeworkList_WithEmptyResult_ReturnsEmptyItems()
    {
        _mockHomeworkRepo.Setup(x => x.GetListAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync((new List<HomeworkModel>(), 0));

        var request = new GetHomeworkListRequest
        {
            StudentId = "student-1",
            Page = 1,
            Size = 10
        };

        var response = await _service.GetHomeworkList(request, CreateContext());

        response.Items.Should().BeEmpty();
        response.PageMeta.TotalCount.Should().Be(0);
        response.PageMeta.TotalPages.Should().Be(0);
    }

    [Fact]
    public async Task GetHomeworkList_WithNonDivisibleTotal_ComputesTotalPagesCeil()
    {
        _mockHomeworkRepo.Setup(x => x.GetListAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync((new List<HomeworkModel>(), 25));

        var request = new GetHomeworkListRequest
        {
            StudentId = "student-1",
            Page = 1,
            Size = 10
        };

        var response = await _service.GetHomeworkList(request, CreateContext());

        response.PageMeta.TotalCount.Should().Be(25);
        response.PageMeta.TotalPages.Should().Be(3); // ceil(25/10) = 3
    }

    // ==================== UpdateHomework ====================

    [Fact]
    public async Task UpdateHomework_WithEmptyHomeworkId_ThrowsInvalidArgument()
    {
        var request = new UpdateHomeworkRequest
        {
            HomeworkId = "",
            Title = "Updated"
        };

        var act = async () => await _service.UpdateHomework(request, CreateContext());

        var ex = (await act.Should().ThrowAsync<RpcException>()).Subject.Single();
        ex.StatusCode.Should().Be(StatusCode.InvalidArgument);
        ex.Status.Detail.Should().Contain("作业ID");
    }

    [Fact]
    public async Task UpdateHomework_WhenNotExists_ReturnsFalse()
    {
        var homeworkId = Guid.NewGuid();
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync((HomeworkModel?)null);

        var request = new UpdateHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            Title = "Updated"
        };

        var response = await _service.UpdateHomework(request, CreateContext());

        response.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateHomework_WithAllFields_UpdatesSuccessfully()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId, StudentId = "student-1" };
        var detail = new HomeworkDetailModel { HomeworkId = homeworkId };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDetailRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync(detail);

        var request = new UpdateHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            Title = "New Title",
            Subject = 5,
            Grade = 6,
            Comments = "New Comments",
            Deadline = "2026-12-31T23:59:59Z"
        };

        var response = await _service.UpdateHomework(request, CreateContext());

        response.Success.Should().BeTrue();
        homework.Title.Should().Be("New Title");
        homework.Subject.Should().Be(5);
        homework.Grade.Should().Be(6);
        homework.Deadline.Should().NotBeNull();
        homework.UpdatedAt.Should().NotBeNull();
        detail.Comments.Should().Be("New Comments");
        _mockUow.Verify(x => x.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task UpdateHomework_WithOnlyTitle_UpdatesOnlyTitle()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId, StudentId = "student-1", Subject = 2, Grade = 3 };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDetailRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync((HomeworkDetailModel?)null);

        var request = new UpdateHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            Title = "Only Title"
        };

        var response = await _service.UpdateHomework(request, CreateContext());

        response.Success.Should().BeTrue();
        homework.Title.Should().Be("Only Title");
        homework.Subject.Should().Be(2); // 未被修改
        homework.Grade.Should().Be(3);   // 未被修改
    }

    [Fact]
    public async Task UpdateHomework_WhenDomainThrowsValidationException_ThrowsInvalidArgument()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId, StudentId = "student-1" };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDetailRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync((HomeworkDetailModel?)null);

        // 让 UpdateAsync 抛出 HomeworkValidationException
        _mockHomeworkRepo.Setup(x => x.UpdateAsync(It.IsAny<HomeworkModel>()))
            .ThrowsAsync(new HomeworkValidationException("domain validation failed"));

        var request = new UpdateHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            Title = "Title"
        };

        var act = async () => await _service.UpdateHomework(request, CreateContext());

        var ex = (await act.Should().ThrowAsync<RpcException>()).Subject.Single();
        ex.StatusCode.Should().Be(StatusCode.InvalidArgument);
        ex.Status.Detail.Should().Contain("domain validation failed");
    }

    // ==================== DeleteHomework ====================

    [Fact]
    public async Task DeleteHomework_WhenPending_Succeeds()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId, Status = (int)HomeworkStatus.Pending };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var request = new IdRequest { Id = homeworkId.ToString() };

        var response = await _service.DeleteHomework(request, CreateContext());

        response.Success.Should().BeTrue();
        _mockLogRepo.Verify(x => x.RemoveByHomeworkIdAsync(homeworkId), Times.Once);
        _mockDetailRepo.Verify(x => x.DeleteByHomeworkIdAsync(homeworkId), Times.Once);
        _mockUow.Verify(x => x.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task DeleteHomework_WhenNotExists_ReturnsFalse()
    {
        var homeworkId = Guid.NewGuid();
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync((HomeworkModel?)null);

        var request = new IdRequest { Id = homeworkId.ToString() };

        var response = await _service.DeleteHomework(request, CreateContext());

        response.Success.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteHomework_WhenNotPending_ReturnsFalse()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId, Status = (int)HomeworkStatus.Submitted };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var request = new IdRequest { Id = homeworkId.ToString() };

        var response = await _service.DeleteHomework(request, CreateContext());

        response.Success.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteHomework_WithInvalidGuid_ThrowsFormatException()
    {
        var request = new IdRequest { Id = "not-a-guid" };

        var act = async () => await _service.DeleteHomework(request, CreateContext());

        await act.Should().ThrowAsync<FormatException>();
    }

    // ==================== SubmitHomework ====================

    [Fact]
    public async Task SubmitHomework_WithValidInput_Succeeds()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId, StudentId = "student-1", Status = (int)HomeworkStatus.Pending };
        var detail = new HomeworkDetailModel { HomeworkId = homeworkId };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDetailRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync(detail);

        var request = new SubmitHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-1",
            ImagePaths = { "new1.jpg", "new2.jpg" },
            Comments = "submitted comments"
        };

        var response = await _service.SubmitHomework(request, CreateContext());

        response.Success.Should().BeTrue();
        homework.Status.Should().Be((int)HomeworkStatus.Submitted);
        detail.ImagePaths.Should().Contain("new1.jpg");
        detail.ImagePaths.Should().Contain("new2.jpg");
        detail.Comments.Should().Be("submitted comments");
    }

    [Fact]
    public async Task SubmitHomework_WhenNotExists_ReturnsFalse()
    {
        var homeworkId = Guid.NewGuid();
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync((HomeworkModel?)null);

        var request = new SubmitHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-1"
        };

        var response = await _service.SubmitHomework(request, CreateContext());

        response.Success.Should().BeFalse();
    }

    [Fact]
    public async Task SubmitHomework_WhenStudentMismatch_ReturnsFalse()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId, StudentId = "student-1" };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var request = new SubmitHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-2"
        };

        var response = await _service.SubmitHomework(request, CreateContext());

        response.Success.Should().BeFalse();
    }

    [Fact]
    public async Task SubmitHomework_WithEmptyImagePaths_Succeeds()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId, StudentId = "student-1", Status = (int)HomeworkStatus.Pending };
        var detail = new HomeworkDetailModel { HomeworkId = homeworkId };

        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);
        _mockDetailRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync(detail);

        var request = new SubmitHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-1",
            Comments = "only comments"
        };

        var response = await _service.SubmitHomework(request, CreateContext());

        response.Success.Should().BeTrue();
    }

    // ==================== ReviewHomework ====================

    [Fact]
    public async Task ReviewHomework_WhenExists_Succeeds()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId, Status = (int)HomeworkStatus.Submitted };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var request = new ReviewHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            ReviewerId = "teacher-1",
            ReviewComments = "good job",
            Score = 95
        };

        var response = await _service.ReviewHomework(request, CreateContext());

        response.Success.Should().BeTrue();
        homework.Status.Should().Be((int)HomeworkStatus.Reviewed);
        _mockLogRepo.Verify(x => x.AddAsync(It.IsAny<HomeworkProcessLogModel>()), Times.Once);
    }

    [Fact]
    public async Task ReviewHomework_WhenNotExists_ReturnsFalse()
    {
        var homeworkId = Guid.NewGuid();
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync((HomeworkModel?)null);

        var request = new ReviewHomeworkRequest
        {
            HomeworkId = homeworkId.ToString(),
            ReviewerId = "teacher-1",
            Score = 90
        };

        var response = await _service.ReviewHomework(request, CreateContext());

        response.Success.Should().BeFalse();
    }

    // ==================== LogHomeworkProcess ====================

    [Fact]
    public async Task LogHomeworkProcess_WhenExists_Succeeds()
    {
        var homeworkId = Guid.NewGuid();
        var homework = new HomeworkModel { Id = homeworkId };
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync(homework);

        var request = new LogHomeworkProcessRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-1",
            Action = ProcessAction.Created,
            Details = "log details"
        };

        var response = await _service.LogHomeworkProcess(request, CreateContext());

        response.Success.Should().BeTrue();
        _mockLogRepo.Verify(x => x.AddAsync(It.Is<HomeworkProcessLogModel>(l =>
            l.HomeworkId == homeworkId &&
            l.Action == (int)ProcessAction.Created &&
            l.Details == "log details")), Times.Once);
    }

    [Fact]
    public async Task LogHomeworkProcess_WhenNotExists_ReturnsFalse()
    {
        var homeworkId = Guid.NewGuid();
        _mockHomeworkRepo.Setup(x => x.GetByIdAsync(homeworkId)).ReturnsAsync((HomeworkModel?)null);

        var request = new LogHomeworkProcessRequest
        {
            HomeworkId = homeworkId.ToString(),
            StudentId = "student-1",
            Action = ProcessAction.Submitted
        };

        var response = await _service.LogHomeworkProcess(request, CreateContext());

        response.Success.Should().BeFalse();
    }

    // ==================== GetHomeworkProcessHistory ====================

    [Fact]
    public async Task GetHomeworkProcessHistory_WithLogs_ReturnsMappedLogs()
    {
        var homeworkId = Guid.NewGuid();
        var logs = new List<HomeworkProcessLogModel>
        {
            new()
            {
                Id = Guid.NewGuid(),
                HomeworkId = homeworkId,
                Action = (int)ProcessAction.Created,
                Details = "created log",
                CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
            },
            new()
            {
                Id = Guid.NewGuid(),
                HomeworkId = homeworkId,
                Action = (int)ProcessAction.Submitted,
                Details = "submitted log",
                CreatedAt = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero)
            }
        };
        _mockLogRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync(logs);

        var request = new IdRequest { Id = homeworkId.ToString() };

        var response = await _service.GetHomeworkProcessHistory(request, CreateContext());

        response.Logs.Should().HaveCount(2);
        response.Logs[0].HomeworkId.Should().Be(homeworkId.ToString());
        response.Logs[0].Action.Should().Be(ProcessAction.Created);
        response.Logs[0].Details.Should().Be("created log");
        response.Logs[1].Action.Should().Be(ProcessAction.Submitted);
    }

    [Fact]
    public async Task GetHomeworkProcessHistory_WithNoLogs_ReturnsEmptyList()
    {
        var homeworkId = Guid.NewGuid();
        _mockLogRepo.Setup(x => x.GetByHomeworkIdAsync(homeworkId)).ReturnsAsync(new List<HomeworkProcessLogModel>());

        var request = new IdRequest { Id = homeworkId.ToString() };

        var response = await _service.GetHomeworkProcessHistory(request, CreateContext());

        response.Logs.Should().BeEmpty();
    }
}
