using System.Net;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Moq;
using Xunit;
namespace TeacherWebApi.Tests;

public sealed partial class VocabularyOverviewBoundaryTests
{
    [Theory]
    [InlineData("anonymous", 401)]
    [InlineData("unmanaged", 403)]
    [InlineData("no-english", 403)]
    [InlineData("non-teacher", 403)]
    public async Task ListeningCalendarTeacherAccessIsBoundToExistingStudentAndSubjectPermissions(string scenario, int status)
    {
        using var f = new Factory();
        if (scenario == "no-english") f.Subjects.Setup(s => s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns([1]);
        if (scenario == "non-teacher") f.Teachers.Setup(t => t.IsTeacherByUserId(Teacher.ToString())).Returns(false);
        using var client = f.Client(scenario != "anonymous");
        using var response = await client.GetAsync($"/api/admin/textbook-audio/students/{(scenario == "unmanaged" ? Other : Student)}/calendar");
        Assert.Equal(status, (int)response.StatusCode); Assert.Empty(f.Calls);
    }
    [Fact]
    public async Task ListeningCalendarTeacherReadsCanonicalStudentWithoutCredentialsAndDropsUnknownFields()
    {
        using var f = new Factory(); f.Reply = (_, _) => Task.FromResult(Response(200, new JsonObject { ["studentId"] = Student, ["today"] = "2026-10-27", ["trackingFrom"] = "2026-10-27", ["month"] = "2026-10", ["days"] = new JsonArray(), ["secret"] = "hidden" }));
        using var client = f.Client(); using var response = await client.GetAsync($"/api/admin/textbook-audio/students/{Student}/calendar?month=2026-10&studentId={Other}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.DoesNotContain("secret", await response.Content.ReadAsStringAsync()); Assert.False(f.CredentialSeen);
        Assert.Equal($"/api/textbook-audio/listening-calendar?studentId={Student}&month=2026-10", Assert.Single(f.Calls));
    }
}
