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
    private static readonly JsonObject Fixtures = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
        "Fixtures/mistake-http-v1-consumer.json")))!.AsObject();

    // Indices 9-11 were the update, submit-upload and complete-review calls that no caller was left with
    // after the Mistake move (ADR-0031); indices 2-4 were the by-upload read, review and manual-add calls of
    // the retired staff review flow; indices 6-8 were the legacy reanalyze calls, whose Emenda endpoints
    // Emenda #23 removed. Their numbers stay unused so the remaining indices are stable.
    public static IEnumerable<object[]> Methods => new[] { 0, 1, 5, 12 }.Select(index => new object[] { index });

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
        // Missing delete failure must preserve inner false.
        if (index == 5) (await client.DeleteMistakeItemAsync(Id)).Success.Should().BeFalse();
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
    public async Task UnknownNumericEnumsAreNotDefaultedOrReportedAsSuccessAsync(int index, string field)
    {
        var data = Fixture(index);
        data[field] = 999;
        using var http = new HttpClient(new WireHandler(index, Envelope(data))) { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        Func<Task> action = () => Call(new MistakeHttpClient(http, NullLogger<MistakeHttpClient>.Instance), index);
        (await action.Should().ThrowAsync<JsonException>()).WithMessage("*Unknown contract enum*");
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExamFilterRequiresMatchingProviderAcknowledgement(bool supported)
    {
        var exam = Guid.NewGuid();
        var page = Fixture(0);
        if (supported) page["examId"] = exam.ToString("D");
        using var http = new HttpClient(new WireHandler(0, Envelope(page), expectedExam: exam))
            { BaseAddress = new Uri("https://mistake.fixture.invalid") };
        var client = new MistakeHttpClient(http, NullLogger<MistakeHttpClient>.Instance);
        var read = () => client.GetMistakeItemListAsync("student /?", 1, 7, MistakeReviewStatus.Confirmed, 2, 20, default, exam);
        if (supported) (await read()).ExamId.Should().Be(exam);
        else (await Assert.ThrowsAsync<MistakeFailureException>(read)).Kind.Should().Be("exam_filter_unsupported");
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
    internal static JsonObject Fixture(int index) => Fixtures[new[] { "page", "item", null, null, null, "delete", null, null, null, null, null, null, "presigned" }[index]!]!.DeepClone().AsObject();
    internal static Task Call(MistakeHttpClient client, int index, CancellationToken ct = default) => index switch
    {
        0 => client.GetMistakeItemListAsync("student /?", 1, 7, MistakeReviewStatus.Confirmed, 2, 20, ct),
        1 => client.GetMistakeItemAsync(Id, ct),
        5 => client.DeleteMistakeItemAsync(Id, ct),
        12 => client.GetPresignedUrlAsync("mistakes/synthetic.png", 3600, null, ct),
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    private sealed class WireHandler(int index, string json, int status = 200, string mediaType = "application/json", Guid? expectedExam = null) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Calls++;
            string?[] expected = ["GET /api/mistakes", "GET /api/mistakes/" + Id, null, null, null, "DELETE /api/mistakes/" + Id, null, null, null, null, null, null, "POST /api/mistakes/presigned-url"];
            (request.Method + " " + request.RequestUri!.AbsolutePath).Should().Be(expected[index]);
            if (index == 0) request.RequestUri.Query.Should().Be("?page=2&size=20&subject=1&grade=7&reviewStatus=2&studentId=student%20%2F%3F" + (expectedExam is Guid exam ? $"&examId={exam:D}" : ""));
            if (request.Method == HttpMethod.Delete)
                (await request.Content!.ReadAsByteArrayAsync(ct)).Should().BeEmpty();
            else if (request.Content != null)
            {
                using var body = JsonDocument.Parse(await request.Content.ReadAsStringAsync(ct));
                MistakeHttpContract.ValidateRequest(request.Method.Method, request.RequestUri.AbsolutePath, body.RootElement);
                body.RootElement.TryGetProperty("rootCause", out _).Should().BeFalse();
            }
            return new HttpResponseMessage((HttpStatusCode)status) { RequestMessage = request, Content = new StringContent(json, Encoding.UTF8, mediaType) };
        }
    }
}
