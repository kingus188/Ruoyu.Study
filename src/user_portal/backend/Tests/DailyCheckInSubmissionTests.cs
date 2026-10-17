using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

/// <summary>
/// Daily check-in submission through the User Portal BFF (ADR-0005): validation of partIds and
/// legacy staging imagePaths, preflight before promotion, forwarding of promoted paths only, and
/// compensation when Homework answers with a failure.
/// </summary>
public class DailyCheckInSubmissionTests : TestBase
{
    private const string StudentId = "3f1c2a7e-0d4b-4a59-9a43-6f0b7d2e8c11";
    private static readonly Guid HomeworkId = Guid.Parse("8b0e5d6a-41f2-4c3e-b7a9-2d5c1e9f0a34");
    private const string PartA = "0123456789abcdef0123456789abcdef";
    private const string PartB = "fedcba9876543210fedcba9876543210";

    private readonly List<(string StudentId, string HomeworkId, List<string> PartIds)> _promoteCalls = new();
    private readonly List<(string StudentId, string HomeworkId, List<string> Paths)> _deleteCalls = new();

    public DailyCheckInSubmissionTests(CustomWebApplicationFactory factory)
        : base(factory)
    {
        Factory.AllowedStudents = new List<StudentInfo>
        {
            new() { Id = StudentId, Name = "Student", Grade = 7, IsDefault = true },
        };
        Factory.HomeworkHandler.Requests.Clear();
        Factory.HomeworkHandler.Responder = null;
        Factory.HomeworkHandler.NextResponse = Json(HttpStatusCode.OK, "{\"success\":true}");

        Factory.MockStudentClient.Reset();
        Factory.MockStudentClient
            .Setup(client => client.PromoteHomeworkImagesAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, List<string>, CancellationToken>((student, homework, partIds, _) =>
                _promoteCalls.Add((student, homework, partIds.ToList())))
            .ReturnsAsync((string student, string homework, List<string> partIds, CancellationToken _) =>
                new HomeworkImagesResult
                {
                    Success = true,
                    ImagePaths = partIds.Select(partId => FinalPath(partId)).ToList(),
                });
        Factory.MockStudentClient
            .Setup(client => client.DeleteHomeworkImagesAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, List<string>, CancellationToken>((student, homework, paths, _) =>
                _deleteCalls.Add((student, homework, paths.ToList())))
            .Returns(Task.CompletedTask);

        Client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", GenerateJwtToken("account-daily"));
    }

    private static string FinalPath(string partId) => $"uploads/homework/{HomeworkId:D}/{StudentId}/{partId}.jpg";

    private static string StagingPath(string partId) => $"uploads/staging/{partId}/upload.jpg";

    private static HttpResponseMessage Json(HttpStatusCode status, string body)
        => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private Task<HttpResponseMessage> PostAsync(JsonObject body)
        => Client.PostAsync(
            $"/api/student/homework/{HomeworkId}/daily-submit",
            new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));

    private static JsonObject Body(string? imageField, params string[] values)
    {
        var body = new JsonObject
        {
            ["studentId"] = StudentId,
            ["subDate"] = "2026-07-01",
            ["timezoneOffsetMinutes"] = 480,
        };
        if (imageField != null)
            body[imageField] = new JsonArray(values.Select(value => JsonValue.Create(value)!).ToArray());
        return body;
    }

    private void AssertNoStorageCallAndNoHomeworkCall()
    {
        _promoteCalls.Should().BeEmpty();
        _deleteCalls.Should().BeEmpty();
        Factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task PartIds_PreflightThenPromote_ForwardsOnlyPromotedPaths()
    {
        var response = await PostAsync(Body("partIds", PartA, PartB.ToUpperInvariant(), PartA));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var requests = Factory.HomeworkHandler.Requests;
        requests.Should().HaveCount(2);
        requests[0].Method.Should().Be(HttpMethod.Get);
        requests[0].RequestUri!.AbsolutePath.Should().Be($"/api/student/homework/{HomeworkId}/calendar");
        requests[0].RequestUri!.Query.Should().Be($"?studentId={StudentId}");

        _promoteCalls.Should().ContainSingle();
        _promoteCalls[0].StudentId.Should().Be(StudentId);
        _promoteCalls[0].HomeworkId.Should().Be(HomeworkId.ToString("D"));
        _promoteCalls[0].PartIds.Should().Equal(PartA, PartB);

        requests[1].Method.Should().Be(HttpMethod.Post);
        requests[1].RequestUri!.AbsolutePath.Should().Be($"/api/student/homework/{HomeworkId}/daily-submit");
        using var forwarded = JsonDocument.Parse(await requests[1].Content!.ReadAsStringAsync());
        var root = forwarded.RootElement;
        root.GetProperty("studentId").GetString().Should().Be(StudentId);
        root.GetProperty("subDate").GetString().Should().Be("2026-07-01");
        root.GetProperty("timezoneOffsetMinutes").GetInt32().Should().Be(480);
        root.GetProperty("imagePaths").EnumerateArray().Select(item => item.GetString())
            .Should().Equal(FinalPath(PartA), FinalPath(PartB));
        root.TryGetProperty("partIds", out _).Should().BeFalse();
        _deleteCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task LegacyStagingImagePaths_AreConvertedToPartIds()
    {
        var response = await PostAsync(Body("imagePaths", StagingPath(PartA), StagingPath(PartB)));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _promoteCalls.Should().ContainSingle().Which.PartIds.Should().Equal(PartA, PartB);
        using var forwarded = JsonDocument.Parse(await Factory.HomeworkHandler.Requests[^1].Content!.ReadAsStringAsync());
        forwarded.RootElement.GetProperty("imagePaths").EnumerateArray().Select(item => item.GetString())
            .Should().Equal(FinalPath(PartA), FinalPath(PartB));
    }

    public static IEnumerable<object[]> ForgedLegacyPaths()
    {
        yield return new object[] { $"uploads/homework/{Guid.NewGuid():D}/{Guid.NewGuid():D}/{PartA}.jpg" };
        yield return new object[] { $"mistakes/{PartA}.jpg" };
        yield return new object[] { $"uploads/staging/{PartA}/upload.png" };
        yield return new object[] { $"uploads/staging/{PartA}/x/upload.jpg" };
        yield return new object[] { $"uploads/staging/../{PartA}/upload.jpg" };
        yield return new object[] { $"Uploads/staging/{PartA}/upload.jpg" };
        yield return new object[] { $"uploads/staging/{new string('z', 32)}/upload.jpg" };
        yield return new object[] { "img.jpg" };
    }

    [Theory]
    [MemberData(nameof(ForgedLegacyPaths))]
    public async Task LegacyNonStagingPath_Returns400InvalidImagePath_BeforeAnyStorageCall(string path)
    {
        var response = await PostAsync(Body("imagePaths", StagingPath(PartB), path));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_IMAGE_PATH");
        AssertNoStorageCallAndNoHomeworkCall();
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcde")]
    [InlineData("0123456789abcdef0123456789abcdef0")]
    [InlineData("0123456789abcdef0123456789abcdeg")]
    [InlineData("01234567-89ab-cdef-0123-456789abcdef")]
    [InlineData("")]
    public async Task MalformedPartId_Returns400InvalidImagePath_BeforeAnyStorageCall(string partId)
    {
        var response = await PostAsync(Body("partIds", PartA, partId));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_IMAGE_PATH");
        AssertNoStorageCallAndNoHomeworkCall();
    }

    [Fact]
    public async Task BothPartIdsAndImagePaths_Returns400InvalidRequest()
    {
        var body = Body("partIds", PartA);
        body["imagePaths"] = new JsonArray(StagingPath(PartB));

        var response = await PostAsync(body);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        AssertNoStorageCallAndNoHomeworkCall();
    }

    [Fact]
    public async Task NoImages_Returns400InvalidImageCount()
    {
        (await PostAsync(Body(null))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var response = await PostAsync(Body("partIds"));

        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_IMAGE_COUNT");
        AssertNoStorageCallAndNoHomeworkCall();
    }

    [Fact]
    public async Task TenDistinctPartIds_Returns400InvalidImageCount()
    {
        var partIds = Enumerable.Range(0, 10).Select(index => Guid.NewGuid().ToString("N")).ToArray();

        var response = await PostAsync(Body("partIds", partIds));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_IMAGE_COUNT");
        AssertNoStorageCallAndNoHomeworkCall();
    }

    [Fact]
    public async Task UnauthorizedStudent_Returns403_BeforeAnyStorageCall()
    {
        var body = Body("partIds", PartA);
        body["studentId"] = "another-student";

        var response = await PostAsync(body);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        AssertNoStorageCallAndNoHomeworkCall();
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "HOMEWORK_NOT_FOUND")]
    [InlineData(HttpStatusCode.BadRequest, "HOMEWORK_NOT_PERIODIC")]
    [InlineData(HttpStatusCode.Forbidden, "HOMEWORK_NOT_OWNER")]
    [InlineData(HttpStatusCode.InternalServerError, "HOMEWORK_INTERNAL")]
    public async Task PreflightFailure_ReturnsHomeworkResponse_WithoutPromotion(HttpStatusCode status, string errorCode)
    {
        Factory.HomeworkHandler.NextResponse = Json(status, $"{{\"success\":false,\"errorCode\":\"{errorCode}\"}}");

        var response = await PostAsync(Body("partIds", PartA));

        response.StatusCode.Should().Be(status);
        (await response.Content.ReadAsStringAsync()).Should().Contain(errorCode);
        Factory.HomeworkHandler.Requests.Should().ContainSingle().Which.Method.Should().Be(HttpMethod.Get);
        _promoteCalls.Should().BeEmpty();
        _deleteCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task PromotionFailure_Returns400_AndDoesNotCallHomeworkSubmit()
    {
        Factory.MockStudentClient
            .Setup(client => client.PromoteHomeworkImagesAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeworkImagesResult { Success = false, ErrorMessage = "expired" });

        var response = await PostAsync(Body("partIds", PartA));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_IMAGE_PROMOTION_FAILED");
        Factory.HomeworkHandler.Requests.Should().ContainSingle().Which.Method.Should().Be(HttpMethod.Get);
        _deleteCalls.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "HOMEWORK_NOT_TODAY")]
    [InlineData(HttpStatusCode.BadRequest, "HOMEWORK_INVALID_IMAGE_PATH")]
    [InlineData(HttpStatusCode.InternalServerError, "HOMEWORK_INTERNAL")]
    public async Task HomeworkFailureResponse_DeletesExactlyThePromotedPaths(HttpStatusCode status, string errorCode)
    {
        Factory.HomeworkHandler.Responder = request => request.Method == HttpMethod.Post
            ? Json(status, $"{{\"success\":false,\"errorCode\":\"{errorCode}\"}}")
            : null;

        var response = await PostAsync(Body("partIds", PartA, PartB));

        response.StatusCode.Should().Be(status);
        (await response.Content.ReadAsStringAsync()).Should().Contain(errorCode);
        _deleteCalls.Should().ContainSingle();
        _deleteCalls[0].StudentId.Should().Be(StudentId);
        _deleteCalls[0].HomeworkId.Should().Be(HomeworkId.ToString("D"));
        _deleteCalls[0].Paths.Should().Equal(FinalPath(PartA), FinalPath(PartB));
    }

    [Fact]
    public async Task HomeworkTransportFailure_DoesNotDeletePromotedImages()
    {
        Factory.HomeworkHandler.Responder = request =>
        {
            if (request.Method == HttpMethod.Post)
                throw new HttpRequestException("Homework unreachable");
            return null;
        };

        HttpResponseMessage? response = null;
        Exception? thrown = null;
        try
        {
            response = await PostAsync(Body("partIds", PartA));
        }
        catch (Exception exception)
        {
            thrown = exception;
        }

        // The outcome is unknown: the error propagates (500 or a test-server exception), nothing is deleted.
        if (response != null)
            response.IsSuccessStatusCode.Should().BeFalse();
        else
            thrown.Should().NotBeNull();
        _promoteCalls.Should().ContainSingle();
        Factory.HomeworkHandler.Requests.Should().HaveCount(2);
        _deleteCalls.Should().BeEmpty();
    }
}
