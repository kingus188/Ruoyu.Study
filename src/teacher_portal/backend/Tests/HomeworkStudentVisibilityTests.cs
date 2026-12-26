using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Controllers;
using TeacherWebApi.Database;
using TeacherWebApi.Services;
using Xunit;

namespace TeacherWebApi.Tests;

public class HomeworkStudentVisibilityTests
{
    private static readonly Guid TeacherId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private readonly Mock<TeacherDbService> _teacherDb;
    private readonly Mock<IStudentInfoFetcher> _studentFetcher;
    private readonly Mock<ISubjectResolver> _subjectResolver;
    private readonly RecordingHomeworkProxy _proxy;
    private readonly HomeworkController _controller;

    public HomeworkStudentVisibilityTests()
    {
        _teacherDb = new Mock<TeacherDbService>(
            Mock.Of<IServiceProvider>(), Mock.Of<ILogger<TeacherDbService>>());
        _studentFetcher = new Mock<IStudentInfoFetcher>();
        _subjectResolver = new Mock<ISubjectResolver>();
        _subjectResolver.Setup(r => r.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([2]);
        _proxy = new RecordingHomeworkProxy();
        _controller = new HomeworkController(
            _proxy,
            _teacherDb.Object,
            _studentFetcher.Object,
            _subjectResolver.Object,
            Mock.Of<IStudentHttpClient>());

        _teacherDb.Setup(service => service.IsTeacherByUserIdAsync(TeacherId.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, TeacherId.ToString()) },
                "TestAuth")),
        };
        _controller.ControllerContext = new ControllerContext { HttpContext = context };
    }

    [Fact]
    public async Task Create_NormalHomework_ForwardsAssignmentInstructions()
    {
        _subjectResolver.Setup(resolver => resolver.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<int> { 1 });
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = "student-1", Name = "Student" } });
        SetRequestBody("""
            {"studentId":"student-1","subject":1,"title":"练习","assignmentInstructions":"完成第1至5题","gradingType":"Points","maxScore":150}
            """);

        var result = await _controller.Create(CancellationToken.None);

        result.Should().BeOfType<ContentResult>().Which.StatusCode.Should().Be(200);
        var body = JsonNode.Parse(_proxy.ForwardedBodies.Should().ContainSingle().Subject)!;
        body["assignmentInstructions"]!.GetValue<string>().Should().Be("完成第1至5题");
        body["gradingType"]!.GetValue<string>().Should().Be("Points");
        body["maxScore"]!.GetValue<decimal>().Should().Be(150m);
        body["teacherId"]!.GetValue<string>().Should().Be(TeacherId.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_CleanedWorksheetRequiresFreshPreview(bool hasImage)
    {
        var worksheetId = Guid.NewGuid();
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new StudentInfo { Id = "student-1", Name = "Student" }]);
        var missing = new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
        if (hasImage) _proxy.NextResponse = missing;
        else _proxy.WriteResponse = missing;
        SetRequestBody(System.Text.Json.JsonSerializer.Serialize(new { studentId = "student-1", subject = 2,
            title = "Practice", worksheetId, assignmentImagePartIds = hasImage ? new[] { "part-1" } : Array.Empty<string>() }));

        var result = await _controller.Create(CancellationToken.None);

        var conflict = result.Should().BeOfType<ConflictObjectResult>().Subject;
        System.Text.Json.JsonSerializer.SerializeToNode(conflict.Value)!["errorCode"]!.GetValue<string>()
            .Should().Be("WORKSHEET_EXPIRED");
        _proxy.Paths.Should().ContainSingle().Which.Should().Contain(hasImage ? "/publication-state" : "/publish");
    }

    [Fact]
    public async Task List_ManagedStudent_ForwardsCanonicalStudentIdWithoutTeacherFilter()
    {
        const string canonicalStudentId = "student-1";
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = canonicalStudentId, Name = "Student" } });
        _controller.Request.QueryString = new QueryString("?studentId=STUDENT-1&subject=2&page=1&size=20");

        await _controller.List(CancellationToken.None);

        _proxy.Paths.Should().ContainSingle();
        _proxy.Paths[0].Should().Contain("studentId=student-1");
        _proxy.Paths[0].Should().Contain("subject=2");
        _proxy.Paths[0].Should().NotContain("teacherId=");
    }

    [Fact]
    public async Task OtherSubjectIsExcludedFromListDetailAndReview()
    {
        _studentFetcher.Setup(f => f.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new StudentInfo { Id = "student-1" }]);
        _controller.Request.QueryString = new QueryString("?studentId=student-1&subject=3");
        (await _controller.List(default)).Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);
        _proxy.Paths.Should().BeEmpty();

        var id = Guid.NewGuid();
        _subjectResolver.Setup(r => r.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([3]);
        _proxy.NextResponse = HomeworkDetailResponse(id, "student-1", TeacherId);
        (await _controller.Get(id, default)).Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);
        _proxy.NextResponse = HomeworkDetailResponse(id, "student-1", TeacherId);
        (await _controller.Review(id, default)).Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);
        _proxy.ForwardedBodies.Should().BeEmpty();
    }

    [Fact]
    public async Task List_UnmanagedStudent_IsForbiddenWithoutForwarding()
    {
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = "student-1", Name = "Student" } });
        _controller.Request.QueryString = new QueryString("?studentId=other-student");

        var result = await _controller.List(CancellationToken.None);

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);
        _proxy.Paths.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_TaskCreatedByAnotherTeacher_ReturnsEqualAccessForManagedStudent()
    {
        var homeworkId = Guid.NewGuid();
        var otherTeacherId = Guid.NewGuid();
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = "student-1", Name = "Student" } });
        _proxy.NextResponse = new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(new JsonObject
            {
                ["success"] = true,
                ["data"] = new JsonObject
                {
                    ["subject"] = 2,
                    ["id"] = homeworkId.ToString(),
                    ["studentId"] = "student-1",
                    ["teacherId"] = otherTeacherId.ToString(),
                },
            }.ToJsonString()),
        };

        var result = await _controller.Get(homeworkId, CancellationToken.None);

        var content = result.Should().BeOfType<ContentResult>().Subject;
        var data = JsonNode.Parse(content.Content!)!["data"]!;
        data["canManage"]!.GetValue<bool>().Should().BeTrue();
        data["canReview"]!.GetValue<bool>().Should().BeTrue();
        _proxy.Paths.Should().ContainSingle($"api/homework/{homeworkId}");
    }

    [Fact]
    public async Task Review_TaskCreatedByAnotherTeacher_ForManagedStudent_IsForwarded()
    {
        var homeworkId = Guid.NewGuid();
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = "student-1", Name = "Student" } });
        _proxy.NextResponse = HomeworkDetailResponse(homeworkId, "student-1", Guid.NewGuid());
        SetRequestBody("{\"gradeValue\":138.5,\"expectedVersion\":4,\"reviewComments\":\"good\",\"reviewerId\":\"client-value\"}");

        var result = await _controller.Review(homeworkId, CancellationToken.None);

        result.Should().BeOfType<ContentResult>().Which.StatusCode.Should().Be(200);
        _proxy.Paths.Should().Equal($"api/homework/{homeworkId}", $"api/homework/{homeworkId}/review");
        _proxy.ForwardedBodies.Should().ContainSingle();
        var body = JsonNode.Parse(_proxy.ForwardedBodies[0])!;
        body["reviewerId"]!.GetValue<string>().Should().Be(TeacherId.ToString());
        body["expectedVersion"]!.GetValue<int>().Should().Be(4);
        body["gradeValue"]!.GetValue<decimal>().Should().Be(138.5m);
    }

    [Fact]
    public async Task Review_UnmanagedStudent_IsForbiddenWithoutForwardingReview()
    {
        var homeworkId = Guid.NewGuid();
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = "student-1", Name = "Student" } });
        _proxy.NextResponse = HomeworkDetailResponse(homeworkId, "other-student", Guid.NewGuid());
        SetRequestBody("{\"score\":88}");

        var result = await _controller.Review(homeworkId, CancellationToken.None);

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);
        _proxy.Paths.Should().ContainSingle($"api/homework/{homeworkId}");
        _proxy.ForwardedBodies.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveAnnotation_TaskCreatedByAnotherTeacher_ForManagedStudent_IsForwarded()
    {
        var homeworkId = Guid.NewGuid();
        const string sourcePath = "uploads/homework/source.jpg";
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = "student-1", Name = "Student" } });
        _proxy.NextResponse = HomeworkDetailResponse(
            homeworkId, "student-1", Guid.NewGuid(), sourcePath);
        SetRequestBody(new JsonObject
        {
            ["sourceImagePath"] = sourcePath,
            ["documentJson"] = "{\"version\":1,\"marks\":[]}",
        }.ToJsonString());

        var result = await _controller.SaveAnnotation(homeworkId, CancellationToken.None);

        result.Should().BeOfType<ContentResult>().Which.StatusCode.Should().Be(200);
        _proxy.Paths.Should().Equal($"api/homework/{homeworkId}", $"api/homework/{homeworkId}/annotations");
        var body = JsonNode.Parse(_proxy.ForwardedBodies.Should().ContainSingle().Subject)!;
        body["teacherId"]!.GetValue<string>().Should().Be(TeacherId.ToString());
        body["sourceImagePath"]!.GetValue<string>().Should().Be(sourcePath);
    }

    [Fact]
    public async Task SaveAnnotation_UnmanagedStudent_IsForbiddenWithoutForwardingWrite()
    {
        var homeworkId = Guid.NewGuid();
        const string sourcePath = "uploads/homework/source.jpg";
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = "student-1", Name = "Student" } });
        _proxy.NextResponse = HomeworkDetailResponse(
            homeworkId, "other-student", Guid.NewGuid(), sourcePath);
        SetRequestBody(new JsonObject
        {
            ["sourceImagePath"] = sourcePath,
            ["documentJson"] = "{\"version\":1,\"marks\":[]}",
        }.ToJsonString());

        var result = await _controller.SaveAnnotation(homeworkId, CancellationToken.None);

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);
        _proxy.Paths.Should().ContainSingle($"api/homework/{homeworkId}");
        _proxy.ForwardedBodies.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Points", 75.5)]
    [InlineData("Percentage", null)]
    [InlineData("CommentOnly", null)]
    public async Task Update_ForwardsGradingWithCreatorAndVersion(string scheme, double? maximum)
    {
        var id = Guid.NewGuid();
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = "student-1", Name = "Student" } });
        _proxy.NextResponse = HomeworkDetailResponse(id, "student-1", TeacherId);
        var request = new JsonObject { ["gradingType"] = scheme, ["expectedVersion"] = 0 };
        if (maximum.HasValue) request["maxScore"] = maximum.Value;
        const string timestamp = "2026-12-15T12:00:00.123456+00:00";
        if (scheme == "CommentOnly") request["confirmResetForUpdatedAt"] = timestamp;
        SetRequestBody(request.ToJsonString());

        (await _controller.Update(id, CancellationToken.None)).Should().BeOfType<ContentResult>();
        var body = JsonNode.Parse(_proxy.ForwardedBodies.Should().ContainSingle().Subject)!;
        body["actorId"]!.GetValue<string>().Should().Be(TeacherId.ToString());
        body["expectedVersion"]!.GetValue<int>().Should().Be(0);
        body["gradingType"]!.GetValue<string>().Should().Be(scheme);
        (body["confirmResetForUpdatedAt"]?.GetValue<string>()).Should().Be(scheme == "CommentOnly" ? timestamp : null);
        (body["maxScore"]?.GetValue<decimal>()).Should().Be((decimal?)maximum);
    }

    [Fact]
    public async Task ManagedStudent_OtherCreatorCannotEditOrDelete()
    {
        var homeworkId = Guid.NewGuid();
        var otherTeacherId = Guid.NewGuid();
        _studentFetcher.Setup(fetcher => fetcher.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = "student-1", Name = "Student" } });

        _proxy.NextResponse = HomeworkDetailResponse(homeworkId, "student-1", otherTeacherId);
        (await _controller.Update(homeworkId, CancellationToken.None))
            .Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);

        _proxy.NextResponse = HomeworkDetailResponse(homeworkId, "student-1", otherTeacherId);
        (await _controller.Delete(homeworkId, CancellationToken.None))
            .Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);

        _proxy.Paths.Should().Equal($"api/homework/{homeworkId}", $"api/homework/{homeworkId}");
        _proxy.Paths.Should().OnlyContain(path => !path.Contains("teacherId=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PreviewUsesUniqueIdsInSelectionOrderAndOnlyPrintableQuestionFields()
    {
        var learner = Guid.NewGuid().ToString();
        _studentFetcher.Setup(f => f.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new StudentInfo { Id = learner, Name = "Learner" }]);
        var ids = new[] {Guid.NewGuid(), Guid.NewGuid()};
        var factory = new Mock<IHttpClientFactory>();
        var handler = new CatalogBatch(ids);
        factory.Setup(f => f.CreateClient("WorksheetCatalog")).Returns(() =>
            new HttpClient(handler, false) { BaseAddress = new("https://catalog.invalid/") });
        var selection = new HomeworkController.PreviewInput(learner, 2, "Practice", [ids[0], ids[1], ids[0]]);
        await _controller.PreviewWorksheet(selection with { Subject = 3 }, factory.Object, default);
        factory.VerifyNoOtherCalls();
        await _controller.PreviewWorksheet(selection, factory.Object, default);
        _proxy.Paths.Should().Equal("api/homework/worksheets/previews");
        var data = JsonNode.Parse(_proxy.ForwardedBodies.Single())!;
        data["questions"]!.AsArray().Select(q => q!["id"]!.GetValue<Guid>()).Should().Equal(ids);
        data["questions"]![0]!["pictures"]![0]!["printWidthMm"]!.GetValue<decimal>().Should().Be(67.5m);
        data.ToJsonString().Should().NotContain("PRIVATE");
    }

    private sealed class CatalogBatch(Guid[] ids) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!;
            body["ids"]!.AsArray().Select(i => i!.GetValue<Guid>()).Should().Equal(ids);
            return new(System.Net.HttpStatusCode.OK) { Content = System.Net.Http.Json.JsonContent.Create(new {
                data = ids.Select(id => new { id, question = new { id, subject = 2, content = "Stem",
                    pictures = new[] { new { key = "a", path = "test.png", printWidthMm = 67.5m } },
                    correctAnswer = "PRIVATE", analysis = "PRIVATE" } }) }) };
        }
    }

    private void SetRequestBody(string json)
    {
        _controller.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(json));
        _controller.Request.ContentType = "application/json";
    }

    private static HttpResponseMessage HomeworkDetailResponse(
        Guid homeworkId, string studentId, Guid teacherId, string? sourceImagePath = null)
        => new(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(new JsonObject
            {
                ["success"] = true,
                ["data"] = new JsonObject
                {
                    ["subject"] = 2,
                    ["id"] = homeworkId.ToString(),
                    ["studentId"] = studentId,
                    ["teacherId"] = teacherId.ToString(),
                    ["detail"] = sourceImagePath == null
                        ? null
                        : new JsonObject
                        {
                            ["imagePaths"] = new JsonArray(sourceImagePath),
                        },
                },
            }.ToJsonString()),
        };

    [Fact]
    public async Task AssignExerciseChecksScopeAndRecoversAnInterruptedConfirmation()
    {
        var student = Guid.NewGuid();
        var report = Guid.NewGuid();
        var file = Guid.NewGuid();
        var key = Guid.NewGuid().ToString("N");
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["AnalysisArchive:PortalKey"] = key }).Build();
        var clients = new Mock<IHttpClientFactory>();
        var archive = new ExerciseArchiveHandler();
        clients.Setup(c => c.CreateClient("AnalysisArchive")).Returns(() =>
            new HttpClient(archive, false) { BaseAddress = new Uri("https://archive.test/") });
        _controller.Request.Host = new HostString("school.test");
        var input = new HomeworkController.ExerciseAssignment("Practice", "Send photos");
        Task<IActionResult> Assign(int subject) => _controller.AssignExerciseAsync(student, subject, report,
            2, file, input, clients.Object, config, default);
        _studentFetcher.Setup(f => f.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo>());
        Assert.Equal(403, ((ObjectResult)await Assign(2)).StatusCode);
        _studentFetcher.Setup(f => f.FetchAsync(TeacherId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = student.ToString() } });
        Assert.IsAssignableFrom<ObjectResult>(await Assign(3));
        Assert.Empty(archive.Calls);
        Assert.Empty(_proxy.Paths);

        var pdf = $"/api/students/{student}/analysis-reports/{report}/revisions/2/files/{file}";
        _proxy.NextResponse = new HttpResponseMessage(HttpStatusCode.NotFound);
        _proxy.WriteResponse = new HttpResponseMessage
        {
            Content = JsonContent.Create(new { success = true, data = new { homework_id = archive.Id } })
        };
        Assert.Equal(503, ((StatusCodeResult)await Assign(2)).StatusCode);
        Assert.Equal($"{pdf}/homework?subject=2", archive.Calls[0].RequestUri!.PathAndQuery);
        Assert.All(archive.Calls, r =>
        {
            Assert.Equal(HttpMethod.Put, r.Method);
            Assert.Equal("Bearer " + key, r.Headers.Authorization!.ToString());
            Assert.Equal("teacher", r.Headers.GetValues("X-Archive-Audience").Single());
        });
        var body = JsonNode.Parse(Assert.Single(_proxy.ForwardedBodies))!.AsObject();
        Assert.Equal(archive.Id.ToString(), body["id"]!.ToString());
        Assert.Equal(TeacherId.ToString(), body["teacherId"]!.ToString());
        Assert.Equal("CommentOnly", body["gradingType"]!.ToString());
        var attachment = Assert.Single(body["attachments"]!.AsArray())!;
        Assert.Equal("link", attachment["kind"]!.ToString());
        Assert.Equal($"https://school.test{pdf}?subject=2&exercise=1", attachment["url"]!.ToString());
        Assert.DoesNotContain(key, body.ToJsonString());
        body["homeworkType"] = "Normal";
        body["subject"] = 3;
        _proxy.NextResponse = new HttpResponseMessage { Content = JsonContent.Create(new { data = body }) };
        Assert.IsType<ConflictResult>(await Assign(2));
        body["subject"] = 2;
        _proxy.NextResponse = new HttpResponseMessage { Content = JsonContent.Create(new { data = body }) };
        Assert.IsType<OkObjectResult>(await Assign(2));
        Assert.IsType<OkObjectResult>(await Assign(2));
        Assert.Single(_proxy.ForwardedBodies);
        Assert.True(archive.Confirmed);
    }

    private sealed class ExerciseArchiveHandler : HttpMessageHandler
    {
        public Guid Id { get; } = Guid.NewGuid();
        public bool Confirmed { get; private set; }
        public List<HttpRequestMessage> Calls { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Add(request);
            if (request.RequestUri!.Query.EndsWith("&confirm=" + Id, StringComparison.Ordinal))
            {
                if (Calls.Count == 2) throw new HttpRequestException("Confirmation unavailable");
                Confirmed = true;
            }
            return Task.FromResult(new HttpResponseMessage
            {
                Content = JsonContent.Create(new { homeworkId = Id, confirmed = Confirmed, name = "practice.pdf" })
            });
        }
    }

    private sealed class RecordingHomeworkProxy : HomeworkProxyService
    {
        public List<string> Paths { get; } = new();
        public List<string> ForwardedBodies { get; } = new();
        public HttpResponseMessage NextResponse { get; set; } = new(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true}"),
        };

        public HttpResponseMessage? WriteResponse { get; set; }

        public RecordingHomeworkProxy()
            : base(Mock.Of<IHttpClientFactory>(), Mock.Of<IHttpContextAccessor>())
        {
        }

        public override async Task<HttpResponseMessage> ForwardAsync(
            string method, string path, HttpContent? content, CancellationToken cancellationToken)
        {
            Paths.Add(path);
            if (content != null)
                ForwardedBodies.Add(await content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("{\"success\":true}"),
            };
        }

        public override async Task<HttpResponseMessage> ForwardWithPathAsync(
            string method, string path, HttpContent? content, CancellationToken cancellationToken)
        {
            Paths.Add(path);
            if (content != null)
                ForwardedBodies.Add(await content.ReadAsStringAsync(cancellationToken));
            return !HttpMethods.IsGet(method)
                ? WriteResponse ?? new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"success\":true}"),
                }
                : NextResponse;
        }
    }
}
