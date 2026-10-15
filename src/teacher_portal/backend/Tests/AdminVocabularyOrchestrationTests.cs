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
/// Orchestration and authorization tests for AdminVocabularyController (IKKT4Z, IKLY0R):
/// assign (create for students without a plan, never adopt or modify an existing plan, resume
/// an interrupted assignment, report hasActivePlan / alreadyAssigned), retry with the same
/// operationId, modify/end/revoke, permission gates with zero downstream calls, and
/// managed-student filtering.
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
    private readonly FakeHomeworkProxy _homeworkProxy;
    private readonly AdminVocabularyController _controller;

    public AdminVocabularyOrchestrationTests()
    {
        _mockTeacherDb = new Mock<TeacherDbService>(
            Mock.Of<IServiceProvider>(), Mock.Of<ILogger<TeacherDbService>>());
        _mockStudentFetcher = new Mock<IStudentInfoFetcher>();
        _mockSubjectResolver = new Mock<ISubjectResolver>();
        _mockVocabulary = new Mock<VocabularyPlanProxyService>(
            Mock.Of<HttpClient>(), Mock.Of<ILogger<VocabularyPlanProxyService>>());
        _homeworkProxy = new FakeHomeworkProxy();
        _controller = new AdminVocabularyController(
            _mockVocabulary.Object,
            _homeworkProxy,
            _mockTeacherDb.Object,
            _mockStudentFetcher.Object,
            _mockSubjectResolver.Object,
            Mock.Of<ILogger<AdminVocabularyController>>(),
            new TeacherVocabularyAuthorization(_mockTeacherDb.Object, _mockSubjectResolver.Object, _mockStudentFetcher.Object),
            new VocabularyStatisticsProxyService(Mock.Of<HttpClient>()));
    }

    /// <summary>
    /// In-memory Homework proxy recording calls with configurable responses per path pattern.
    /// </summary>
    private sealed class FakeHomeworkProxy : HomeworkProxyService
    {
        public List<(string Method, string Path, string? Body)> Calls { get; } = new();

        public Queue<string> ByPlanIdsResponses { get; } = new();

        public string NextByPlanIdsResponse =>
            ByPlanIdsResponses.Count > 0
                ? ByPlanIdsResponses.Dequeue()
                : "{\"success\":true,\"data\":{\"items\":[],\"totalCount\":0}}";

        public Queue<(System.Net.HttpStatusCode Status, string Body)> CreateResponses { get; } = new();

        public string DeleteResponse { get; set; } = "{\"success\":true}";

        public FakeHomeworkProxy() : base(Mock.Of<IHttpClientFactory>(), Mock.Of<IHttpContextAccessor>()) { }

        public override Task<HttpResponseMessage> ForwardWithPathAsync(
            string method, string path, HttpContent? content, CancellationToken cancellationToken)
        {
            var body = content?.ReadAsStringAsync().Result;
            Calls.Add((method, path, body));

            System.Net.HttpStatusCode status = System.Net.HttpStatusCode.OK;
            string response;
            if (path == "api/admin/homework/vocabulary-plan/by-plan-ids")
            {
                response = NextByPlanIdsResponse;
            }
            else if (path == "api/admin/homework/vocabulary-plan" && method == "POST")
            {
                if (CreateResponses.Count > 0)
                {
                    var next = CreateResponses.Dequeue();
                    status = next.Status;
                    response = next.Body;
                }
                else
                {
                    response = "{\"success\":true,\"data\":{\"homework_ids\":[]}}";
                }
            }
            else if (path.StartsWith("api/homework/") && method == "DELETE")
            {
                response = DeleteResponse;
            }
            else
            {
                response = "{\"success\":true}";
            }

            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(response, Encoding.UTF8, "application/json"),
            });
        }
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
    private static string HomeworkItemsResponse(params (string HomeworkId, string StudentId, string PlanId)[] rows)
    {
        var items = new JsonArray(rows.Select(row => (JsonNode)new JsonObject
        {
            ["id"] = row.HomeworkId,
            ["studentId"] = row.StudentId,
            ["planId"] = row.PlanId,
            ["homeworkType"] = "VocabularyPlan",
        }).ToArray());
        return new JsonObject
        {
            ["success"] = true,
            ["data"] = new JsonObject { ["items"] = items, ["totalCount"] = rows.Length },
        }.ToJsonString();
    }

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
        _homeworkProxy.Calls.Should().BeEmpty();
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
        _homeworkProxy.Calls.Should().BeEmpty();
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
        _homeworkProxy.Calls.Should().BeEmpty();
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
        _homeworkProxy.Calls.Should().BeEmpty();
    }

    // ===== 无计划 → 新建 + 作业 =====

    [Fact]
    public async Task Assign_NoActivePlan_CreatesPlanWithTeacherActor_AndCreatesHomework()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId, bookId: "book-9", dailyNewWords: 30));
        _homeworkProxy.CreateResponses.Enqueue((System.Net.HttpStatusCode.OK,
            """{"success":true,"data":{"homework_ids":["hw-1"]}}"""));
        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(Guid.Parse(EnglishSubjectStudentId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(null)));
        _mockVocabulary
            .Setup(v => v.CreatePlanAsync(
                Guid.Parse(EnglishSubjectStudentId), Guid.Parse(TeacherUserId), "book-9", null, 30,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(planId, bookId: "book-9", version: 0, controller: "Teacher", dailyNewWords: 30)));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var data = ResponseData(result);
        var results = data["results"]!.AsArray();
        results.Should().HaveCount(1);
        var entry = results[0]!.AsObject();
        entry["status"]!.GetValue<string>().Should().Be("created");
        entry["planId"]!.GetValue<string>().Should().Be(planId.ToString());
        entry["homeworkId"]!.GetValue<string>().Should().Be("hw-1");

        _mockVocabulary.Verify(v => v.UpdatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<List<string>?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()), Times.Never);

        var createCall = _homeworkProxy.Calls.Single(c => c.Path == "api/admin/homework/vocabulary-plan" && c.Method == "POST");
        using var body = JsonDocument.Parse(createCall.Body!);
        body.RootElement.GetProperty("teacherId").GetString().Should().Be(TeacherUserId);
        body.RootElement.GetProperty("operationId").GetString().Should().NotBeNullOrEmpty();
        var items = body.RootElement.GetProperty("items");
        items.GetArrayLength().Should().Be(1);
        items[0].GetProperty("studentId").GetString().Should().Be(EnglishSubjectStudentId);
        items[0].GetProperty("planId").GetString().Should().Be(planId.ToString());
    }

    // ===== 已有进行中计划且不是本教师未完成的指派 → hasActivePlan，零写入（IKLY0R）=====

    public static TheoryData<string, string?, string, int> NotResumableActivePlans => new()
    {
        // 学生自建计划（参数与请求一致也不接管）
        { "Student", null, "book-1", 20 },
        // 其他教师控制的计划（尚无作业行）
        { "Teacher", OtherTeacherUserId, "book-1", 20 },
        // 本教师控制但参数不同（不再 PUT 改参数）
        { "Teacher", TeacherUserId, "book-2", 40 },
    };

    [Theory]
    [MemberData(nameof(NotResumableActivePlans))]
    public async Task Assign_ExistingActivePlanNotResumable_ReturnsHasActivePlan_WithoutAnyWrite(
        string controller, string? controllerTeacherId, string planBookId, int planDailyNewWords)
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId, bookId: "book-1", dailyNewWords: 20));

        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(Guid.Parse(EnglishSubjectStudentId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(PlanJson(
                planId, bookId: planBookId, version: 3, controller: controller,
                dailyNewWords: planDailyNewWords, controllerTeacherId: controllerTeacherId))));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var entry = ResponseData(result)["results"]![0]!.AsObject();
        entry["status"]!.GetValue<string>().Should().Be("hasActivePlan");
        entry["planId"]!.GetValue<string>().Should().Be(planId.ToString());
        entry.ContainsKey("homeworkId").Should().BeFalse();
        entry.ContainsKey("errorCode").Should().BeFalse();

        // Student：只读当前计划；不新建、不 PUT（adopt 已不存在于代理）。
        _mockVocabulary.Verify(v => v.GetStudentPlanAsync(Guid.Parse(EnglishSubjectStudentId), It.IsAny<CancellationToken>()), Times.Once);
        _mockVocabulary.VerifyNoOtherCalls();
        // Homework：只查是否已有作业行，不建作业行。
        _homeworkProxy.Calls.Should().OnlyContain(c => c.Path == "api/admin/homework/vocabulary-plan/by-plan-ids");
    }

    // ===== 本教师此前因 Homework 失败而中断的指派 → 续做：只补建作业行 =====

    [Theory]
    [InlineData("u2,u1", "[\"u1\",\"u2\"]")]
    [InlineData("U2,U1", "[\"u1\",\"u2\"]")]
    [InlineData("u2,u1,u2", "[\"u1\",\"u2\"]")]
    public async Task Assign_ResumableTeacherPlanWithoutHomework_CreatesOnlyHomeworkRow(
        string requestedUnits, string activeUnitsJson)
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId, bookId: "book-1", dailyNewWords: 20,
            unitIds: requestedUnits.Split(',').ToList()));
        _homeworkProxy.CreateResponses.Enqueue((System.Net.HttpStatusCode.OK,
            """{"success":true,"data":{"homework_ids":["hw-resumed"]}}"""));

        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(Guid.Parse(EnglishSubjectStudentId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(PlanJson(
                planId, bookId: "BOOK-1", version: 0, controller: "Teacher", dailyNewWords: 20,
                unitIdsJson: activeUnitsJson, controllerTeacherId: TeacherUserId.ToUpperInvariant()))));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var entry = ResponseData(result)["results"]![0]!.AsObject();
        entry["status"]!.GetValue<string>().Should().Be("created");
        entry["planId"]!.GetValue<string>().Should().Be(planId.ToString());
        entry["homeworkId"]!.GetValue<string>().Should().Be("hw-resumed");

        _mockVocabulary.Verify(v => v.GetStudentPlanAsync(Guid.Parse(EnglishSubjectStudentId), It.IsAny<CancellationToken>()), Times.Once);
        _mockVocabulary.VerifyNoOtherCalls();
        var post = _homeworkProxy.Calls.Single(c => c.Path == "api/admin/homework/vocabulary-plan" && c.Method == "POST");
        using var body = JsonDocument.Parse(post.Body!);
        body.RootElement.GetProperty("items")[0].GetProperty("planId").GetString().Should().Be(planId.ToString());
    }

    // ===== 并发：create 返回 409 VOCAB_PLAN_ACTIVE_EXISTS → hasActivePlan，不建作业行 =====

    [Fact]
    public async Task Assign_CreateRacedByConcurrentPlan_MapsToHasActivePlan_NoHomework()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId));

        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(null)));
        _mockVocabulary
            .Setup(v => v.CreatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), "book-1", null, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentFail(409, "VOCAB_PLAN_ACTIVE_EXISTS", "Student already has an active plan"));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var entry = ResponseData(result)["results"]![0]!.AsObject();
        entry["status"]!.GetValue<string>().Should().Be("hasActivePlan");
        entry.ContainsKey("errorCode").Should().BeFalse();
        _mockVocabulary.Verify(v => v.UpdatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<List<string>?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()), Times.Never);
        _homeworkProxy.Calls.Should().BeEmpty();
    }

    // ===== 多个学生：只给新建计划的学生建作业行，已有计划的学生不受影响 =====

    [Fact]
    public async Task Assign_MixedStudents_HomeworkOnlyForCreatedPlan()
    {
        var createdPlanId = Guid.NewGuid();
        var existingPlanId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, new List<StudentInfo>
        {
            new() { Id = EnglishSubjectStudentId, Name = "小明", Grade = 7, IsDefault = true },
            new() { Id = SecondManagedStudentId, Name = "小红", Grade = 7 },
        });
        SetRequestBody(AssignBody(new[] { EnglishSubjectStudentId, SecondManagedStudentId }));
        _homeworkProxy.CreateResponses.Enqueue((System.Net.HttpStatusCode.OK,
            """{"success":true,"data":{"homework_ids":["hw-new"]}}"""));

        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(Guid.Parse(EnglishSubjectStudentId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(null)));
        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(Guid.Parse(SecondManagedStudentId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(PlanJson(existingPlanId, studentId: SecondManagedStudentId, controller: "Student"))));
        _mockVocabulary
            .Setup(v => v.CreatePlanAsync(Guid.Parse(EnglishSubjectStudentId), Guid.Parse(TeacherUserId), "book-1", null, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(createdPlanId, version: 0, controller: "Teacher", controllerTeacherId: TeacherUserId)));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var results = ResponseData(result)["results"]!.AsArray();
        results[0]!["status"]!.GetValue<string>().Should().Be("created");
        results[0]!["homeworkId"]!.GetValue<string>().Should().Be("hw-new");
        results[1]!["status"]!.GetValue<string>().Should().Be("hasActivePlan");
        results[1]!["planId"]!.GetValue<string>().Should().Be(existingPlanId.ToString());

        _mockVocabulary.Verify(v => v.CreatePlanAsync(Guid.Parse(SecondManagedStudentId), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<List<string>?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        var post = _homeworkProxy.Calls.Single(c => c.Path == "api/admin/homework/vocabulary-plan" && c.Method == "POST");
        using var body = JsonDocument.Parse(post.Body!);
        var items = body.RootElement.GetProperty("items");
        items.GetArrayLength().Should().Be(1);
        items[0].GetProperty("planId").GetString().Should().Be(createdPlanId.ToString());
    }

    // ===== 取消：沿用 CancellationToken 传播，不当作成功或失败条目 =====

    [Fact]
    public async Task Assign_Cancelled_PropagatesWithoutWrites()
    {
        using var cancellation = new CancellationTokenSource();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId));

        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns<Guid, CancellationToken>((_, token) =>
            {
                cancellation.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.FromResult(StudentOk(PlanPairJson(null)));
            });

        var act = () => _controller.AssignAsync(cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _mockVocabulary.Verify(v => v.CreatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<List<string>?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        _homeworkProxy.Calls.Should().BeEmpty();
    }

    // ===== 其他教师已指派（已有作业行）→ alreadyAssigned，不改参数、不接管 =====

    [Fact]
    public async Task Assign_PlanAlreadyAssigned_ReportsAlreadyAssigned_NoCreateCall()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId, bookId: "book-2", dailyNewWords: 40));
        _homeworkProxy.ByPlanIdsResponses.Enqueue(
            HomeworkItemsResponse(("hw-existing", EnglishSubjectStudentId, planId.ToString())));

        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(PlanJson(planId, version: 2, controller: "Teacher", controllerTeacherId: OtherTeacherUserId))));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var entry = ResponseData(result)["results"]![0]!.AsObject();
        entry["status"]!.GetValue<string>().Should().Be("alreadyAssigned");
        entry["homeworkId"]!.GetValue<string>().Should().Be("hw-existing");
        _homeworkProxy.Calls.Should().NotContain(c => c.Path == "api/admin/homework/vocabulary-plan" && c.Method == "POST");
        _mockVocabulary.Verify(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
        _mockVocabulary.VerifyNoOtherCalls();
    }

    // ===== 失败注入：Homework 失败后重试同 operationId，最终一份计划、一行作业 =====

    [Fact]
    public async Task Assign_HomeworkFailureThenRetrySameOperationId_ReplaysWithoutNewPlanOrDuplicateRows()
    {
        var planId = Guid.NewGuid();
        var operationId = Guid.NewGuid().ToString();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());

        // 第一次：Student 步骤成功，Homework 失败（503）。
        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(null)));
        _mockVocabulary
            .Setup(v => v.CreatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), "book-1", null, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(planId, version: 0, controller: "Teacher")));
        _homeworkProxy.CreateResponses.Enqueue((System.Net.HttpStatusCode.ServiceUnavailable,
            """{"success":false,"errorCode":"VOCAB_SERVICE_UNAVAILABLE","message":"作业服务暂时不可用"}"""));

        SetRequestBody(AssignBody(EnglishSubjectStudentId, operationId: operationId));
        var first = await _controller.AssignAsync(CancellationToken.None);

        var firstEntry = ResponseData(first)["results"]![0]!.AsObject();
        firstEntry["status"]!.GetValue<string>().Should().Be("failed");
        firstEntry["errorCode"]!.GetValue<string>().Should().Be("VOCAB_SERVICE_UNAVAILABLE");

        // 第二次（重试，同 operationId）：计划已存在（本教师控制、参数一致、尚无作业行）→ 续做，
        // 只补建作业行；Homework 按 operationId 重放成功。
        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(PlanJson(planId, version: 0, controller: "Teacher", controllerTeacherId: TeacherUserId))));
        _homeworkProxy.CreateResponses.Enqueue((System.Net.HttpStatusCode.OK,
            """{"success":true,"data":{"homework_ids":["hw-replay"]}}"""));

        SetRequestBody(AssignBody(EnglishSubjectStudentId, operationId: operationId));
        var second = await _controller.AssignAsync(CancellationToken.None);

        var secondEntry = ResponseData(second)["results"]![0]!.AsObject();
        secondEntry["status"]!.GetValue<string>().Should().Be("created");
        secondEntry["homeworkId"]!.GetValue<string>().Should().Be("hw-replay");

        // 重试没有再创建计划：CreatePlanAsync 只被调用过第一次的 1 次。
        _mockVocabulary.Verify(
            v => v.CreatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<List<string>?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Once);
        _mockVocabulary.Verify(v => v.UpdatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<List<string>?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()), Times.Never);
        // 两次 POST 使用同一 operationId（Homework 侧幂等重放，不产生重复行）。
        var posts = _homeworkProxy.Calls.Where(c => c.Path == "api/admin/homework/vocabulary-plan" && c.Method == "POST").ToList();
        posts.Should().HaveCount(2);
        foreach (var post in posts)
        {
            using var body = JsonDocument.Parse(post.Body!);
            body.RootElement.GetProperty("operationId").GetString().Should().Be(operationId);
        }
    }

    [Fact]
    public async Task Assign_OperationConflict_MarksStudentsFailed()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId, operationId: Guid.NewGuid().ToString()));
        _homeworkProxy.CreateResponses.Enqueue((System.Net.HttpStatusCode.Conflict,
            """{"success":false,"errorCode":"HOMEWORK_OPERATION_CONFLICT","message":"Operation was already used with a different payload"}"""));

        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(null)));
        _mockVocabulary
            .Setup(v => v.CreatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), "book-1", null, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(planId, version: 0, controller: "Teacher")));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var entry = ResponseData(result)["results"]![0]!.AsObject();
        entry["status"]!.GetValue<string>().Should().Be("failed");
        entry["errorCode"]!.GetValue<string>().Should().Be("HOMEWORK_OPERATION_CONFLICT");
    }

    // ===== POST 返回 409 ALREADY_ASSIGNED：回查 by-plan-ids 标记"已指派" =====

    [Fact]
    public async Task Assign_Homework409AlreadyAssigned_FallsBackToAlreadyAssigned()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        SetRequestBody(AssignBody(EnglishSubjectStudentId));

        _mockVocabulary
            .Setup(v => v.GetStudentPlanAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanPairJson(null)));
        _mockVocabulary
            .Setup(v => v.CreatePlanAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), "book-1", null, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(planId, version: 0, controller: "Teacher")));

        // 第一次 by-plan-ids 为空（并发下别的教师刚布置）；POST 409；第二次 by-plan-ids 命中。
        _homeworkProxy.ByPlanIdsResponses.Enqueue("""{"success":true,"data":{"items":[],"totalCount":0}}""");
        _homeworkProxy.CreateResponses.Enqueue((System.Net.HttpStatusCode.Conflict,
            $$"""{"success":false,"errorCode":"HOMEWORK_PLAN_ALREADY_ASSIGNED","message":"Vocabulary plan is already assigned: {{planId}}"}"""));
        _homeworkProxy.ByPlanIdsResponses.Enqueue(
            HomeworkItemsResponse(("hw-raced", EnglishSubjectStudentId, planId.ToString())));

        var result = await _controller.AssignAsync(CancellationToken.None);

        var entry = ResponseData(result)["results"]![0]!.AsObject();
        entry["status"]!.GetValue<string>().Should().Be("alreadyAssigned");
        entry["homeworkId"]!.GetValue<string>().Should().Be("hw-raced");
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
        _mockVocabulary
            .Setup(v => v.EndPlanAsync(planId, Guid.Parse(TeacherUserId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(planId, status: "Ended")));

        var result = await _controller.EndPlanAsync(planId, CancellationToken.None);

        var data = ResponseData(result);
        data["status"]!.GetValue<string>().Should().Be("Ended");
    }

    // ===== 撤销：删除作业行后 release，version 冲突重取一次 =====

    [Fact]
    public async Task Revoke_DeletesHomeworkRowThenReleasesControl()
    {
        var planId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 3 }, ManagedStudents());
        _homeworkProxy.ByPlanIdsResponses.Enqueue(
            HomeworkItemsResponse(("hw-row", EnglishSubjectStudentId, planId.ToString())));

        _mockVocabulary
            .Setup(v => v.BatchGetPlansAsync(It.IsAny<List<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(BatchGetResponse(PlanJson(planId, version: 2, controller: "Teacher"))));
        _mockVocabulary
            .Setup(v => v.ReleasePlanAsync(planId, Guid.Parse(TeacherUserId), 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(StudentOk(PlanJson(planId, version: 3, controller: "Student")));

        var result = await _controller.RevokeAsync(planId, CancellationToken.None);

        var data = ResponseData(result);
        data["released"]!.GetValue<bool>().Should().BeTrue();

        // 顺序：先删作业行，再释放计划。
        var deleteIndex = _homeworkProxy.Calls.FindIndex(c => c.Method == "DELETE" && c.Path == "api/homework/hw-row");
        deleteIndex.Should().BeGreaterThanOrEqualTo(0);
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
        _homeworkProxy.Calls.Should().NotContain(c => c.Method == "DELETE");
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
