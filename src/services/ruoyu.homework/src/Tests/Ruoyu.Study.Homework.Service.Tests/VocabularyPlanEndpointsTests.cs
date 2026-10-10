using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Repositories;
using Ruoyu.Study.Homework.Domain.Services;
using Ruoyu.Study.Homework.Service;
using Xunit;

namespace Ruoyu.Study.Homework.Service.Tests;

/// <summary>
/// Validation, error-code mapping and idempotency tests for VocabularyPlanEndpoints.
/// Private endpoint methods are invoked through reflection, matching the conventions of
/// PeriodicCheckInEndpointsTests and NormalHttpEndpointsTests.
/// </summary>
public class VocabularyPlanEndpointsTests
{
    private static readonly string TeacherId = Guid.NewGuid().ToString();
    private static readonly string OperationId = Guid.NewGuid().ToString();

    private readonly Mock<IHomeworkRepository> _mockHomeworkRepo;
    private readonly Mock<IHomeworkDetailRepository> _mockDetailRepo;
    private readonly Mock<IHomeworkProcessLogRepository> _mockLogRepo;
    private readonly Mock<IHomeworkDailySubmissionRepository> _mockDailySubRepo;
    private readonly Mock<IUnitOfWork> _mockUow;
    private readonly Mock<ILogger<HomeworkDomainService>> _mockLogger;
    private readonly HomeworkDomainService _domainService;

    public VocabularyPlanEndpointsTests()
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

