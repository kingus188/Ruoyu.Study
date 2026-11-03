using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;
using static Ruoyu.Study.Student.Service.VocabularyCatalogErrorCodes;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// Lexarbor learning-question clients and adapter over fake HTTP (IKS4TY): the exact outgoing target and
/// mode for the catalog and submission routes, decoding of every current union shape, strict business-code
/// handling shared by both routes, contract validation of new responses, and failure/cancellation mapping
/// without leaking response bodies. Also the IKKT3Y ordering of the scope entry reader.
/// </summary>
public sealed class LexarborQuestionClientTests
{
    private const string BaseUrl = "http://lexarbor-test";
    private const string Secret = "secret-diagnostic-payload";

    public enum Route { Catalog, Submission }

    private static string Envelope(object data) => JsonSerializer.Serialize(new { success = true, data });

    private static string Failure(string code) => JsonSerializer.Serialize(new { success = false, code, message = Secret });

    private static object Choice(string type = "EnglishToChinese", string prompt = "Explode") => new
    {
        type,
        prompt,
        options = new object[]
        {
            new { text = "河流", isCorrect = false },
            new { text = "爆炸", isCorrect = true },
            new { text = "云", isCorrect = false },
            new { text = "石头", isCorrect = false },
        },
    };

    private static object Fill() => new
    {
        type = "FillLetters",
        prompt = "爆炸",
        pattern = new[] { "E", null, "p", null, "o", null, "e" },
        answerWord = "Explode",
    };

    private static VocabQuestionSpec Spec(Route route, VocabGenerationMode mode, string? unitId = null) => route == Route.Catalog
        ? new VocabQuestionSpec("word-1", "book-1", "meaning-1", unitId, mode)
        : new VocabQuestionSpec("submission-1", VocabNotebook.SubmissionBookId, "submission-1", null, mode);

