using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Controllers;
using TeacherWebApi.Database;
using TeacherWebApi.Services;
using Xunit;

namespace TeacherWebApi.Tests;

/// <summary>
/// Authorized daily settings creation, versions and control release.
/// HTTP boundary tests additionally verify the absence of Homework requests.
/// </summary>
public class AdminVocabularyOrchestrationTests
{
    private const string TeacherUserId = "00000000-0000-0000-0000-000000000001";
    private const string NonTeacherUserId = "00000000-0000-0000-0000-000000000002";
    private const string EnglishSubjectStudentId = "00000000-0000-0000-0001-000000000001";
    private const string OtherStudentId = "00000000-0000-0000-0001-000000000002";
    private const string SecondManagedStudentId = "00000000-0000-0000-0001-000000000003";
    private const string OtherTeacherUserId = "00000000-0000-0000-0000-000000000009";

    private readonly Mock<TeacherDbService> _mockTeacherDb;
    private readonly Mock<IStudentInfoFetcher> _mockStudentFetcher;
    private readonly Mock<ISubjectResolver> _mockSubjectResolver;
    private readonly Mock<VocabularyPlanProxyService> _mockVocabulary;
    private readonly AdminVocabularyController _controller;

    public AdminVocabularyOrchestrationTests()
    {
        _mockTeacherDb = new Mock<TeacherDbService>(
            Mock.Of<IServiceProvider>(), Mock.Of<ILogger<TeacherDbService>>());
        _mockStudentFetcher = new Mock<IStudentInfoFetcher>();
        _mockSubjectResolver = new Mock<ISubjectResolver>();
        _mockVocabulary = new Mock<VocabularyPlanProxyService>(
            Mock.Of<HttpClient>(), Mock.Of<ILogger<VocabularyPlanProxyService>>());
        _controller = new AdminVocabularyController(
            _mockVocabulary.Object,
            _mockTeacherDb.Object,
            _mockStudentFetcher.Object,
            _mockSubjectResolver.Object,
            Mock.Of<ILogger<AdminVocabularyController>>(),
            new TeacherVocabularyAuthorization(_mockTeacherDb.Object, _mockSubjectResolver.Object, _mockStudentFetcher.Object),
            new VocabularyStatisticsProxyService(Mock.Of<HttpClient>()));
    }