        _mockHomeworkRepo
            .Setup(repository => repository.GetByOperationIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new List<HomeworkModel>());
        _mockHomeworkRepo
            .Setup(repository => repository.GetByPlanIdsAsync(It.IsAny<List<Guid>>()))
            .ReturnsAsync(new List<HomeworkModel>());
    }

    private static CreateVocabularyPlanHomeworkHttpRequest ValidCreateRequest() => new()
    {
        TeacherId = TeacherId,
        OperationId = OperationId,
        Title = "Words Unit 1",
        Items = new List<VocabularyPlanAssignmentHttpRequest>
        {
            new() { StudentId = Guid.NewGuid().ToString(), PlanId = Guid.NewGuid().ToString() },
            new() { StudentId = Guid.NewGuid().ToString(), PlanId = Guid.NewGuid().ToString() },
        },
    };

    private static async Task<IResult> InvokeCreate(
        CreateVocabularyPlanHomeworkHttpRequest request, HomeworkDomainService service)
    {
        var method = typeof(VocabularyPlanEndpoints).GetMethod("CreateVocabularyPlanAsync",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        return (IResult)await ((Task<IResult>)method.Invoke(null, new object[] { request, service })!)!;
    }

    private static async Task<IResult> InvokeByPlanIds(
        GetVocabularyPlanByPlanIdsHttpRequest request, HomeworkDomainService service)
    {
        var method = typeof(VocabularyPlanEndpoints).GetMethod("GetByPlanIdsAsync",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        return (IResult)await ((Task<IResult>)method.Invoke(null, new object[] { request, service })!)!;
    }

    private static async Task<IResult> InvokeHomeworkGet(Guid id, HomeworkDomainService service)
    {
        var method = typeof(NormalHttpEndpoints).GetMethod("GetAsync",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        return (IResult)await ((Task<IResult>)method.Invoke(null,
            new object?[] { id, null, null, service })!)!;
    }

    private static Envelope ExtractEnvelope(IResult result)
    {
        var inner = ExtractResultValue(result)
            ?? throw new InvalidOperationException($"Cannot extract envelope from {result.GetType().Name}");

        var type = inner.GetType();
        return new Envelope
        {
            Success = (bool?)type.GetProperty("success")?.GetValue(inner),
            ErrorCode = (string?)type.GetProperty("errorCode")?.GetValue(inner),
            Message = (string?)type.GetProperty("message")?.GetValue(inner),
            Data = type.GetProperty("data")?.GetValue(inner),
        };
    }

    private static object? ExtractResultValue(IResult result)
    {
        var resultType = result.GetType();
        var valueProperty = resultType.GetProperty("Value") ?? resultType.GetProperty("ResponseValue");
        if (valueProperty != null)
        {
            var value = valueProperty.GetValue(result);
            if (value != null) return value;
        }

        foreach (var property in resultType.GetProperties())
        {
            var candidate = property.GetValue(result);
            if (candidate != null && candidate.GetType().GetProperties().Any(p => p.Name == "success"))
                return candidate;
        }

        return null;
    }

    private static int? ExtractStatusCode(IResult result)
        => result.GetType().GetProperty("StatusCode")?.GetValue(result) as int?;

    private sealed class Envelope
    {
        public bool? Success { get; set; }
        public string? ErrorCode { get; set; }
        public string? Message { get; set; }
        public object? Data { get; set; }
    }

    // ===== POST /api/admin/homework/vocabulary-plan =====

    [Fact]
    public async Task Create_MissingTeacherId_Returns_400_HOMEWORK_TEACHER_ID_REQUIRED()
    {
        var request = ValidCreateRequest();
        request.TeacherId = "";

        var result = await InvokeCreate(request, _domainService);
        var envelope = ExtractEnvelope(result);

        envelope.Success.Should().BeFalse();
        envelope.ErrorCode.Should().Be("HOMEWORK_TEACHER_ID_REQUIRED");
        ExtractStatusCode(result).Should().Be(400);
        _mockHomeworkRepo.Verify(
            repository => repository.AddAsync(It.IsAny<HomeworkModel>()), Times.Never);
    }

    [Fact]
    public async Task Create_MalformedTeacherGuid_Returns_400()
    {
        var request = ValidCreateRequest();
        request.TeacherId = "not-a-guid";

        var result = await InvokeCreate(request, _domainService);

        ExtractEnvelope(result).Success.Should().BeFalse();
        ExtractStatusCode(result).Should().Be(400);
    }

    [Fact]
    public async Task Create_MissingOperationId_Returns_400_HOMEWORK_INVALID_REQUEST()
    {
        var request = ValidCreateRequest();
        request.OperationId = "";

        var result = await InvokeCreate(request, _domainService);
        var envelope = ExtractEnvelope(result);

        envelope.Success.Should().BeFalse();
        envelope.ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
        ExtractStatusCode(result).Should().Be(400);
    }

    [Fact]
    public async Task Create_MalformedOperationGuid_Returns_400_HOMEWORK_INVALID_REQUEST()
    {
        var request = ValidCreateRequest();
        request.OperationId = "not-a-guid";

        var result = await InvokeCreate(request, _domainService);

        ExtractEnvelope(result).ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
        ExtractStatusCode(result).Should().Be(400);
    }

    [Fact]
    public async Task Create_EmptyItems_Returns_400_HOMEWORK_STUDENT_IDS_REQUIRED()
    {
        var request = ValidCreateRequest();
        request.Items = new List<VocabularyPlanAssignmentHttpRequest>();

        var result = await InvokeCreate(request, _domainService);
        var envelope = ExtractEnvelope(result);

        envelope.Success.Should().BeFalse();
        envelope.ErrorCode.Should().Be("HOMEWORK_STUDENT_IDS_REQUIRED");
        ExtractStatusCode(result).Should().Be(400);
    }

    [Fact]
    public async Task Create_MalformedPlanGuid_Returns_400_HOMEWORK_INVALID_REQUEST()
    {
        var request = ValidCreateRequest();
        request.Items![0].PlanId = "not-a-guid";

        var result = await InvokeCreate(request, _domainService);

        ExtractEnvelope(result).ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
        ExtractStatusCode(result).Should().Be(400);
    }

    [Fact]
    public async Task Create_MalformedStudentGuid_Returns_400()
    {
        var request = ValidCreateRequest();
        request.Items![0].StudentId = "not-a-guid";

        var result = await InvokeCreate(request, _domainService);

        ExtractEnvelope(result).Success.Should().BeFalse();
        ExtractStatusCode(result).Should().Be(400);
        _mockHomeworkRepo.Verify(
            repository => repository.AddAsync(It.IsAny<HomeworkModel>()), Times.Never);
    }

    [Fact]
    public async Task Create_ValidRequest_ReturnsHomeworkIds()
    {
        var request = ValidCreateRequest();
        var created = new List<HomeworkModel>();
        _mockHomeworkRepo
            .Setup(repository => repository.AddAsync(It.IsAny<HomeworkModel>()))
            .Callback<HomeworkModel>(created.Add)
            .Returns(Task.CompletedTask);

        var result = await InvokeCreate(request, _domainService);
        var envelope = ExtractEnvelope(result);

        envelope.Success.Should().BeTrue();
        var homeworkIds = (List<string>?)envelope.Data?.GetType().GetProperty("homework_ids")?.GetValue(envelope.Data);
        homeworkIds.Should().BeEquivalentTo(created.Select(homework => homework.Id.ToString()));
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task Create_OperationReplay_ReturnsOriginalHomeworkIds()
    {
        var request = ValidCreateRequest();
        var batchId = Guid.NewGuid();
        var existingRows = request.Items!
            .Select(item => new HomeworkModel
            {
                Id = Guid.NewGuid(),
                StudentId = item.StudentId,
                Title = request.Title,
                Subject = 3,
                HomeworkType = HomeworkTypeConstants.VocabularyPlan,
                BatchId = batchId,
                PlanId = Guid.Parse(item.PlanId),
                OperationId = Guid.Parse(request.OperationId),
            })
            .ToList();
        _mockHomeworkRepo
            .Setup(repository => repository.GetByOperationIdAsync(Guid.Parse(request.OperationId)))
            .ReturnsAsync(existingRows);

        var result = await InvokeCreate(request, _domainService);
        var envelope = ExtractEnvelope(result);

        envelope.Success.Should().BeTrue();
        var homeworkIds = (List<string>?)envelope.Data?.GetType().GetProperty("homework_ids")?.GetValue(envelope.Data);
        homeworkIds.Should().BeEquivalentTo(existingRows.Select(row => row.Id.ToString()));
        _mockHomeworkRepo.Verify(repository => repository.AddAsync(It.IsAny<HomeworkModel>()), Times.Never);
        _mockUow.Verify(unit => unit.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Create_PlanAlreadyAssigned_Returns_409_HOMEWORK_PLAN_ALREADY_ASSIGNED()
    {
        var request = ValidCreateRequest();
        var planId = Guid.Parse(request.Items![0].PlanId);
        _mockHomeworkRepo
            .Setup(repository => repository.GetByPlanIdsAsync(It.Is<List<Guid>>(ids => ids.Contains(planId))))
            .ReturnsAsync(new List<HomeworkModel>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    StudentId = Guid.NewGuid().ToString(),
                    HomeworkType = HomeworkTypeConstants.VocabularyPlan,
                    PlanId = planId,
                },
            });

        var result = await InvokeCreate(request, _domainService);
        var envelope = ExtractEnvelope(result);

        envelope.Success.Should().BeFalse();
        envelope.ErrorCode.Should().Be("HOMEWORK_PLAN_ALREADY_ASSIGNED");
        ExtractStatusCode(result).Should().Be(409);
        _mockHomeworkRepo.Verify(repository => repository.AddAsync(It.IsAny<HomeworkModel>()), Times.Never);
    }

    [Fact]
    public async Task Create_OperationReplayDifferentPayload_Returns_409_HOMEWORK_OPERATION_CONFLICT()
    {
        var request = ValidCreateRequest();
        // Existing rows for this operation reference a different plan for the first student.
        var existingRows = request.Items!
            .Select((item, index) => new HomeworkModel
            {
                Id = Guid.NewGuid(),
                StudentId = item.StudentId,
                Title = request.Title,
                Subject = 3,
                HomeworkType = HomeworkTypeConstants.VocabularyPlan,
                BatchId = Guid.NewGuid(),
                PlanId = index == 0 ? Guid.NewGuid() : Guid.Parse(item.PlanId),
                OperationId = Guid.Parse(request.OperationId),
            })
            .ToList();
        _mockHomeworkRepo
            .Setup(repository => repository.GetByOperationIdAsync(Guid.Parse(request.OperationId)))
            .ReturnsAsync(existingRows);

        var result = await InvokeCreate(request, _domainService);
        var envelope = ExtractEnvelope(result);

        envelope.Success.Should().BeFalse();
        envelope.ErrorCode.Should().Be("HOMEWORK_OPERATION_CONFLICT");
        ExtractStatusCode(result).Should().Be(409);
    }

    // ===== POST /api/admin/homework/vocabulary-plan/by-plan-ids =====

    [Fact]
    public async Task ByPlanIds_EmptyList_Returns_400_HOMEWORK_INVALID_REQUEST()
    {
        var result = await InvokeByPlanIds(
            new GetVocabularyPlanByPlanIdsHttpRequest { PlanIds = new List<string>() },
            _domainService);

        ExtractEnvelope(result).ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
        ExtractStatusCode(result).Should().Be(400);
    }

    [Fact]
    public async Task ByPlanIds_MoreThan100_Returns_400_HOMEWORK_INVALID_REQUEST()
    {
        var request = new GetVocabularyPlanByPlanIdsHttpRequest
        {
            PlanIds = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid().ToString()).ToList(),
        };

        var result = await InvokeByPlanIds(request, _domainService);

        ExtractEnvelope(result).ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
        ExtractStatusCode(result).Should().Be(400);
        _mockHomeworkRepo.Verify(
            repository => repository.GetByPlanIdsAsync(It.IsAny<List<Guid>>()), Times.Never);
    }

    [Fact]
    public async Task ByPlanIds_MalformedGuid_Returns_400_HOMEWORK_INVALID_REQUEST()
    {
        var request = new GetVocabularyPlanByPlanIdsHttpRequest
        {
            PlanIds = new List<string> { Guid.NewGuid().ToString(), "not-a-guid" },
        };

        var result = await InvokeByPlanIds(request, _domainService);

        ExtractEnvelope(result).ErrorCode.Should().Be("HOMEWORK_INVALID_REQUEST");
        ExtractStatusCode(result).Should().Be(400);
    }

    [Fact]
    public async Task ByPlanIds_ValidList_ReturnsMatchingRows()
    {
        var planId = Guid.NewGuid();
        _mockHomeworkRepo
            .Setup(repository => repository.GetByPlanIdsAsync(It.Is<List<Guid>>(ids => ids.Contains(planId))))
            .ReturnsAsync(new List<HomeworkModel>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    StudentId = Guid.NewGuid().ToString(),
                    Subject = 3,
                    HomeworkType = HomeworkTypeConstants.VocabularyPlan,
                    PlanId = planId,
                },
            });

        var result = await InvokeByPlanIds(
            new GetVocabularyPlanByPlanIdsHttpRequest { PlanIds = new List<string> { planId.ToString() } },
            _domainService);
        var envelope = ExtractEnvelope(result);

        envelope.Success.Should().BeTrue();
        var items = (System.Collections.IEnumerable?)envelope.Data?.GetType().GetProperty("items")?.GetValue(envelope.Data);
        items.Should().NotBeNull();
        items!.Cast<object>().Should().HaveCount(1);
    }

    // ===== GET /api/homework/{id} =====

    [Fact]
    public async Task HomeworkGet_VocabularyPlan_ReturnsPlanId()
    {
        var planId = Guid.NewGuid();
        var homework = new HomeworkModel
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid().ToString(),
            Subject = 3,
            HomeworkType = HomeworkTypeConstants.VocabularyPlan,
            PlanId = planId,
            Status = (int)HomeworkStatus.Pending,
        };
        _mockHomeworkRepo.Setup(repository => repository.GetByIdAsync(homework.Id)).ReturnsAsync(homework);
        _mockDetailRepo
            .Setup(repository => repository.GetByHomeworkIdAsync(homework.Id))
            .ReturnsAsync((HomeworkDetailModel?)null);
        // The six-argument domain ctor passes no annotation repository, so annotations resolve
        // to an empty list — exactly what this view test needs.

        var result = await InvokeHomeworkGet(homework.Id, _domainService);
        var envelope = ExtractEnvelope(result);

        envelope.Success.Should().BeTrue();
        var view = envelope.Data as HomeworkViewResponse;
        view.Should().NotBeNull();
        view!.PlanId.Should().Be(planId);
        view.HomeworkType.Should().Be(HomeworkTypeConstants.VocabularyPlan);
        view.GradingType.Should().BeNull();
        view.MaxScore.Should().BeNull();
    }
}
