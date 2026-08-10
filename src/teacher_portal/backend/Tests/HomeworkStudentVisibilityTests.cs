using System.Security.Claims;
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
    private readonly RecordingHomeworkProxy _proxy;
    private readonly HomeworkController _controller;

    public HomeworkStudentVisibilityTests()
    {
        _teacherDb = new Mock<TeacherDbService>(
            Mock.Of<IServiceProvider>(), Mock.Of<ILogger<TeacherDbService>>());
        _studentFetcher = new Mock<IStudentInfoFetcher>();
        _proxy = new RecordingHomeworkProxy();
        _controller = new HomeworkController(
            _proxy,
            _teacherDb.Object,
            _studentFetcher.Object,
            Mock.Of<ISubjectResolver>(),
            Mock.Of<IStudentHttpClient>());

        _teacherDb.Setup(service => service.IsTeacherByUserId(TeacherId.ToString())).Returns(true);
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, TeacherId.ToString()) },
                "TestAuth")),
        };
        _controller.ControllerContext = new ControllerContext { HttpContext = context };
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
    public async Task Get_TaskCreatedByAnotherTeacher_ReturnsReadOnlyDetailForManagedStudent()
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
                    ["id"] = homeworkId.ToString(),
                    ["studentId"] = "student-1",
                    ["teacherId"] = otherTeacherId.ToString(),
                },
            }.ToJsonString()),
        };

        var result = await _controller.Get(homeworkId, CancellationToken.None);

        var content = result.Should().BeOfType<ContentResult>().Subject;
        var data = JsonNode.Parse(content.Content!)!["data"]!;
        data["canManage"]!.GetValue<bool>().Should().BeFalse();
        _proxy.Paths.Should().ContainSingle($"api/homework/{homeworkId}");
    }

    private sealed class RecordingHomeworkProxy : HomeworkProxyService
    {
        public List<string> Paths { get; } = new();
        public HttpResponseMessage NextResponse { get; set; } = new(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true}"),
        };

        public RecordingHomeworkProxy()
            : base(Mock.Of<IHttpClientFactory>(), Mock.Of<IHttpContextAccessor>())
        {
        }

        public override Task<HttpResponseMessage> ForwardWithPathAsync(
            string method, string path, HttpContent? content, CancellationToken cancellationToken)
        {
            Paths.Add(path);
            return Task.FromResult(NextResponse);
        }
    }
}