    private static async Task<VocabGeneratedQuestion?> RunAsync(Route route, VocabGenerationMode mode, Lexarbor handler,
        string? unitId = null, CancellationToken cancellationToken = default)
    {
        await using var keys = await IntegrationKeys.CreateAsync();
        var generator = new LexarborQuestionGenerator(
            new LexarborClient(new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromMilliseconds(500) },
                Options.Create(new LexarborOptions { BaseUrl = BaseUrl })),
            new LexarborIntegrationClient(handler, keys.Options));
        return await generator.CreateAsync(Spec(route, mode, unitId), cancellationToken);
    }

    [Theory]
    [InlineData(VocabGenerationMode.New, null)]
    [InlineData(VocabGenerationMode.New, "unit-1")]
    [InlineData(VocabGenerationMode.Review, null)]
    public async Task CatalogRequestCarriesOnlyTheExactTargetAndMode(VocabGenerationMode mode, string? unitId)
    {
        var handler = new Lexarbor(HttpStatusCode.OK, Envelope(Choice()));

        await RunAsync(Route.Catalog, mode, handler, unitId);

        var request = Assert.Single(handler.Requests);
        Assert.Equal($"{BaseUrl}/api/vocabulary/learning-question", request.Uri);
        Assert.Equal("POST", request.Method);
        Assert.Null(request.Authorization);
        using var body = JsonDocument.Parse(request.Body!);
        var root = body.RootElement;
        Assert.Equal(["bookId", "meaningId", "mode", "sameEntryKind", "unitId", "wordId"], root.EnumerateObject().Select(x => x.Name).Order());
        Assert.Equal(mode == VocabGenerationMode.New ? "new" : "review", root.GetProperty("mode").GetString());
        Assert.Equal("word-1", root.GetProperty("wordId").GetString());
        Assert.Equal("book-1", root.GetProperty("bookId").GetString());
        Assert.Equal("meaning-1", root.GetProperty("meaningId").GetString());
        Assert.Equal(unitId, root.GetProperty("unitId").GetString());
        Assert.True(root.GetProperty("sameEntryKind").GetBoolean());
    }

    [Theory]
    [InlineData(VocabGenerationMode.New)]
    [InlineData(VocabGenerationMode.Review)]
    public async Task SubmissionRequestCarriesOnlyTheMode(VocabGenerationMode mode)
    {
        var handler = new Lexarbor(HttpStatusCode.OK, Envelope(Choice()));

        await RunAsync(Route.Submission, mode, handler);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://lexarbor.test/integration/meaning-submissions/submission-1/learning-question", request.Uri);
        Assert.Equal("POST", request.Method);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal(["mode"], body.RootElement.EnumerateObject().Select(x => x.Name));
        Assert.Equal(mode == VocabGenerationMode.New ? "new" : "review", body.RootElement.GetProperty("mode").GetString());
    }

    [Theory]
    [InlineData(Route.Catalog, VocabGenerationMode.New, "EnglishToChinese")]
    [InlineData(Route.Catalog, VocabGenerationMode.Review, "EnglishToChinese")]
    [InlineData(Route.Catalog, VocabGenerationMode.Review, "ChineseToEnglish")]
    [InlineData(Route.Catalog, VocabGenerationMode.Review, "FillLetters")]
    [InlineData(Route.Submission, VocabGenerationMode.New, "EnglishToChinese")]
    [InlineData(Route.Submission, VocabGenerationMode.Review, "EnglishToChinese")]
    [InlineData(Route.Submission, VocabGenerationMode.Review, "ChineseToEnglish")]
    [InlineData(Route.Submission, VocabGenerationMode.Review, "FillLetters")]
    public async Task EverySupportedTypeIsDecodedAsReceived(Route route, VocabGenerationMode mode, string type)
    {
        var data = type == "FillLetters" ? Fill() : Choice(type, type == "EnglishToChinese" ? "Explode" : "爆炸");
        var question = await RunAsync(route, mode, new Lexarbor(HttpStatusCode.OK, Envelope(data)));

        Assert.NotNull(question);
        Assert.Equal(Enum.Parse<VocabQuestionDirection>(type), question.Direction);
        if (type == "FillLetters")
        {
            Assert.Equal("爆炸", question.Prompt);
            Assert.Empty(question.Options);
            Assert.Equal(["E", null, "p", null, "o", null, "e"], question.Pattern!);
            Assert.Equal("Explode", question.AnswerWord);
            return;
        }
        Assert.Null(question.Pattern);
        Assert.Null(question.AnswerWord);
        Assert.Equal(["河流", "爆炸", "云", "石头"], question.Options.Select(option => option.Text));
        Assert.Equal([false, true, false, false], question.Options.Select(option => option.IsCorrect));
    }

    [Theory]
    [InlineData(Route.Catalog)]
    [InlineData(Route.Submission)]
    public async Task UnicodeScalarPatternIsKeptExactly(Route route)
    {
        var data = new { type = "FillLetters", prompt = "测试", pattern = new[] { "𐐀", null, "-", "É", null }, answerWord = "𐐀𐐁-Éa" };

        var question = await RunAsync(route, VocabGenerationMode.Review, new Lexarbor(HttpStatusCode.OK, Envelope(data)));

        Assert.Equal(["𐐀", null, "-", "É", null], question!.Pattern!);
        Assert.Equal("𐐀𐐁-Éa", question.AnswerWord);
    }

    [Theory]
    [InlineData(Route.Catalog, 404, "QUESTION_TARGET_NOT_FOUND")]
    [InlineData(Route.Catalog, 422, "QUESTION_SOURCE_UNAVAILABLE")]
    [InlineData(Route.Catalog, 422, "QUESTION_UNAVAILABLE")]
    [InlineData(Route.Submission, 404, "QUESTION_TARGET_NOT_FOUND")]
    [InlineData(Route.Submission, 422, "QUESTION_SOURCE_UNAVAILABLE")]
    [InlineData(Route.Submission, 422, "QUESTION_UNAVAILABLE")]
    public async Task OnlyExplicitBusinessUnavailabilityReturnsNull(Route route, int status, string code)
    {
        var handler = new Lexarbor((HttpStatusCode)status, Failure(code));

        Assert.Null(await RunAsync(route, VocabGenerationMode.Review, handler));
        Assert.Single(handler.Requests);
    }

    public static TheoryData<Route, int, string> NonBusinessFailures()
    {
        var data = new TheoryData<Route, int, string>();
        string[] failures =
        [
            "404|{}",
            "404|not json " + Secret,
            "404|{\"type\":\"https://tools.ietf.org/html/rfc9110#section-15.5.5\",\"title\":\"Not Found\",\"status\":404}",
            "404|{\"success\":false}",
            "404|{\"success\":false,\"code\":\"QUESTION_UNAVAILABLE\"}",
            "404|{\"success\":false,\"code\":\"QUESTION_SOURCE_UNAVAILABLE\"}",
            "404|{\"success\":false,\"code\":\"SOMETHING_ELSE\"}",
            "404|{\"success\":true,\"code\":\"QUESTION_TARGET_NOT_FOUND\"}",
            "404|{\"code\":\"QUESTION_TARGET_NOT_FOUND\"}",
            "404|{\"success\":false,\"code\":null}",
            "422|{}",
            "422|{\"success\":false,\"code\":\"QUESTION_TARGET_NOT_FOUND\"}",
            "422|{\"success\":false,\"code\":\"QUESTION_CANDIDATES_INSUFFICIENT\"}",
            "422|{\"success\":false,\"message\":\"too few candidates\"}",
            "400|{\"success\":false,\"code\":\"QUESTION_INVALID_REQUEST\"}",
            "401|{}",
            "403|{}",
            "429|{\"title\":\"Too Many Requests\"}",
            "500|{\"" + Secret + "\":1}",
            "502|{}",
            "503|{\"success\":false,\"code\":\"QUESTION_SERVICE_UNAVAILABLE\"}",
            "200|{\"success\":false,\"code\":\"QUESTION_TARGET_NOT_FOUND\"}",
            "200|{\"success\":true}",
            "200|{\"success\":true,\"data\":null}",
            "200|{\"success\":\"true\",\"data\":{}}",
            "200|not json " + Secret,
            "204|",
        ];
        foreach (var route in new[] { Route.Catalog, Route.Submission })
            foreach (var failure in failures)
            {
                var parts = failure.Split('|', 2);
                data.Add(route, int.Parse(parts[0]), parts[1]);
            }
        return data;
    }

    [Theory]
    [MemberData(nameof(NonBusinessFailures))]
    public async Task EveryOtherStatusOrCodeIsCatalogUnavailableWithoutLeakingTheBody(Route route, int status, string body)
    {
        var handler = new Lexarbor((HttpStatusCode)status, body);

        var error = await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => RunAsync(route, VocabGenerationMode.Review, handler));

        Assert.DoesNotContain(Secret, error.Message, StringComparison.Ordinal);
        Assert.Single(handler.Requests);
    }

    public static TheoryData<Route, VocabGenerationMode, string> InvalidData()
    {
        var data = new TheoryData<Route, VocabGenerationMode, string>();
        const string options = "[{\"text\":\"a\",\"isCorrect\":true},{\"text\":\"b\",\"isCorrect\":false},{\"text\":\"c\",\"isCorrect\":false},{\"text\":\"d\",\"isCorrect\":false}]";
        (VocabGenerationMode Mode, string Data)[] cases =
        [
            // Unknown or missing type, and the legacy single-question shape.
            (VocabGenerationMode.Review, "{\"type\":\"Spelling\",\"prompt\":\"p\",\"options\":" + options + "}"),
            (VocabGenerationMode.Review, "{\"prompt\":\"p\",\"options\":" + options + "}"),
            (VocabGenerationMode.Review, "{\"type\":1,\"prompt\":\"p\",\"options\":" + options + "}"),
            (VocabGenerationMode.New, "{\"word\":\"apple\",\"wordId\":\"w\",\"meaningId\":\"m\",\"chineseToEnglish\":false,\"options\":[{\"meaning\":\"a\",\"isCorrect\":true,\"wordId\":\"w\"},{\"meaning\":\"b\",\"isCorrect\":false,\"wordId\":\"x\"},{\"meaning\":\"c\",\"isCorrect\":false,\"wordId\":\"y\"},{\"meaning\":\"d\",\"isCorrect\":false,\"wordId\":\"z\"}]}"),
            // New mode accepts only EnglishToChinese.
            (VocabGenerationMode.New, "{\"type\":\"ChineseToEnglish\",\"prompt\":\"p\",\"options\":" + options + "}"),
            (VocabGenerationMode.New, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"a\",null,\"c\"],\"answerWord\":\"abc\"}"),
            // Prompt.
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"prompt\":\" \",\"options\":" + options + "}"),
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"options\":" + options + "}"),
            // Choice options.
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":true},{\"text\":\"b\",\"isCorrect\":false},{\"text\":\"c\",\"isCorrect\":false}]}"),
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":true},{\"text\":\"b\",\"isCorrect\":false},{\"text\":\"c\",\"isCorrect\":false},{\"text\":\"d\",\"isCorrect\":false},{\"text\":\"e\",\"isCorrect\":false}]}"),
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":true},{\"text\":\"a\",\"isCorrect\":false},{\"text\":\"c\",\"isCorrect\":false},{\"text\":\"d\",\"isCorrect\":false}]}"),
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":true},{\"text\":\" \",\"isCorrect\":false},{\"text\":\"c\",\"isCorrect\":false},{\"text\":\"d\",\"isCorrect\":false}]}"),
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":true},{\"text\":\"b\"},{\"text\":\"c\",\"isCorrect\":false},{\"text\":\"d\",\"isCorrect\":false}]}"),
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":\"true\"},{\"text\":\"b\",\"isCorrect\":false},{\"text\":\"c\",\"isCorrect\":false},{\"text\":\"d\",\"isCorrect\":false}]}"),
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":true},{\"text\":\"b\",\"isCorrect\":null},{\"text\":\"c\",\"isCorrect\":false},{\"text\":\"d\",\"isCorrect\":false}]}"),
            (VocabGenerationMode.Review, "{\"type\":\"ChineseToEnglish\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":false},{\"text\":\"b\",\"isCorrect\":false},{\"text\":\"c\",\"isCorrect\":false},{\"text\":\"d\",\"isCorrect\":false}]}"),
            (VocabGenerationMode.Review, "{\"type\":\"ChineseToEnglish\",\"prompt\":\"p\",\"options\":[{\"text\":\"a\",\"isCorrect\":true},{\"text\":\"b\",\"isCorrect\":true},{\"text\":\"c\",\"isCorrect\":false},{\"text\":\"d\",\"isCorrect\":false}]}"),
            // Exactly one union shape.
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"prompt\":\"p\",\"options\":" + options + ",\"pattern\":[null]}"),
            (VocabGenerationMode.Review, "{\"type\":\"EnglishToChinese\",\"prompt\":\"p\",\"options\":" + options + ",\"answerWord\":\"a\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"a\",null,\"c\"],\"answerWord\":\"abc\",\"options\":[]}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"answerWord\":\"abc\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"a\",null,\"c\"]}"),
            // FillLetters pattern and answer.
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"a\",\"b\",\"c\"],\"answerWord\":\"abc\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[],\"answerWord\":\"\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"a\",null],\"answerWord\":\"abc\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"a\",null,\"c\",null],\"answerWord\":\"abc\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"𐐀\",null,null,\"c\"],\"answerWord\":\"𐐀bc\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"x\",null,\"c\"],\"answerWord\":\"abc\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"A\",null,\"c\"],\"answerWord\":\"abc\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"ab\",null,\"c\"],\"answerWord\":\"abc\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"a\",null,1],\"answerWord\":\"ab1\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"a\",null,\"-\",null],\"answerWord\":\"ab--\"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":[\"a\",null,null],\"answerWord\":\"ab \"}"),
            (VocabGenerationMode.Review, "{\"type\":\"FillLetters\",\"prompt\":\"p\",\"pattern\":\"a_c\",\"answerWord\":\"abc\"}"),
            // Data must be one object.
            (VocabGenerationMode.Review, "[]"),
        ];
        foreach (var route in new[] { Route.Catalog, Route.Submission })
            foreach (var (mode, json) in cases)
                data.Add(route, mode, json);
        return data;
    }

    [Theory]
    [MemberData(nameof(InvalidData))]
    public async Task ResponsesBreakingTheContractAreCatalogUnavailable(Route route, VocabGenerationMode mode, string dataJson)
    {
        var handler = new Lexarbor(HttpStatusCode.OK, "{\"success\":true,\"data\":" + dataJson + "}");

        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => RunAsync(route, mode, handler));
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(Route.Catalog, "timeout")]
    [InlineData(Route.Catalog, "network")]
    [InlineData(Route.Submission, "timeout")]
    [InlineData(Route.Submission, "network")]
    public async Task TransportFailuresAreCatalogUnavailable(Route route, string outcome)
    {
        var handler = new Lexarbor(HttpStatusCode.OK, Envelope(Choice()))
        {
            Delay = outcome == "timeout" ? TimeSpan.FromSeconds(5) : null,
            FailWith = outcome == "network" ? new HttpRequestException(Secret) : null,
        };

        var error = await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => RunAsync(route, VocabGenerationMode.Review, handler));
        Assert.DoesNotContain(Secret, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Route.Catalog)]
    [InlineData(Route.Submission)]
    public async Task CancellationPropagates(Route route)
    {
        var handler = new Lexarbor(HttpStatusCode.OK, Envelope(Choice())) { Delay = TimeSpan.FromSeconds(5) };
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => RunAsync(route, VocabGenerationMode.Review, handler, cancellationToken: cancellation.Token));
    }

    [Fact]
    public async Task UnconfiguredCatalogIsUnavailableWithoutACall()
    {
        var handler = new Lexarbor(HttpStatusCode.OK, Envelope(Choice()));
        var generator = new LexarborQuestionGenerator(new LexarborClient(new HttpClient(handler), Options.Create(new LexarborOptions { BaseUrl = "" })));

        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => generator.CreateAsync(Spec(Route.Catalog, VocabGenerationMode.New)));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task SubmissionWithoutEnabledIntegrationIsUnavailableWithoutACall()
    {
        var handler = new Lexarbor(HttpStatusCode.OK, Envelope(Choice()));
        var catalog = new LexarborClient(new HttpClient(handler), Options.Create(new LexarborOptions { BaseUrl = BaseUrl }));

        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() =>
            new LexarborQuestionGenerator(catalog).CreateAsync(Spec(Route.Submission, VocabGenerationMode.Review)));
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() =>
            new LexarborQuestionGenerator(catalog, new LexarborIntegrationClient(handler, new LexarborIntegrationOptions()))
                .CreateAsync(Spec(Route.Submission, VocabGenerationMode.Review)));
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task SignedSubmissionRequestRejectedByLexarborIsUnavailable(HttpStatusCode status)
    {
        await using var keys = await IntegrationKeys.CreateAsync();
        var lexarbor = new Lexarbor(status, "{}");
        var factory = new SigningFactory(new LexarborServiceTokenHandler(keys.Options) { InnerHandler = lexarbor });
        var generator = new LexarborQuestionGenerator(
            new LexarborClient(new HttpClient(lexarbor), Options.Create(new LexarborOptions { BaseUrl = BaseUrl })),
            new LexarborIntegrationClient(factory, keys.Options));

        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => generator.CreateAsync(Spec(Route.Submission, VocabGenerationMode.Review)));
        Assert.StartsWith("Bearer ", Assert.Single(lexarbor.Requests).Authorization, StringComparison.Ordinal);
    }

    internal sealed record RecordedRequest(string Uri, string Method, string? Body, string? Authorization);

    internal sealed class Lexarbor(HttpStatusCode status, string body) : HttpMessageHandler, IHttpClientFactory
    {
        public List<RecordedRequest> Requests { get; } = [];

        public TimeSpan? Delay { get; init; }

        public Exception? FailWith { get; init; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false) { Timeout = TimeSpan.FromMilliseconds(500) };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            lock (Requests) Requests.Add(new(request.RequestUri!.ToString(), request.Method.Method, content, request.Headers.Authorization?.ToString()));
            if (Delay is { } delay) await Task.Delay(delay, cancellationToken);
            if (FailWith is not null) throw FailWith;
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class SigningFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    /// <summary>Enabled integration options with a synthetic key in a private temporary directory.</summary>
    internal sealed class IntegrationKeys(string directory, LexarborIntegrationOptions options) : IAsyncDisposable
    {
        public LexarborIntegrationOptions Options => options;

        public static Task<IntegrationKeys> CreateAsync()
        {
            var directory = Directory.CreateTempSubdirectory("lexarbor-question-").FullName;
            var path = Path.Combine(directory, "integration.pem");
            using (var rsa = RSA.Create(2048)) File.WriteAllText(path, rsa.ExportRSAPrivateKeyPem());
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            var options = LexarborIntegrationOptions.Read(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Lexarbor:BaseUrl"] = "https://lexarbor.test",
                ["Lexarbor:Integration:Enabled"] = "true",
                ["Lexarbor:Integration:KeyId"] = "test-key",
                ["Lexarbor:Integration:PrivateKeyPath"] = path,
            }).Build());
            return Task.FromResult(new IntegrationKeys(directory, options));
        }

        public ValueTask DisposeAsync()
        {
            Directory.Delete(directory, recursive: true);
            return ValueTask.CompletedTask;
        }
    }

    // ===== 范围词条读取器（IKKT3Y 排序） =====

    private static LexarborEntry Entry(
        string word, string meaning, List<LexarborEntryPosition>? positions = null) =>
        new($"wid-{word}-{meaning}", word, word, null, null, $"mid-{word}-{meaning}", null, $"{word}的释义{meaning}", $"mk-{word}-{meaning}", null, positions ?? []);

    private static LexarborEntryPosition Position(string unitId, int unitNumber, string? section = null) =>
        new(unitId, unitNumber, section, null);

    internal sealed class StubCatalog(ICollection<LexarborEntry> entries) : ILexarborClient
    {
        public Task<LexarborAudio> GetAudioAsync(string wordId, string bookId, string meaningId, string locale, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<LexarborBook>> GetBooksAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<LexarborUnit>> GetUnitsAsync(string bookId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<LexarborEntryPage> GetEntriesAsync(string bookId, string? unitId, int page, int size, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var items = entries.Skip((page - 1) * size).Take(size).ToList();
            return Task.FromResult(new LexarborEntryPage(items, (int)Math.Ceiling(entries.Count / (double)size), entries.Count, entries.Count));
        }

        public Task<VocabGeneratedQuestion?> GetLearningQuestionAsync(LexarborLearningQuestionRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    [Fact]
    public async Task WholeBookOrderIsUnitNumberThenSectionThenReturnOrder()
    {
        var entries = new List<LexarborEntry>
        {
            Entry("wA", "m1", [Position("u2", 2, "A")]),
            Entry("wB", "m1", [Position("u1", 1, "B")]),
            Entry("wC", "m1", [Position("u1", 1, null)]),
            Entry("wD", "m1", [Position("u1", 1, "A")]),
            Entry("wE", "m1", []), // 未分配单元 → 最后
        };
        var reader = new LexarborScopeEntryReader(new StubCatalog(entries));

        var ordered = await reader.ReadOrderedScopeEntriesAsync("book-1", null);

        // Ascending unit number, then unsectioned/other, A, B; unassigned entries come last.
        Assert.Equal(
            ["wid-wC-m1", "wid-wD-m1", "wid-wB-m1", "wid-wA-m1", "wid-wE-m1"],
            ordered.Select(entry => entry.WordId).ToList());
        Assert.Equal("u1", ordered[0].UnitId);
        Assert.Null(ordered[^1].UnitId);
    }

    [Fact]
    public async Task UnitScopeOrdersByPlanUnitOrderAndFiltersOutside()
    {
        var entries = new List<LexarborEntry>
        {
            Entry("wA", "m1", [Position("u2", 2, "A")]),
            Entry("wB", "m1", [Position("u1", 1, null)]),
            Entry("wC", "m1", [Position("u3", 3, "A")]),
        };
        var reader = new LexarborScopeEntryReader(new StubCatalog(entries));

        // 计划单元顺序 [u2, u1]：u2 先于 u1（与单元号相反）；u3 不在范围内。
        var ordered = await reader.ReadOrderedScopeEntriesAsync("book-1", ["u2", "u1"]);

        Assert.Equal(["wid-wA-m1", "wid-wB-m1"], ordered.Select(entry => entry.WordId).ToList());
        Assert.Equal("u2", ordered[0].UnitId);
        Assert.Equal("u1", ordered[1].UnitId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MixedSectionsKeepStableReturnOrderAndScopeMembership(bool unitScope)
    {
        var entries = new List<LexarborEntry>
        {
            Entry("section-b", "m1", [Position("u2", 2, "B")]),
            Entry("single", "m1", [Position("u2", 2, "A")]),
            Entry("look after", "m1", [Position("u2", 2)]),
            Entry("unknown", "m1", [Position("u2", 2, "other")]),
            Entry("unsectioned", "m1", [Position("u2", 2)]),
            Entry("section-a", "m1", [Position("u2", 2, "A")]),
            Entry("unit-one", "m1", [Position("u1", 1, "B")]),
            Entry("outside", "m1", [Position("u3", 3)]),
            Entry("unassigned", "m1"),
        };
        var reader = new LexarborScopeEntryReader(new StubCatalog(entries));

        var ordered = await reader.ReadOrderedScopeEntriesAsync("book-1", unitScope ? ["u2", "u1"] : null);

        string[] unitTwo = ["look after", "unknown", "unsectioned", "single", "section-a", "section-b"];
        var expected = unitScope
            ? unitTwo.Concat(["unit-one"])
            : new[] { "unit-one" }.Concat(unitTwo).Concat(["outside", "unassigned"]);
        Assert.Equal(expected.Select(word => $"wid-{word}-m1"), ordered.Select(entry => entry.WordId));
        var included = unitScope ? entries.Take(7) : entries;
        Assert.Equal(included.Select(entry => entry.WordId).Order(), ordered.Select(entry => entry.WordId).Order());
        Assert.Equal(ordered.Count, ordered.Select(entry => entry.WordId).Distinct().Count());
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, "other")]
    [InlineData(true, null)]
    [InlineData(true, "other")]
    public async Task MultiplePositionsUseLowestSectionRankInEarliestScopeUnit(bool unitScope, string? section)
    {
        var entries = new List<LexarborEntry>
        {
            Entry("a", "m1", [Position("u2", 2, "A")]),
            Entry("b", "m1", [Position("u2", 2, "B")]),
            Entry("multiple", "m1", [Position("u3", 3), Position("u2", 2, "B"),
                Position("u2", 2, "A"), Position("u2", 2, section)]),
        };
        var reader = new LexarborScopeEntryReader(new StubCatalog(entries));

        var ordered = await reader.ReadOrderedScopeEntriesAsync("book-1", unitScope ? ["u2", "u3"] : null);

        Assert.Equal(["wid-multiple-m1", "wid-a-m1", "wid-b-m1"], ordered.Select(entry => entry.WordId));
        Assert.All(ordered, entry => Assert.Equal("u2", entry.UnitId));
    }

    [Fact]
    public async Task ScopeReaderPropagatesCancellation()
    {
        var reader = new LexarborScopeEntryReader(new StubCatalog([]));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => reader.ReadOrderedScopeEntriesAsync("book-1", null, cancellation.Token));
    }

    [Fact]
    public async Task CatalogFailureMapsToDomainUnavailable()
    {
        var catalog = new ThrowingCatalog();
        var reader = new LexarborScopeEntryReader(catalog);

        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(
            () => reader.ReadOrderedScopeEntriesAsync("book-1", null));
    }

    private sealed class ThrowingCatalog : ILexarborClient
    {
        public Task<LexarborAudio> GetAudioAsync(string wordId, string bookId, string meaningId, string locale, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<LexarborBook>> GetBooksAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<LexarborUnit>> GetUnitsAsync(string bookId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<LexarborEntryPage> GetEntriesAsync(string bookId, string? unitId, int page, int size, CancellationToken cancellationToken = default) =>
            Task.FromException<LexarborEntryPage>(new LexarborCatalogException(CatalogUnavailable, retryable: true, "The vocabulary catalog is temporarily unavailable."));

        public Task<VocabGeneratedQuestion?> GetLearningQuestionAsync(LexarborLearningQuestionRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
