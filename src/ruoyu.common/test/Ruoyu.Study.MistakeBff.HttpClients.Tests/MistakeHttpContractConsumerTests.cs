using Ruoyu.Study.Mistake.HttpContracts;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ruoyu.Study.MistakeBff.HttpClients.Tests;

public sealed class MistakeHttpContractConsumerTests
{
    private const string Id = "10000000-0000-0000-0000-000000000001";
    private const string Job = "20000000-0000-0000-0000-000000000001";
    private static readonly JsonObject Fixtures = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
        "Fixtures/mistake-http-v1-consumer.json")))!.AsObject();

    public static IEnumerable<object[]> Methods => Enumerable.Range(0, 14).Select(index => new object[] { index });

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task EveryConcreteMethodSerializesAndConsumesTheSamePinnedContractAsync(int index)
    {
        var data = Fixture(index);
        data["futureOptionalField"] = "ignored";
        using var handler = new WireHandler(index, Envelope(data));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        var client = new MistakeHttpClient(http, NullLogger<MistakeHttpClient>.Instance);
        await Call(client, index);
        handler.Calls.Should().Be(1);
        // Missing delete and legacy complete-review failure must preserve inner false.
        if (index == 6) (await client.DeleteMistakeItemAsync(Id)).Success.Should().BeFalse();
        if (index == 12) (await client.CompleteUploadReviewAsync("source /?", "actor")).Success.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task EveryConcreteMethodRejectsMissingAndWrongTypedSuccessDataAsync(int index)
    {
        foreach (var malformed in new[] { "{}", "{\"success\":\"true\",\"data\":{}}", "{\"success\":true,\"data\":null}" })
        {
            using var http = new HttpClient(new WireHandler(index, malformed)) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
            var client = new MistakeHttpClient(http, NullLogger<MistakeHttpClient>.Instance);
            Func<Task> action = () => Call(client, index);
            await action.Should().ThrowAsync<JsonException>();
        }
        var data = Fixture(index);
        data.Remove(data.First().Key);
        using var missing = new HttpClient(new WireHandler(index, Envelope(data))) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        Func<Task> required = () => Call(new MistakeHttpClient(missing, NullLogger<MistakeHttpClient>.Instance), index);
        await required.Should().ThrowAsync<JsonException>();
    }

    [Theory]
    [InlineData(1, "reviewStatus")]
    [InlineData(8, "status")]
    public async Task UnknownNumericEnumsAreNotDefaultedOrReportedAsSuccessAsync(int index, string field)
    {
        var data = Fixture(index);
        if (index == 8) data["jobs"]![0]![field] = 999;
        else data[field] = 999;
        using var http = new HttpClient(new WireHandler(index, Envelope(data))) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        Func<Task> action = () => Call(new MistakeHttpClient(http, NullLogger<MistakeHttpClient>.Instance), index);
        (await action.Should().ThrowAsync<JsonException>()).WithMessage("*Unknown contract enum*");
    }

    [Theory]
    [InlineData(false,"Capturing")]
    [InlineData(false,"Sending")]
    [InlineData(true,"Completed")]
    public async Task ActualReviewParserRetainsManagedPendingAndDurableCompletionMetadataAsync(bool completed,string state)
    {
        var data = Fixture(4);
        data["success"] = completed;
        data["errorMessage"] = completed ? "" : "退回处理中，请稍后重试";
        data["operationId"] = "mistake-return:" + Id;
        data["returnState"] = state;
        data["confirmedRecordId"] = completed ? Id : null;
        data["errorKind"] = completed ? "" : "return_pending";
        using var http = new HttpClient(new WireHandler(4, Envelope(data), completed ? 200 : 202)) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        var result = await new MistakeHttpClient(http, NullLogger<MistakeHttpClient>.Instance)
            .ReviewMistakeItemAsync(Id, MistakeReviewStatus.Rejected, "actor", null, 0, 0, "reason");
        result.Success.Should().Be(completed);
        result.OperationId.Should().Be("mistake-return:" + Id);
        result.ReturnState.Should().Be(state);
        result.ErrorMessage.Should().Be(completed ? "" : "退回处理中，请稍后重试");
    }

    [Fact]
    public async Task PendingStatusWithInnerSuccessTrueIsRejectedAsync()
    {
        using var http = new HttpClient(new WireHandler(4, Envelope(Fixture(4)), 202)) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        Func<Task> action = () => Call(new MistakeHttpClient(http, NullLogger<MistakeHttpClient>.Instance), 4);
        await action.Should().ThrowAsync<JsonException>();
    }

    [Fact]
    public async Task ActualManualRequestMayOmitNullCropWhileResponseKeepsNullableCropFieldAsync()
    {
        using var http = new HttpClient(new WireHandler(5, Envelope(Fixture(5)))) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        var client = new MistakeHttpClient(http, NullLogger<MistakeHttpClient>.Instance);
        var result = await client.AddMistakeItemAsync("student", 1, 7, "source /?", null,
            new[] { new MistakeSourceRegionDto { SourceImagePath = "uploads/synthetic.png", BoundingBox = null } });
        result.Id.Should().Be(Id);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task CancelAndNonJsonResponsesCannotBecomeSuccessfulDtoDefaultsAsync(int index)
    {
        using var malformed = new HttpClient(new WireHandler(index, "upstream failure", 500)) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        Func<Task> nonJson = () => Call(new MistakeHttpClient(malformed, NullLogger<MistakeHttpClient>.Instance), index);
        await nonJson.Should().ThrowAsync<JsonException>();
        using var canceled = new HttpClient(new WireHandler(index, Envelope(Fixture(index)))) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        Func<Task> cancellation = () => Call(new MistakeHttpClient(canceled, NullLogger<MistakeHttpClient>.Instance), index, new CancellationToken(true));
        await cancellation.Should().ThrowAsync<OperationCanceledException>();
    }

    private static string Envelope(JsonObject data) => new JsonObject { ["success"] = true, ["data"] = data }.ToJsonString();

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task EmptyDefaultErrorsAndSuccessfulWrongMediaTypesCannotMasqueradeAsAContractAsync(int index)
    {
        using var empty = new HttpClient(new WireHandler(index, "", 500)) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        Func<Task> noBody = () => Call(new MistakeHttpClient(empty, NullLogger<MistakeHttpClient>.Instance), index);
        await noBody.Should().ThrowAsync<JsonException>();
        using var wrong = new HttpClient(new WireHandler(index, Envelope(Fixture(index)), mediaType: "text/plain")) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        Func<Task> media = () => Call(new MistakeHttpClient(wrong, NullLogger<MistakeHttpClient>.Instance), index);
        (await media.Should().ThrowAsync<JsonException>()).WithMessage("*JSON content type*");
    }
    internal static JsonObject Fixture(int index) => Fixtures[new[] { "page", "item", "byUpload", "pending", "review", "item", "delete", "reanalyze", "jobs", "jobs", "item", "upload", "complete", "presigned" }[index]]!.DeepClone().AsObject();
    internal static Task Call(MistakeHttpClient client, int index, CancellationToken ct = default) => index switch
    {
        0 => client.GetMistakeItemListAsync("student /?", 1, 7, MistakeReviewStatus.Confirmed, 2, 20, ct),
        1 => client.GetMistakeItemAsync(Id, ct),
        2 => client.GetMistakeItemsByUploadAsync("source /?", ct),
        3 => client.GetPendingReviewUploadsAsync(2, 20, new[] { 1, 2 }, ct),
        4 => client.ReviewMistakeItemAsync(Id, MistakeReviewStatus.Rejected, "actor", null, 0, 0, "reason", ct),
        5 => client.AddMistakeItemAsync("student", 1, 7, "source /?", null, new[] { new MistakeSourceRegionDto { SourceImagePath = "uploads/synthetic.png", BoundingBox = new() { X1 = 0, Y1 = 0, X2 = 10, Y2 = 10 } } }, ct),
        6 => client.DeleteMistakeItemAsync(Id, ct),
        7 => client.ReanalyzeMistakeItemAsync(Id, "actor", "student", null, ct),
        8 => client.GetReanalyzeJobsAsync("actor", new[] { Job }, ct),
        9 => client.GetActiveReanalyzeJobsAsync("actor", ct),
        10 => client.UpdateMistakeItemAsync(Id, "student", 1, 7, null, ct),
        11 => client.SubmitMistakeUploadAsync("student", 1, 7, new[] { "uploads/synthetic.png" }, null, "source /?", ct),
        12 => client.CompleteUploadReviewAsync("source /?", "actor", ct),
        13 => client.GetPresignedUrlAsync("mistakes/synthetic.png", 3600, null, ct),
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    private sealed class WireHandler(int index, string json, int status = 200, string mediaType = "application/json") : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Calls++;
            var expected = new[] { "GET /api/mistakes", "GET /api/mistakes/" + Id, "GET /api/mistakes/by-upload/source%20%2F%3F", "GET /api/mistakes/pending-reviews", "POST /api/mistakes/" + Id + "/review", "POST /api/mistakes", "DELETE /api/mistakes/" + Id, "POST /api/mistakes/" + Id + "/reanalyze", "POST /api/mistakes/reanalyze/jobs", "GET /api/mistakes/reanalyze/active", "PUT /api/mistakes/" + Id, "POST /api/mistakes/upload", "POST /api/mistakes/complete-review", "POST /api/mistakes/presigned-url" };
            (request.Method + " " + request.RequestUri!.AbsolutePath).Should().Be(expected[index]);
            if (index == 0) request.RequestUri.Query.Should().Be("?page=2&size=20&subject=1&grade=7&reviewStatus=2&studentId=student%20%2F%3F");
            if (index == 3) request.RequestUri.Query.Should().Be("?page=2&size=20&subjects=1%2C2");
            if (index == 9) request.RequestUri.Query.Should().Be("?reviewerId=actor");
            if (request.Method == HttpMethod.Delete)
                (await request.Content!.ReadAsByteArrayAsync(ct)).Should().BeEmpty();
            else if (request.Content != null)
            {
                using var body = JsonDocument.Parse(await request.Content.ReadAsStringAsync(ct));
                MistakeHttpContract.ValidateRequest(request.Method.Method, request.RequestUri.AbsolutePath, body.RootElement);
                if (index == 4) body.RootElement.GetProperty("reviewStatus").GetInt32().Should().Be(3);
                if (index == 8) body.RootElement.GetProperty("jobIds")[0].GetString().Should().Be(Job);
                if (index is 5 or 11 or 12) body.RootElement.GetProperty("sourceUploadId").GetString().Should().Be("source /?");
                if (index == 11)
                {
                    body.RootElement.GetProperty("imagePaths")[0].GetString().Should().Be("uploads/synthetic.png");
                    body.RootElement.TryGetProperty("sourceRegions", out _).Should().BeFalse();
                }
                body.RootElement.TryGetProperty("rootCause", out _).Should().BeFalse();
            }
            return new HttpResponseMessage((HttpStatusCode)status) { RequestMessage = request, Content = new StringContent(json, Encoding.UTF8, mediaType) };
        }
    }
}
