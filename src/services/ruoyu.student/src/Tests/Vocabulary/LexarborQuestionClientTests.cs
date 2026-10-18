using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;
using static Ruoyu.Study.Student.Service.VocabularyCatalogErrorCodes;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4V Lexarbor 单题接口客户端与适配器测试（伪造 HTTP）：请求形状（POST、
/// sameEntryKind、unitId、chineseToEnglish）、成功解析、404/422/5xx/超时/未配置映射为
/// 固定错误码且不泄露响应体；范围词条读取器的 IKKT3Y 排序（单元顺序、Section、
/// Lexarbor 返回顺序、整书未分配单元排最后、单元范围过滤）。
/// </summary>
public sealed class LexarborQuestionClientTests
{
    private const string BaseUrl = "http://lexarbor-test";

    private static string Envelope(object data) => JsonSerializer.Serialize(new { success = true, data });

    private static LexarborClient CreateClient(StubHandler handler, string baseUrl = BaseUrl)
    {
        var httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        return new LexarborClient(httpClient, Options.Create(new LexarborOptions { BaseUrl = baseUrl }));
    }

    private static LexarborQuestionRequest Request(string? unitId = null, bool? chineseToEnglish = false) =>
        new("word-1", "book-1", chineseToEnglish, "meaning-1", unitId, SameEntryKind: true);

    [Fact]
    public async Task QuestionIsParsedAndRequestCarriesScopeFields()
    {
        var handler = new StubHandler(HttpStatusCode.OK, Envelope(new
        {
            word = "apple",
            wordId = "word-1",
            meaningId = "meaning-1",
            chineseToEnglish = false,
            options = new object[]
            {
                new { meaning = "苹果", isCorrect = true, wordId = "word-1", meaningId = "meaning-1" },
                new { meaning = "香蕉", isCorrect = false, wordId = "word-2", meaningId = (string?)null },
                new { meaning = "梨", isCorrect = false, wordId = "word-3", meaningId = (string?)null },
                new { meaning = "橙", isCorrect = false, wordId = "word-4", meaningId = (string?)null },
            },
        }));
        var client = CreateClient(handler);

        var question = await client.GetQuestionAsync(Request(unitId: "unit-1"));

        Assert.Equal("apple", question.Word);
        Assert.Equal("word-1", question.WordId);
        Assert.False(question.ChineseToEnglish);
        Assert.Equal(4, question.Options.Count);
        Assert.Equal("苹果", question.Options[0].Meaning);
        Assert.True(question.Options[0].IsCorrect);

        Assert.Equal($"{BaseUrl}/api/vocabulary/question", handler.LastRequestUri!.ToString());
        Assert.Equal("POST", handler.LastMethod);
        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        var root = body.RootElement;
        Assert.Equal("word-1", root.GetProperty("wordId").GetString());
        Assert.Equal("book-1", root.GetProperty("bookId").GetString());
        Assert.Equal("meaning-1", root.GetProperty("meaningId").GetString());
        Assert.Equal("unit-1", root.GetProperty("unitId").GetString());
        Assert.False(root.GetProperty("chineseToEnglish").GetBoolean());
        Assert.True(root.GetProperty("sameEntryKind").GetBoolean());
    }

    [Fact]
    public async Task QuestionTargetNotFoundMapsToFixedCodeWithoutLeakingTheBody()
    {
        var handler = new StubHandler(HttpStatusCode.NotFound,
            JsonSerializer.Serialize(new { success = false, message = "meaning deleted", errorCode = "vocabulary.not_found" }));
        var client = CreateClient(handler);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetQuestionAsync(Request()));

