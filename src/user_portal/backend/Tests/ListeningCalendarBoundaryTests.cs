using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace WebApi.Tests;

public sealed partial class TextbookAudioBoundaryTests
{
    private static string CalendarBody => new JsonObject
    {
        ["studentId"] = Student,
        ["today"] = "2026-10-27",
        ["trackingFrom"] = "2026-10-27",
        ["month"] = "2026-10",
        ["days"] = new JsonArray(new JsonObject { ["date"] = "2026-10-27", ["listenedMs"] = 600001, ["completed"] = true, ["state"] = "checkedIn", ["secret"] = "hidden" }),
        ["secret"] = "hidden"
    }.ToJsonString();
    [Fact]
    public async Task ListeningCalendarRequiresLoginAndFreshStudentLinkageAndWhitelistsResponses()
    {
        using var f = new Factory(); f.Handler.Body = CalendarBody; using var client = Client(f); using var anonymous = Client(f, false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Query("/api/textbook-audio/listening-calendar"))).StatusCode);
        using var ok = await client.GetAsync(Query("/api/textbook-audio/listening-calendar") + "&month=2026-10&actor=admin");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode); Assert.DoesNotContain("secret", await ok.Content.ReadAsStringAsync()); Assert.False(f.Handler.HasCredentials);
        Assert.Equal("/api/textbook-audio/listening-calendar?studentId=" + Student + "&month=2026-10", f.Handler.Paths.Single());
        f.AllowedStudents = []; Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Query("/api/textbook-audio/listening-calendar"))).StatusCode); Assert.Single(f.Handler.Paths);
    }
    [Fact]
    public async Task ListeningPassRejectsExtraFieldsAndOwnerMismatchWithoutForwarding()
    {
        using var f = new Factory(); using var client = Client(f);
        var body = new { visitId = Guid.NewGuid(), documentId = Document, scopeNodeId = Node, nodeId = Node, audioId = Audio, listenedMs = 0, coveredMs = 0, durationMs = 30000, completed = false };
        f.Handler.Status = 204;
        using var good = await client.PutAsJsonAsync(Query("/api/textbook-audio/listening-passes/" + Guid.NewGuid()), body); Assert.Equal(HttpStatusCode.NoContent, good.StatusCode);
        var invalid = System.Text.Json.JsonSerializer.SerializeToNode(body)!.AsObject(); invalid["studentId"] = Other;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(Query("/api/textbook-audio/listening-passes/" + Guid.NewGuid()), invalid)).StatusCode);
        Assert.Single(f.Handler.Writes); Assert.False(f.Handler.HasCredentials);
    }
    [Fact]
    public async Task LearningClockIsAuthenticatedAndReturnsTheServerBeijingDate()
    {
        using var f = new Factory(); using var client = Client(f); using var anonymous = Client(f, false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/learning/clock")).StatusCode);
        var root = await client.GetFromJsonAsync<JsonObject>("/api/learning/clock");
        Assert.Equal(480, root!["data"]!["offsetMinutes"]!.GetValue<int>());
        Assert.Equal(Ruoyu.Study.Common.Learning.LearningDay.Today().ToString("yyyy-MM-dd"), root["data"]!["today"]!.GetValue<string>());
    }
}
