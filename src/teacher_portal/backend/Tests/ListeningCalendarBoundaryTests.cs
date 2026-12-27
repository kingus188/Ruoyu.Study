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
        if (scenario == "no-english") f.Subjects.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([1]);
        if (scenario == "non-teacher") f.Teachers.Setup(t => t.IsTeacherByUserIdAsync(Teacher.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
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
    [Fact]
    public async Task ListeningCalendarTeacherForwardsTheStudiaCheckInGoalOnCalendarAndDetails()
    {
        using var f = new Factory();
        f.Reply = (request, _) => Task.FromResult(Response(200, request.RequestUri!.AbsolutePath.Contains("listening-days") ? new JsonObject
        {
            ["studentId"] = Student, ["today"] = "2026-10-27", ["trackingFrom"] = "2026-10-01", ["date"] = "2026-10-26", ["goalMs"] = 900000,
            ["listenedMs"] = 700000, ["completed"] = false, ["page"] = 1, ["pageSize"] = 50, ["totalCount"] = 0, ["items"] = new JsonArray()
        } : new JsonObject { ["studentId"] = Student, ["today"] = "2026-10-27", ["trackingFrom"] = "2026-10-01", ["month"] = "2026-10", ["goalMs"] = 900000, ["days"] = new JsonArray() }));
        using var client = f.Client();
        foreach (var route in new[] { "calendar?month=2026-10", "days/2026-10-26" })
        {
            using var response = await client.GetAsync($"/api/admin/textbook-audio/students/{Student}/{route}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(900000, JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["goalMs"]!.GetValue<long>());
        }
    }
}
