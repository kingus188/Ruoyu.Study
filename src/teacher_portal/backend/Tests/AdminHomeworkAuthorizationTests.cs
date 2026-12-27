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
/// Authorization and request-normalization tests for AdminHomeworkController.
/// Covers Teacher identity, managed students, authorized subjects, claims-derived teacherId,
/// progress ownership, and current-teacher task listing.
/// </summary>
public class AdminHomeworkAuthorizationTests
{
    private readonly Mock<TeacherDbService> _mockTeacherDb;
    private readonly Mock<IStudentInfoFetcher> _mockStudentFetcher;
    private readonly Mock<ISubjectResolver> _mockSubjectResolver;
    private readonly FakeHomeworkProxy _fakeProxy;
    private readonly Mock<ILogger<AdminHomeworkController>> _mockLogger;
    private readonly AdminHomeworkController _controller;

    public AdminHomeworkAuthorizationTests()
    {
        _mockTeacherDb = new Mock<TeacherDbService>(
            Mock.Of<IServiceProvider>(), Mock.Of<ILogger<TeacherDbService>>());
        _mockStudentFetcher = new Mock<IStudentInfoFetcher>();
        _mockSubjectResolver = new Mock<ISubjectResolver>();
        _fakeProxy = new FakeHomeworkProxy();
        _mockLogger = new Mock<ILogger<AdminHomeworkController>>();
        _controller = new AdminHomeworkController(
            _fakeProxy,
            _mockTeacherDb.Object,
            _mockStudentFetcher.Object,
            _mockSubjectResolver.Object,
            _mockLogger.Object);
    }

    /// <summary>
    /// In-memory proxy that records calls and returns a configured response.
    /// </summary>
    private sealed class FakeHomeworkProxy : HomeworkProxyService
    {
        public List<string> ForwardPaths { get; } = new();
        public List<(string Method, string Path, string? Body)> ForwardBodies { get; } = new();
        public HttpResponseMessage NextResponse { get; set; } = new(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true}"),
        };

        public string? DetailStudentId { get; set; }

        public FakeHomeworkProxy() : base(Mock.Of<IHttpClientFactory>(), Mock.Of<IHttpContextAccessor>()) { }

        public override Task<HttpResponseMessage> ForwardAsync(
            string method, string path, HttpContent? content, CancellationToken cancellationToken)
        {
            var body = content?.ReadAsStringAsync().Result;
            ForwardBodies.Add((method, path, body));
            return Task.FromResult(NextResponse);
        }

