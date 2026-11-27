using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeReviewBff.Shared.Models;
using Xunit;

namespace Ruoyu.Study.MistakeReviewBff.Shared.Tests;

public sealed class ExtractionReviewScopeTests
{
    private const string Student = "10000000-0000-0000-0000-000000000001";
    private const string OwnUpload = "extract:20000000000000000000000000000001";
    private const string ForeignUpload = "extract:20000000000000000000000000000002";

    private static (MistakeReviewController Controller, Mock<IMistakeHttpClient> Mistakes, Mock<IStudentHttpClient> Students) Fixture()
    {
        var mistakes = new Mock<IMistakeHttpClient>(); var students = new Mock<IStudentHttpClient>();
        var subjects = new Mock<ISubjectResolver>();
        subjects.Setup(s => s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns([2]);
        var uploads = new List<PendingReviewUploadDto>
        {
            new() { SourceUploadId = OwnUpload, StudentId = Student, Subject = 2, PendingCount = 1 },
            new() { SourceUploadId = ForeignUpload, StudentId = "unlinked", Subject = 2, PendingCount = 1 },
            new() { SourceUploadId = "legacy", StudentId = "legacy-student", Subject = 2, PendingCount = 1 }
        };
        mistakes.Setup(m => m.GetPendingReviewUploadsAsync(1, 50, It.IsAny<IReadOnlyList<int>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PendingReviewUploadListResult { Uploads = uploads });
        mistakes.Setup(m => m.GetMistakeItemsByUploadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string upload, CancellationToken _) => new MistakeItemsByUploadResult { Items = [new()
            {
                Id = upload, StudentId = uploads.Single(u => u.SourceUploadId == upload).StudentId,
                SourceUploadId = upload, Subject = 2, ReviewStatus = MistakeReviewStatus.PendingReview
            }] });
        students.Setup(s => s.GetStudentsByIdentityAccountIdStrictAsync("teacher", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StudentsByAccountResult { Students = [new() { Id = Student }] });
        var controller = new MistakeReviewController(mistakes.Object, students.Object, subjects.Object,
            NullLogger<MistakeReviewController>.Instance, Mock.Of<IHttpClientFactory>())
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "teacher")], "Test")) } }
        };
        return (controller, mistakes, students);
    }

    [Theory]
    [InlineData(Student, 200)]
    [InlineData("unlinked", 403)]
    public async Task ExtractionPicturesKeepTheStaffStudentAssociation(string student, int expected)
    {
        var f = Fixture();
        var id = Guid.NewGuid();
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(id.ToString("D"), It.IsAny<CancellationToken>())).ReturnsAsync(new MistakeItemDto
        {
            Id = id.ToString("D"), StudentId = student, Subject = 2, SourceUploadId = OwnUpload,
            SourceRegions = [new() { SourceImagePath = "mistakes/extractions/job/versions/key/crop.png" }]
        });
        var emenda = new Mock<Ruoyu.Study.MistakeBff.HttpClients.Emenda.IEmendaHttpClient>(MockBehavior.Strict);
        emenda.Setup(e => e.ReadMistakeImageAsync(id, 0, "small", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaImage([255, 216, 255, 217], "image/jpeg"));
        f.Controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=" + student);
        var result = await f.Controller.ConversationImage(id, 0, "small", emenda.Object, default);
        Assert.Equal(expected, result switch { FileContentResult => 200, ObjectResult o => o.StatusCode ?? 200, StatusCodeResult c => c.StatusCode, _ => 0 });
        emenda.Verify(e => e.ReadMistakeImageAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            expected == 200 ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task UnlinkedExtractionsAreFilteredBeforeCountsAndPagingWithoutChangingLegacyScope()
    {
        var f = Fixture();
        var result = Assert.IsType<OkObjectResult>(await f.Controller.PendingItems(default));
        var data = Assert.IsType<PendingReviewItemListResponse>(result.Value);
        Assert.Equal(2, data.Total); Assert.Equal(2, data.AllSubjectsTotal); Assert.Equal(2, data.SubjectCounts[2]);
        Assert.Equal(new[] { OwnUpload, "legacy" }, data.Data.Select(item => item.SourceUploadId));
        f.Mistakes.Verify(m => m.GetMistakeItemsByUploadAsync(ForeignUpload, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StudentFilterAppliesBeforePagingAndKeepsGlobalBadge()
    {
        var f = Fixture();
        f.Controller.Request.QueryString = new QueryString("?studentId=legacy-student&pageSize=1");
        var result = Assert.IsType<OkObjectResult>(await f.Controller.PendingItems(default));
        var data = Assert.IsType<PendingReviewItemListResponse>(result.Value);
        Assert.Equal(2, data.AllSubjectsTotal);
        Assert.Equal(1, data.Total);
        Assert.Equal("legacy-student", Assert.Single(data.Data).StudentId);
        f.Mistakes.Verify(m => m.GetMistakeItemsByUploadAsync(OwnUpload, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task MappingFailureReturns503RatherThanAnEmptyQueue()
    {
        var f = Fixture();
        f.Students.Setup(s => s.GetStudentsByIdentityAccountIdStrictAsync("teacher", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("private upstream failure"));
        var result = Assert.IsAssignableFrom<ObjectResult>(await f.Controller.PendingItems(default));
        Assert.Equal(503, result.StatusCode);
        f.Mistakes.Verify(m => m.GetMistakeItemsByUploadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpstreamCrossStudentRowsFailClosed()
    {
        var f = Fixture();
        f.Mistakes.Setup(m => m.GetMistakeItemsByUploadAsync(OwnUpload, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakeItemsByUploadResult { Items = [new() { StudentId = "other", SourceUploadId = OwnUpload }] });
        var result = Assert.IsAssignableFrom<ObjectResult>(await f.Controller.PendingItems(default));
        Assert.Equal(502, result.StatusCode);
    }

    [Theory]
    [InlineData(200, "{\"success\":false,\"data\":{\"students\":[]}}")]
    [InlineData(503, "{\"success\":false}")]
    [InlineData(200, "{\"success\":true,\"data\":{}}")]
    public async Task StrictClientRejectsFailureAndMissingMappings(int status, string body)
    {
        using var http = new HttpClient(new Reply(status, body)) { BaseAddress = new("https://students.fixture") };
        var client = new StudentHttpClient(http, NullLogger<StudentHttpClient>.Instance);
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetStudentsByIdentityAccountIdStrictAsync("teacher"));
    }

    [Fact]
    public async Task StrictClientDistinguishesSuccessfulEmptyMappingsAndEscapesAccountPath()
    {
        using var reply = new Reply(200, "{\"success\":true,\"data\":{\"students\":[]}}");
        using var http = new HttpClient(reply) { BaseAddress = new("https://students.fixture") };
        var client = new StudentHttpClient(http, NullLogger<StudentHttpClient>.Instance);
        Assert.Empty((await client.GetStudentsByIdentityAccountIdStrictAsync("teacher/account")).Students);
        Assert.Equal("https://students.fixture/api/accounts/teacher%2Faccount/students", reply.Url);
    }

    private sealed class Reply(int status, string body) : HttpMessageHandler
    {
        internal string? Url { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Url = request.RequestUri!.AbsoluteUri;
            return Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)
                { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") });
        }
    }
}