        Assert.Equal(QuestionTargetNotFound, error.ErrorCode);
        Assert.False(error.Retryable);
        Assert.DoesNotContain("meaning deleted", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InsufficientUnitCandidatesMapTo422Code()
    {
        var handler = new StubHandler(HttpStatusCode.UnprocessableEntity,
            JsonSerializer.Serialize(new { success = false, message = "too few candidates" }));
        var client = CreateClient(handler);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetQuestionAsync(Request(unitId: "unit-1")));

        Assert.Equal(QuestionCandidatesInsufficient, error.ErrorCode);
        Assert.False(error.Retryable);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task ServerErrorsMapToRetryableUnavailableWithoutLeakingTheBody(HttpStatusCode status)
    {
        var handler = new StubHandler(status, "{\"secret-diagnostic-payload\":\"x\"}");
        var client = CreateClient(handler);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetQuestionAsync(Request()));

        Assert.Equal(CatalogUnavailable, error.ErrorCode);
        Assert.True(error.Retryable);
        Assert.DoesNotContain("secret-diagnostic-payload", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnconfiguredBaseUrlMapsToUnavailable()
    {
        var client = CreateClient(new StubHandler(HttpStatusCode.OK, "{}"), baseUrl: string.Empty);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetQuestionAsync(Request()));

        Assert.Equal(CatalogUnavailable, error.ErrorCode);
        Assert.False(error.Retryable);
    }

    [Fact]
    public async Task GeneratorAdaptsNullForMissingTargetAndThrowsForUnavailable()
    {
        var missing = new StubHandler(HttpStatusCode.NotFound, "{}");
        var generator = new LexarborQuestionGenerator(CreateClient(missing));
        var spec = new VocabQuestionSpec("word-1", "book-1", "meaning-1", null, Ruoyu.Study.Student.Domain.Models.VocabQuestionDirection.EnglishToChinese);

        Assert.Null(await generator.CreateAsync(spec));

        var down = new StubHandler(HttpStatusCode.ServiceUnavailable, "{}");
        var downGenerator = new LexarborQuestionGenerator(CreateClient(down));
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => downGenerator.CreateAsync(spec));
    }

    // ===== 范围词条读取器（IKKT3Y 排序） =====

    private static LexarborEntry Entry(
        string word, string meaning, List<LexarborEntryPosition>? positions = null) =>
        new($"wid-{word}-{meaning}", word, word, null, null, $"mid-{word}-{meaning}", null, $"{word}的释义{meaning}", $"mk-{word}-{meaning}", null, positions ?? []);

    private static LexarborEntryPosition Position(string unitId, int unitNumber, string? section = null) =>
        new(unitId, unitNumber, section, null);

    internal sealed class StubCatalog(ICollection<LexarborEntry> entries) : ILexarborClient
    {
        public Task<TextbookAudioPage> GetTextbookAudioPageAsync(string bookId, string unitId, int page, int size, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<TextbookAudioPlayback> GetTextbookAudioPlaybackAsync(string bookId, string unitId, string trackId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<LexarborAudio> GetAudioAsync(string wordId, string bookId, string meaningId, string locale, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<LexarborBook>> GetBooksAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<LexarborUnit>> GetUnitsAsync(string bookId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<LexarborEntryPage> GetEntriesAsync(string bookId, string? unitId, int page, int size, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var items = entries.Skip((page - 1) * size).Take(size).ToList();
            return Task.FromResult(new LexarborEntryPage(items, (int)Math.Ceiling(entries.Count / (double)size), entries.Count, entries.Count));
        }

        public Task<LexarborQuestion> GetQuestionAsync(LexarborQuestionRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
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
        public Task<TextbookAudioPage> GetTextbookAudioPageAsync(string bookId, string unitId, int page, int size, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<TextbookAudioPlayback> GetTextbookAudioPlaybackAsync(string bookId, string unitId, string trackId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<LexarborAudio> GetAudioAsync(string wordId, string bookId, string meaningId, string locale, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<LexarborBook>> GetBooksAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<LexarborUnit>> GetUnitsAsync(string bookId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<LexarborEntryPage> GetEntriesAsync(string bookId, string? unitId, int page, int size, CancellationToken cancellationToken = default) =>
            Task.FromException<LexarborEntryPage>(new LexarborCatalogException(CatalogUnavailable, retryable: true, "The vocabulary catalog is temporarily unavailable."));

        public Task<LexarborQuestion> GetQuestionAsync(LexarborQuestionRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    internal sealed class StubHandler(HttpStatusCode status, string responseBody) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        public string? LastMethod { get; private set; }

        public string? LastRequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            LastMethod = request.Method.Method;
            if (request.Content is not null)
            {
                LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }
            return new HttpResponseMessage(status) { Content = new StringContent(responseBody, Encoding.UTF8, "application/json") };
        }
    }
}