        public override Task<HttpResponseMessage> ForwardWithPathAsync(
            string method, string path, HttpContent? content, CancellationToken cancellationToken)
        {
            ForwardPaths.Add(path);
            if (path.StartsWith("api/homework/") && DetailStudentId != null)
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                    { Content = System.Net.Http.Json.JsonContent.Create(new { data = new { studentId = DetailStudentId, subject = 1 } }) });
            return Task.FromResult(NextResponse);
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
        _mockTeacherDb.Setup(d => d.IsTeacherByUserIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _mockSubjectResolver.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync(subjects);
        _mockStudentFetcher.Setup(f => f.FetchAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(students);
    }

    private void SetRequestBody(string json)
    {
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        _controller.ControllerContext.HttpContext!.Request.Body = stream;
    }

    private const string TeacherUserId = "00000000-0000-0000-0000-000000000001";
    private const string NonTeacherUserId = "00000000-0000-0000-0000-000000000002";

    // Non-teachers cannot create periodic tasks.

    [Fact]
    public async Task CreatePeriodic_NonTeacher_Forbidden()
    {
        SetTeacherUser(NonTeacherUserId);
        _mockTeacherDb.Setup(d => d.IsTeacherByUserIdAsync(NonTeacherUserId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        SetRequestBody("{}");

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(403);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_FORBIDDEN");
    }

    // Teachers cannot use unauthorized subjects.

    [Fact]
    public async Task CreatePeriodic_UnauthorizedSubject_BadRequest()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1, 2 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody(JsonSerializer.Serialize(new { studentIds = new[] { "s1" }, subject = 5, title = "T", periodDays = 10, startDate = "2026-07-01" }));

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(400);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_SUBJECT_NOT_ASSIGNED");
    }

    // Teachers cannot assign tasks to unmanaged students.

    [Fact]
    public async Task CreatePeriodic_UnmanagedStudent_Forbidden()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody(JsonSerializer.Serialize(new { studentIds = new[] { "s1", "intruder" }, subject = 1, title = "T", periodDays = 10, startDate = "2026-07-01" }));

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(403);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_FORBIDDEN");
    }

    // Valid task creation injects teacherId from claims.

    [Fact]
    public async Task CreatePeriodic_ValidTeacher_ProxyCalledWithInjectedTeacherId()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody(JsonSerializer.Serialize(new
        {
            studentIds = new[] { "s1" },
            subject = 1,
            title = "T",
            assignmentInstructions = "每天上传练习照片",
            periodDays = 10,
            startDate = "2026-07-01",
            teacherId = "client-fake-id",
        }));

        await _controller.CreatePeriodic(CancellationToken.None);

        _fakeProxy.ForwardBodies.Should().HaveCount(1);
        var forwarded = _fakeProxy.ForwardBodies[0].Body;
        forwarded.Should().NotBeNull();

        // Assert the canonical outbound body structure, not just string Contains.
        using var doc = JsonDocument.Parse(forwarded!);
        var root = doc.RootElement;

        // teacherId must be exactly the claims value, never the client-supplied value.
        root.GetProperty("teacherId").GetString().Should().Be(TeacherUserId);
        forwarded.Should().NotContain("client-fake-id");

        // Each logical field appears exactly once (camelCase), no case-duplicate leakage.
        root.TryGetProperty("TeacherId", out _).Should().BeFalse();
        root.TryGetProperty("StudentIds", out _).Should().BeFalse();
        root.TryGetProperty("Subject", out _).Should().BeFalse();

        // studentIds contains only the managed student.
        root.GetProperty("studentIds").EnumerateArray().Select(e => e.GetString()).Should().ContainSingle("s1");
        root.GetProperty("subject").GetInt32().Should().Be(1);
        root.GetProperty("title").GetString().Should().Be("T");
        root.GetProperty("assignmentInstructions").GetString().Should().Be("每天上传练习照片");
        root.GetProperty("periodDays").GetInt32().Should().Be(10);
        root.GetProperty("startDate").GetString().Should().Be("2026-07-01");
    }

    [Fact]
    public async Task CreatePeriodic_DuplicateStudentIds_ForwardsOneCanonicalStudent()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "A", Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody(JsonSerializer.Serialize(new
        {
            studentIds = new[] { "A", "A" },
            subject = 1,
            title = "T",
            periodDays = 10,
            startDate = "2026-07-01",
        }));

        await _controller.CreatePeriodic(CancellationToken.None);

