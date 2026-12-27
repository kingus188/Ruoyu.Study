using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Xunit;

namespace Ruoyu.Study.MistakeReviewBff.Shared.Tests;

public sealed class ExtractionReviewScopeTests
{
    private const string Student = "10000000-0000-0000-0000-000000000001";
    private const string OwnUpload = "extract:20000000000000000000000000000001";

    private static (MistakeReviewController Controller, Mock<IMistakeHttpClient> Mistakes, Mock<IStudentHttpClient> Students) Fixture()
    {
        var mistakes = new Mock<IMistakeHttpClient>(); var students = new Mock<IStudentHttpClient>();
        var subjects = new Mock<ISubjectResolver>();
        subjects.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([2]);
        students.Setup(s => s.GetStudentsByIdentityAccountIdStrictAsync("teacher", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StudentsByAccountResult { Students = [new() { Id = Student }] });
        var controller = new MistakeReviewController(mistakes.Object, students.Object, subjects.Object,
            NullLogger<MistakeReviewController>.Instance)
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "teacher")], "Test")) } }
        };
        return (controller, mistakes, students);
    }

    [Theory]
    [InlineData("", OwnUpload)]
    [InlineData(MistakeSourceKind.Extraction, "")]
    public async Task ArchiveListChecksLinkedStudentForBothExtractionMarkers(string kind, string source)
    {
        var f = Fixture();
        const string unlinked = "another-student";
        f.Controller.Request.QueryString = new QueryString("?studentId=" + unlinked);
        var page = new MistakeItemPageResult();
        page.Items.Add(new MistakeItemDto { Subject = 2, StudentId = unlinked, SourceKind = kind, SourceUploadId = source });
        f.Mistakes.Setup(m => m.GetMistakeItemListAsync(unlinked, 2, 0, MistakeReviewStatus.Confirmed, 1, 20, default))
            .ReturnsAsync(page);

        Assert.IsType<ForbidResult>(await f.Controller.MistakeList(default));
    }

    [Theory]
    [InlineData(Student, MistakeReviewStatus.Confirmed, 200)]
    [InlineData(Student, MistakeReviewStatus.PendingReview, 404)]
    [InlineData("unlinked", MistakeReviewStatus.Confirmed, 403)]
    public async Task ExtractionPicturesKeepTheStaffStudentAssociation(string student, MistakeReviewStatus status, int expected)
    {
        var f = Fixture();
        var id = Guid.NewGuid();
        f.Mistakes.Setup(m => m.GetMistakeItemAsync(id.ToString("D"), It.IsAny<CancellationToken>())).ReturnsAsync(new MistakeItemDto
        {
            ReviewStatus = status, Id = id.ToString("D"), StudentId = student, Subject = 2, SourceUploadId = OwnUpload,
            SourceRegions = [new() { SourceImagePath = "mistakes/extractions/job/versions/key/crop.png" }]
        });
        var emenda = new Mock<Ruoyu.Study.MistakeBff.HttpClients.Emenda.IEmendaHttpClient>(MockBehavior.Strict);
        emenda.Setup(e => e.ReadMistakeImageAsync(id, 0, "small", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaImage([255, 216, 255, 217], "image/jpeg"));
        f.Controller.ControllerContext.HttpContext.Request.QueryString = new QueryString("?studentId=" + student);
        var result = await f.Controller.MistakeImage(id, 0, "small", emenda.Object, default);
        Assert.Equal(expected, result switch { FileContentResult => 200, ObjectResult o => o.StatusCode ?? 200, StatusCodeResult c => c.StatusCode, _ => 0 });
        emenda.Verify(e => e.ReadMistakeImageAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            expected == 200 ? Times.Once() : Times.Never());
    }
}