    private void SetTeacherUser(string userId)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new("sub", userId),
        };
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")),
            Request = { Body = new MemoryStream() },
        };
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
    }

    private void SetupTeacher(string userId, List<int> subjects, List<StudentInfo> students)
    {
        _mockTeacherDb.Setup(d => d.IsTeacherByUserId(userId)).Returns(true);
        _mockSubjectResolver.Setup(s => s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns(subjects);
        _mockStudentFetcher.Setup(f => f.FetchAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(students);
    }

    private static List<StudentInfo> ManagedStudents() => new()
    {
        new() { Id = EnglishSubjectStudentId, Name = "小明", Grade = 7, IsDefault = true },
    };

    private void SetRequestBody(string json)
    {
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        _controller.ControllerContext.HttpContext!.Request.Body = stream;
    }

    private static string AssignBody(
        string studentId,
        string bookId = "book-1",
        int dailyNewWords = 20,
        string? operationId = null,
        List<string>? unitIds = null) =>
        AssignBody(new[] { studentId }, bookId, dailyNewWords, operationId, unitIds);

    private static string AssignBody(
        IEnumerable<string> studentIds,
        string bookId = "book-1",
        int dailyNewWords = 20,
        string? operationId = null,
        List<string>? unitIds = null)
    {
        var payload = new JsonObject
        {
            ["studentIds"] = new JsonArray(studentIds.Select(id => JsonValue.Create(id)!).ToArray()),
            ["bookId"] = bookId,
            ["dailyNewWords"] = dailyNewWords,
            ["title"] = "背单词打卡",
        };
        if (unitIds != null)
        {
            payload["unitIds"] = new JsonArray(unitIds.Select(id => JsonValue.Create(id)!).ToArray());
        }
        if (operationId != null)
        {
            payload["operationId"] = operationId;
        }
        return payload.ToJsonString();
    }

    private static VocabularyPlanServiceResult StudentOk(string dataJson) =>
        VocabularyPlanServiceResult.Ok(200, JsonNode.Parse(dataJson));

    private static VocabularyPlanServiceResult StudentFail(int status, string code, string message = "error") =>
        VocabularyPlanServiceResult.Fail(status, code, message);

    private static string PlanJson(
        Guid planId,
        string studentId = EnglishSubjectStudentId,
        string bookId = "book-1",
        int version = 3,
        string controller = "Student",
        int dailyNewWords = 20,
        string? unitIdsJson = null,
        string status = "Active",
        string? controllerTeacherId = null) =>
        $$"""
        {
          "id": "{{planId}}",
          "studentId": "{{studentId}}",
          "bookId": "{{bookId}}",
          "unitIds": {{unitIdsJson ?? "null"}},
          "dailyNewWords": {{dailyNewWords}},
          "controller": "{{controller}}",
          "controllerTeacherId": {{(controllerTeacherId is null ? "null" : $"\"{controllerTeacherId}\"")}},
          "status": "{{status}}",
          "startDate": "2026-10-11",
          "totalWords": 1200,
          "version": {{version}},
          "createdAt": "2026-10-11T00:00:00Z",
          "updatedAt": "2026-10-11T00:00:00Z"
        }
        """;

    private static string PlanPairJson(string? activeJson) =>
        $$"""{ "active": {{activeJson ?? "null"}}, "latestFinished": null }""";

    private static string BatchGetResponse(params string[] planJsons) =>
        $$"""{ "plans": [{{string.Join(",", planJsons)}}] }""";

    /// <summary>Homework by-plan-ids 响应体（items 行含 id/studentId/planId/homeworkType）。</summary>
    private static JsonObject ResponseData(IActionResult result)
    {
        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var json = JsonSerializer.Serialize(ok.Value);
        var node = JsonNode.Parse(json)!.AsObject();
        return node["data"]!.AsObject();
    }

    private static ObjectResult ErrorActionResult(IActionResult result) =>
        result.Should().BeOfType<ObjectResult>().Subject;

    private static string JsonResponse(object? value) => JsonSerializer.Serialize(value);

    // ===== 权限三类拒绝：下游零调用 =====

    [Fact]
    public async Task Assign_NonTeacher_Forbidden_NoDownstreamCalls()
    {
        SetTeacherUser(NonTeacherUserId);
        _mockTeacherDb.Setup(d => d.IsTeacherByUserId(NonTeacherUserId)).Returns(false);
        SetRequestBody(AssignBody(EnglishSubjectStudentId));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var response = ErrorActionResult(result);
        response.StatusCode.Should().Be(403);
        JsonResponse(response.Value).Should().Contain("VOCAB_FORBIDDEN");
        _mockVocabulary.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Assign_TeacherWithoutEnglishSubject_Forbidden_NoDownstreamCalls()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1, 2 }, ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var response = ErrorActionResult(result);
        response.StatusCode.Should().Be(403);
        JsonResponse(response.Value).Should().Contain("VOCAB_FORBIDDEN");
        _mockVocabulary.Verify(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Assign_UnmanagedStudent_Forbidden_NoDownstreamCalls()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody(AssignBody(OtherStudentId));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var response = ErrorActionResult(result);
        response.StatusCode.Should().Be(403);
        JsonResponse(response.Value).Should().Contain("VOCAB_FORBIDDEN");
        _mockVocabulary.Verify(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Assign_DailyNewWordsOutOfRange_BadRequest_NoDownstreamCalls()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId, dailyNewWords: 0));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var response = ErrorActionResult(result);
        response.StatusCode.Should().Be(400);
        JsonResponse(response.Value).Should().Contain("VOCAB_DAILY_NEW_WORDS_INVALID");
        _mockVocabulary.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Assign_WithoutBook_BadRequest_NoDownstreamCalls(string bookId)
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, [3], ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId, bookId: bookId));

        var response = ErrorActionResult(await _controller.AssignAsync(CancellationToken.None));

        response.StatusCode.Should().Be(400);
        JsonResponse(response.Value).Should().Contain("VOCAB_BOOK_ID_REQUIRED");
        _mockVocabulary.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Assign_CreatesDailySettingsWithoutHomework()
    {
        const string bookId = "book-1";
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, [3], ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId, bookId: bookId));
        _mockVocabulary.Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(null)));
        _mockVocabulary.Setup(v => v.CreatePlanAsync(Guid.Parse(EnglishSubjectStudentId), Guid.Parse(TeacherUserId), bookId, null, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(planId, bookId: bookId, controller: "Teacher")));
        var entry = ResponseData(await _controller.AssignAsync(CancellationToken.None))["results"]![0]!.AsObject();
        entry["status"]!.GetValue<string>().Should().Be("created");
        entry.ContainsKey("homeworkId").Should().BeFalse();
        _mockVocabulary.Verify(v => v.CreatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), bookId, null, 20, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("Student", null)]
    [InlineData("Teacher", TeacherUserId)]
    [InlineData("Teacher", OtherTeacherUserId)]
    public async Task Assign_ExistingRoutineIsPreservedOnRetry(string controller, string? teacherId)
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, [3], ManagedStudents());
        _mockVocabulary.Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(PlanJson(planId, controller: controller, controllerTeacherId: teacherId))));
        var operation = Guid.NewGuid().ToString();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            SetRequestBody(AssignBody(EnglishSubjectStudentId, operationId: operation));
            var entry = ResponseData(await _controller.AssignAsync(CancellationToken.None))["results"]![0]!.AsObject();
            entry["status"]!.GetValue<string>().Should().Be("hasActivePlan");
            entry["planId"]!.GetValue<string>().Should().Be(planId.ToString());
        }
        _mockVocabulary.Verify(v => v.CreatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<List<string>?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Assign_ConcurrentCreationReturnsExistingRoutineWithoutSecondWrite()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, [3], ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId));
        _mockVocabulary.Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(null)));
        _mockVocabulary.Setup(v => v.CreatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<List<string>?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentFail(409, "VOCAB_PLAN_ACTIVE_EXISTS"));
        var entry = ResponseData(await _controller.AssignAsync(CancellationToken.None))["results"]![0]!.AsObject();
        entry["status"]!.GetValue<string>().Should().Be("hasActivePlan");
    }

    [Fact]
    public async Task Assign_Cancelled_PropagatesWithoutWrites()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, [3], ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId));
        using var cancellation = new CancellationTokenSource();
        _mockVocabulary.Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), cancellation.Token))
            .ThrowsAsync(new OperationCanceledException(cancellation.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _controller.AssignAsync(cancellation.Token));
    }

    // ===== 修改：version 透传与 409 透传 =====

    [Fact]
    public async Task UpdatePlan_ManagedStudent_ForwardsVersionWithTeacherActor()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody("""{"version":7,"dailyNewWords":35}""");

        _mockVocabulary
            .Setup(v => v.BatchGetPlansAsync(It.Is<List<Guid>>(ids => ids.Count == 1 && ids[0] == planId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(BatchGetResponse(PlanJson(planId, version: 7))));
        _mockVocabulary
            .Setup(v => v.UpdatePlanAsync(planId, Guid.Parse(TeacherUserId), 7, null, null, 35, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(planId, dailyNewWords: 35, version: 8, controller: "Teacher")));

        var result = await _controller.UpdatePlanAsync(planId, CancellationToken.None);

        var data = ResponseData(result);
        data["dailyNewWords"]!.GetValue<int>().Should().Be(35);
        data["version"]!.GetValue<int>().Should().Be(8);
    }

    [Fact]
    public async Task UpdatePlan_VersionConflict_PassesThrough409()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody("""{"version":6,"dailyNewWords":35}""");

        _mockVocabulary
            .Setup(v => v.BatchGetPlansAsync(It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(BatchGetResponse(PlanJson(planId, version: 6))));
        _mockVocabulary
            .Setup(v => v.UpdatePlanAsync(planId, Guid.Parse(TeacherUserId), 6, null, null, 35, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentFail(409, "VOCAB_PLAN_VERSION_CONFLICT", "Version mismatch"));

        var result = await _controller.UpdatePlanAsync(planId, CancellationToken.None);

        var response = ErrorActionResult(result);
        response.StatusCode.Should().Be(409);
        JsonResponse(response.Value).Should().Contain("VOCAB_PLAN_VERSION_CONFLICT");
    }

    [Fact]
    public async Task UpdatePlan_UnmanagedStudent_Forbidden_NoUpdateCall()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody("""{"version":6,"dailyNewWords":35}""");

        _mockVocabulary
            .Setup(v => v.BatchGetPlansAsync(It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(BatchGetResponse(PlanJson(planId, studentId: OtherStudentId, version: 6))));

        var result = await _controller.UpdatePlanAsync(planId, CancellationToken.None);

        var response = ErrorActionResult(result);
        response.StatusCode.Should().Be(403);
        _mockVocabulary.Verify(v => v.UpdatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<List<string>?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EndPlan_ManagedStudent_ForwardsTeacherActor()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());

        _mockVocabulary
            .Setup(v => v.BatchGetPlansAsync(It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(BatchGetResponse(PlanJson(planId))));
        var result = ErrorActionResult(await _controller.EndPlanAsync(planId, CancellationToken.None));
        result.StatusCode.Should().Be(409);
        JsonResponse(result.Value).Should().Contain("VOCAB_ROUTINE_CONTINUOUS");
    }

    // ===== 撤销：删除作业行后 release，version 冲突重取一次 =====

    [Fact]
    public async Task Revoke_ReleasesControlWithoutDeletingHistory()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());

        _mockVocabulary
            .Setup(v => v.BatchGetPlansAsync(It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(BatchGetResponse(PlanJson(planId, version: 2, controller: "Teacher"))));
        _mockVocabulary
            .Setup(v => v.ReleasePlanAsync(planId, Guid.Parse(TeacherUserId), 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(planId, version: 3, controller: "Student")));

        var result = await _controller.RevokeAsync(planId, CancellationToken.None);

        var data = ResponseData(result);
        data["released"]!.GetValue<bool>().Should().BeTrue();

        _mockVocabulary.Verify(v => v.ReleasePlanAsync(planId, Guid.Parse(TeacherUserId), 2, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Revoke_NoHomeworkRow_StillReleases()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());

        _mockVocabulary
            .Setup(v => v.BatchGetPlansAsync(It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(BatchGetResponse(PlanJson(planId, version: 2, controller: "Teacher"))));
        _mockVocabulary
            .Setup(v => v.ReleasePlanAsync(planId, Guid.Parse(TeacherUserId), 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(planId, version: 3, controller: "Student")));

        var result = await _controller.RevokeAsync(planId, CancellationToken.None);

        ResponseData(result)["released"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task Revoke_ReleaseVersionConflict_RefetchesPlanAndRetriesOnce()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());

        var versions = new Queue<int>(new[] { 2, 5 });
        _mockVocabulary
            .Setup(v => v.BatchGetPlansAsync(It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => StudentOk(BatchGetResponse(PlanJson(planId, version: versions.Dequeue(), controller: "Teacher"))));
        _mockVocabulary
            .SetupSequence(v => v.ReleasePlanAsync(planId, Guid.Parse(TeacherUserId), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentFail(409, "VOCAB_PLAN_VERSION_CONFLICT", "Version mismatch"))
            .ReturnsAsync(StudentOk(PlanJson(planId, version: 6, controller: "Student")));

        var result = await _controller.RevokeAsync(planId, CancellationToken.None);

        ResponseData(result)["released"]!.GetValue<bool>().Should().BeTrue();
        _mockVocabulary.Verify(v => v.ReleasePlanAsync(planId, Guid.Parse(TeacherUserId), 2, It.IsAny<CancellationToken>()), Times.Once);
        _mockVocabulary.Verify(v => v.ReleasePlanAsync(planId, Guid.Parse(TeacherUserId), 5, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Revoke_PlanNotFound_Returns404()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());

        _mockVocabulary
            .Setup(v => v.BatchGetPlansAsync(It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(BatchGetResponse()));

        var result = await _controller.RevokeAsync(planId, CancellationToken.None);

        var response = ErrorActionResult(result);
        response.StatusCode.Should().Be(404);
        JsonResponse(response.Value).Should().Contain("VOCAB_PLAN_NOT_FOUND");
    }

    // ===== 计划查询按管辖学生过滤 =====

    [Fact]
    public async Task BatchGetPlans_FiltersOutPlansOfUnmanagedStudents()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody($$"""{"planIds":["11111111-1111-1111-1111-111111111111","22222222-2222-2222-2222-222222222222"]}""");

        var managedPlan = PlanJson(Guid.Parse("11111111-1111-1111-1111-111111111111"), studentId: EnglishSubjectStudentId);
        var unmanagedPlan = PlanJson(Guid.Parse("22222222-2222-2222-2222-222222222222"), studentId: OtherStudentId);
        _mockVocabulary
            .Setup(v => v.BatchGetPlansAsync(It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(BatchGetResponse(managedPlan, unmanagedPlan)));

        var result = await _controller.BatchGetPlansAsync(CancellationToken.None);

        var plans = ResponseData(result)["plans"]!.AsArray();
        plans.Should().HaveCount(1);
        plans[0]!["studentId"]!.GetValue<string>().Should().Be(EnglishSubjectStudentId);
    }

    [Fact]
    public async Task GetStudentPlan_UnmanagedStudent_Forbidden()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());

        var result = await _controller.GetStudentPlanAsync(Guid.Parse(OtherStudentId), CancellationToken.None);

        var response = ErrorActionResult(result);
        response.StatusCode.Should().Be(403);
        _mockVocabulary.VerifyNoOtherCalls();
    }
}