        using var document = JsonDocument.Parse(_fakeProxy.ForwardBodies.Single().Body!);
        document.RootElement.GetProperty("studentIds").EnumerateArray()
            .Select(element => element.GetString())
            .Should().ContainSingle().Which.Should().Be("A");
    }

    [Fact]
    public async Task CreatePeriodic_GuidCaseVariants_ForwardsCanonicalStudentOnce()
    {
        var canonicalStudentId = Guid.NewGuid().ToString();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = canonicalStudentId, Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody(JsonSerializer.Serialize(new
        {
            studentIds = new[] { canonicalStudentId.ToUpperInvariant(), canonicalStudentId },
            subject = 1,
            title = "T",
            periodDays = 10,
            startDate = "2026-07-01",
        }));

        await _controller.CreatePeriodic(CancellationToken.None);

        using var document = JsonDocument.Parse(_fakeProxy.ForwardBodies.Single().Body!);
        document.RootElement.GetProperty("studentIds").EnumerateArray()
            .Select(element => element.GetString())
            .Should().ContainSingle().Which.Should().Be(canonicalStudentId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreatePeriodic_MultipleStudents_ReturnsBadRequestWithoutForwarding(bool includeDuplicates)
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "A", Name = "A", Grade = 7, IsDefault = true },
            new() { Id = "B", Name = "B", Grade = 7, IsDefault = false },
        });
        SetRequestBody(JsonSerializer.Serialize(new
        {
            studentIds = includeDuplicates ? new[] { " A ", "B", "a" } : new[] { "A", "B" },
            subject = 1,
            title = "T",
            periodDays = 10,
            startDate = "2026-07-01",
        }));

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var response = result.Should().BeOfType<ObjectResult>().Subject;
        response.StatusCode.Should().Be(400);
        JsonResponse(response.Value).Should().Contain("HOMEWORK_SINGLE_STUDENT_REQUIRED");
        _fakeProxy.ForwardBodies.Should().BeEmpty();
    }

    [Fact]
    public async Task CreatePeriodic_WhitespaceOnlyStudentIds_ReturnsRequired_NoForwarding()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "A", Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody(JsonSerializer.Serialize(new
        {
            studentIds = new[] { string.Empty, " ", "\t" },
            subject = 1,
            title = "T",
            periodDays = 10,
            startDate = "2026-07-01",
        }));

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var response = result.Should().BeOfType<ObjectResult>().Subject;
        response.StatusCode.Should().Be(400);
        JsonResponse(response.Value).Should().Contain("HOMEWORK_STUDENT_IDS_REQUIRED");
        _fakeProxy.ForwardBodies.Should().BeEmpty();
    }

    [Theory]
    [InlineData("2026/07/01")]
    [InlineData("07/01/2026")]
    [InlineData("2026-02-30")]
    public async Task CreatePeriodic_InvalidStartDate_ReturnsInvalidDate_NoForwarding(string startDate)
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody(JsonSerializer.Serialize(new
        {
            studentIds = new[] { "s1" },
            subject = 1,
            title = "T",
            periodDays = 10,
            startDate,
        }));

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var response = result.Should().BeOfType<ObjectResult>().Subject;
        response.StatusCode.Should().Be(400);
        JsonResponse(response.Value).Should().Contain("HOMEWORK_INVALID_DATE");
        _fakeProxy.ForwardBodies.Should().BeEmpty();
    }

    [Fact]
    public async Task CreatePeriodic_NonStringStartDate_ReturnsInvalidRequest_NoForwarding()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody(new JsonObject
        {
            ["studentIds"] = new JsonArray("s1"),
            ["subject"] = 1,
            ["title"] = "T",
            ["periodDays"] = 10,
            ["startDate"] = 20260701,
        }.ToJsonString());

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var response = result.Should().BeOfType<ObjectResult>().Subject;
        response.StatusCode.Should().Be(400);
        JsonResponse(response.Value).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _fakeProxy.ForwardBodies.Should().BeEmpty();
    }

    // Conflicting case variants return 400.

    private static string BuildConflictingBody(string canonicalKey, string canonicalValue, string duplicateKey, string duplicateValue)
    {
        var json = new JsonObject { [canonicalKey] = canonicalValue, [duplicateKey] = duplicateValue };
        return json.ToJsonString();
    }

    private static string BuildConflictingBody(JsonObject extra)
    {
        var json = new JsonObject
        {
            ["studentIds"] = new JsonArray("s1"),
            ["subject"] = 1,
            ["title"] = "T",
            ["periodDays"] = 10,
            ["startDate"] = "2026-07-01",
        };
        foreach (var kv in extra)
            json[kv.Key] = kv.Value?.DeepClone();
        return json.ToJsonString();
    }

    [Fact]
    public async Task CreatePeriodic_ConflictingCaseDuplicateStudentIds_Returns400()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        // studentIds + StudentIds with conflicting values → ambiguous.
        var body = BuildConflictingBody(new JsonObject
        {
            ["studentIds"] = new JsonArray("s1"),
            ["StudentIds"] = new JsonArray("intruder"),
        });
        SetRequestBody(body);

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(400);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _fakeProxy.ForwardBodies.Should().BeEmpty(); // must not forward anything
    }

    [Fact]
    public async Task CreatePeriodic_ConflictingCaseDuplicateSubject_Returns400()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1, 9 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        var body = BuildConflictingBody(new JsonObject
        {
            ["subject"] = 1,
            ["Subject"] = 9,
        });
        SetRequestBody(body);

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(400);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _fakeProxy.ForwardBodies.Should().BeEmpty();
    }

    [Fact]
    public async Task CreatePeriodic_ConflictingCaseDuplicateTeacherId_Returns400()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        var body = BuildConflictingBody(new JsonObject
        {
            ["teacherId"] = TeacherUserId,
            ["TeacherId"] = "00000000-0000-0000-0000-000000000099",
        });
        SetRequestBody(body);

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(400);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _fakeProxy.ForwardBodies.Should().BeEmpty();
    }

    [Fact]
    public async Task CreatePeriodic_MalformedJson_Returns400()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody("{ not valid json");

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(400);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _fakeProxy.ForwardBodies.Should().BeEmpty();
    }

    [Fact]
    public async Task CreatePeriodic_StudentIdsNotArray_Returns400()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody(JsonSerializer.Serialize(new
        {
            studentIds = "not-an-array",
            subject = 1,
            title = "T",
            periodDays = 10,
            startDate = "2026-07-01",
        }));

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(400);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _fakeProxy.ForwardBodies.Should().BeEmpty();
    }

    [Theory]
    [InlineData("studentIds")]
    [InlineData("subject")]
    [InlineData("periodDays")]
    [InlineData("startDate")]
    public async Task CreatePeriodic_NullTypedField_Returns400_NoForwarding(string fieldName)
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        var payload = new JsonObject
        {
            ["studentIds"] = new JsonArray("s1"),
            ["subject"] = 1,
            ["title"] = "T",
            ["periodDays"] = 10,
            ["startDate"] = "2026-07-01",
        };
        payload[fieldName] = null;
        SetRequestBody(payload.ToJsonString());

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var response = result.Should().BeOfType<ObjectResult>().Subject;
        response.StatusCode.Should().Be(400);
        JsonResponse(response.Value).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _fakeProxy.ForwardBodies.Should().BeEmpty();
    }

    [Fact]
    public async Task CreatePeriodic_EmptyBody_Returns400()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });
        SetRequestBody("");

        var result = await _controller.CreatePeriodic(CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(400);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _fakeProxy.ForwardBodies.Should().BeEmpty();
    }

    // Non-teachers cannot view progress.

    [Fact]
    public async Task GetStudentsProgress_NonTeacher_Forbidden()
    {
        SetTeacherUser(NonTeacherUserId);
        _mockTeacherDb.Setup(d => d.IsTeacherByUserIdAsync(NonTeacherUserId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _controller.GetStudentsProgress(
            Guid.NewGuid(), "s1", CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(403);
    }

    // Valid progress requests use the canonical managed student ID.

    [Fact]
    public async Task GetStudentsProgress_ValidTeacher_ProxyCalledWithCanonicalStudentId()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });

        _fakeProxy.DetailStudentId = "s1";
        await _controller.GetStudentsProgress(Guid.NewGuid(), "S1", CancellationToken.None);

        _fakeProxy.ForwardPaths.Should().HaveCount(2);
        _fakeProxy.ForwardPaths[1].Should().Contain("studentId=s1");
        _fakeProxy.ForwardPaths[1].Should().NotContain("teacherId=");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PeriodicHomeworkForAnotherSubjectDoesNotForwardProgressOrCalendar(bool calendar)
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, [2], [new() { Id = "s1", Name = "A" }]);
        _fakeProxy.DetailStudentId = "s1"; // The persisted homework has subject 1.
        var id = Guid.NewGuid();

        var result = calendar
            ? await _controller.GetStudentCalendar(id, "s1", CancellationToken.None)
            : await _controller.GetStudentsProgress(id, "s1", CancellationToken.None);

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);
        _fakeProxy.ForwardPaths.Should().Equal($"api/homework/{id}");
    }

    [Theory]
    [InlineData(true, 503, "{}")]
    [InlineData(false, 503, "{}")]
    [InlineData(true, 200, "invalid-json")]
    [InlineData(false, 200, "{\"data\":{}}")]
    public async Task UnavailableAssignmentReturnsBadGatewayWithoutReadingStudentActivity(bool calendar, int upstreamStatus, string payload)
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, [1], [new() { Id = "s1", Name = "A" }]);
        _fakeProxy.NextResponse = new HttpResponseMessage((System.Net.HttpStatusCode)upstreamStatus) { Content = new StringContent(payload) };
        var id = Guid.NewGuid();

        var result = calendar
            ? await _controller.GetStudentCalendar(id, "s1", CancellationToken.None)
            : await _controller.GetStudentsProgress(id, "s1", CancellationToken.None);

        result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(502);
        _fakeProxy.ForwardPaths.Should().Equal($"api/homework/{id}");
    }

    // Check-in calendar: the BFF gates on Teacher identity and managed students before any
    // of a student's uploaded images can be reached.

    [Fact]
    public async Task GetStudentCalendar_NonTeacher_Forbidden_NoForwarding()
    {
        SetTeacherUser(NonTeacherUserId);
        _mockTeacherDb.Setup(d => d.IsTeacherByUserIdAsync(NonTeacherUserId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _controller.GetStudentCalendar(Guid.NewGuid(), "s1", CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(403);
        _fakeProxy.ForwardPaths.Should().BeEmpty();
    }

    [Fact]
    public async Task GetStudentCalendar_UnmanagedStudent_Forbidden_NoForwarding()
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });

        var result = await _controller.GetStudentCalendar(Guid.NewGuid(), "intruder", CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(403);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_FORBIDDEN");
        _fakeProxy.ForwardPaths.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetStudentCalendar_MissingStudentId_BadRequest_NoForwarding(string? studentId)
    {
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = "s1", Name = "A", Grade = 7, IsDefault = true },
        });

        var result = await _controller.GetStudentCalendar(Guid.NewGuid(), studentId, CancellationToken.None);

        var obj = result as ObjectResult;
        obj!.StatusCode.Should().Be(400);
        JsonResponse(obj.Value).Should().Contain("HOMEWORK_STUDENT_IDS_REQUIRED");
        _fakeProxy.ForwardPaths.Should().BeEmpty();
    }

    [Fact]
    public async Task GetStudentCalendar_ValidTeacher_ProxyCalledWithCanonicalStudentId()
    {
        var canonicalStudentId = Guid.NewGuid().ToString();
        var homeworkId = Guid.NewGuid();
        SetTeacherUser(TeacherUserId);
        SetupTeacher(TeacherUserId, new List<int> { 1 }, new List<StudentInfo>
        {
            new() { Id = canonicalStudentId, Name = "A", Grade = 7, IsDefault = true },
        });

        // Client casing must not change the outbound value: the canonical ID is forwarded.
        _fakeProxy.DetailStudentId = canonicalStudentId;
        await _controller.GetStudentCalendar(
            homeworkId, canonicalStudentId.ToUpperInvariant(), CancellationToken.None);

        _fakeProxy.ForwardPaths.Should().HaveCount(2);
        var path = _fakeProxy.ForwardPaths[1];
        path.Should().StartWith($"api/admin/homework/{homeworkId}/student-calendar");
        path.Should().NotContain("teacherId=");
        path.Should().Contain($"studentId={canonicalStudentId}");
    }

    private static string JsonResponse(object? value)
    {
        return JsonSerializer.Serialize(value);
    }
}
