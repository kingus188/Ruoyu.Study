using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;
using static Ruoyu.Study.Student.Service.VocabularyCatalogErrorCodes;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4U Lexarbor 客户端与范围读取器测试（伪造 HTTP）：404/422/5xx/429/超时/未配置映射为
/// 固定错误码且不泄露原始响应体；跨页重复 meaningId 去重；单元范围跨单元按 normalizedWord
/// 去重计词；单元不存在 → VOCAB_UNIT_NOT_FOUND；整书范围取 wordCount。
/// </summary>
public sealed class LexarborClientTests
{
    private const string BaseUrl = "http://lexarbor-test";

    private static string Envelope(object data) => JsonSerializer.Serialize(new { success = true, data });

    private static LexarborClient CreateClient(StubHandler handler, string baseUrl = BaseUrl, TimeSpan? timeout = null)
    {
        var httpClient = new HttpClient(handler) { Timeout = timeout ?? TimeSpan.FromSeconds(10) };
        return new LexarborClient(httpClient, Options.Create(new LexarborOptions { BaseUrl = baseUrl }));
    }

    [Theory]
    [InlineData("pair")]
    [InlineData("legacy")]
    [InlineData("mismatched-book")]
    public async Task FamilyLookupReadsExactSenseReferencesAsync(string kind)
    {
        var item = new Dictionary<string, object>
        {
            ["relationId"] = "see-saw", ["type"] = "past_tense", ["direction"] = "outgoing",
            ["word"] = new { wordId = "saw-historical", word = "saw", normalizedWord = "saw" },
            ["meanings"] = new[] { new { bookId = "forms", bookName = "Forms", meaningId = "past", meaning = "看见了", meaningKey = "看见了" } }
        };
        if (kind != "legacy")
            item["meaningPairs"] = new[]
            {
                new
                {
                    source = new { wordId = "see", bookId = "base", meaningId = "see-sense" },
                    target = new { wordId = "saw-historical", bookId = kind == "pair" ? "forms" : "wrong", meaningId = "past" }
                }
            };
        var client = CreateClient(new StubHandler(HttpStatusCode.OK, Envelope(new { wordId = "see", items = new[] { item } })));
        if (kind == "mismatched-book")
        {
            await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => client.GetFamilyAsync("see", default));
            return;
        }
        var relation = Assert.Single(await client.GetFamilyAsync("see", default));
        if (kind == "legacy")
            Assert.Empty(relation.MeaningPairs);
        else
            Assert.Equal(new VocabularyCatalogReference("saw-historical", "forms", "past"), Assert.Single(relation.MeaningPairs).Target);
    }

    [Fact]
    public async Task BooksAreParsedFromTheSuccessEnvelope()
    {
        var handler = new StubHandler(HttpStatusCode.OK, Envelope(new
        {
            books = new[]
            {
                new { id = "b1", bookName = "Book One", category = (string?)null },
            },
        }));
        var client = CreateClient(handler);

        var books = await client.GetBooksAsync();

        var book = Assert.Single(books);
        Assert.Equal("b1", book.Id);
        Assert.Equal("Book One", book.BookName);
        Assert.Null(book.Category);
        Assert.Equal($"{BaseUrl}/api/vocabulary-books/all", handler.LastRequestUri!.ToString());
    }

    [Fact]
    public async Task BookNotFoundMapsToFixedCodeWithoutLeakingTheBody()
    {
        var handler = new StubHandler(HttpStatusCode.NotFound,
            JsonSerializer.Serialize(new { success = false, message = "Vocabulary book was not found.", errorCode = "vocabulary.not_found" }));
        var client = CreateClient(handler);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetUnitsAsync("missing-book"));

        Assert.Equal(BookNotFound, error.ErrorCode);
        Assert.False(error.Retryable);
        Assert.DoesNotContain("vocabulary.not_found", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("success", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DisabledBookMapsTo422Code()
    {
        var handler = new StubHandler(HttpStatusCode.UnprocessableEntity,
            JsonSerializer.Serialize(new { success = false, message = "Vocabulary book is disabled.", errorCode = "vocabulary.business_rule" }));
        var client = CreateClient(handler);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetUnitsAsync("disabled-book"));

        Assert.Equal(BookDisabled, error.ErrorCode);
        Assert.False(error.Retryable);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task ServerAndRateLimitErrorsMapToRetryableUnavailable(HttpStatusCode status)
    {
        var handler = new StubHandler(status, "{\"secret-diagnostic-payload\":\"x\"}");
        var client = CreateClient(handler);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetBooksAsync());

        Assert.Equal(CatalogUnavailable, error.ErrorCode);
        Assert.True(error.Retryable);
        Assert.DoesNotContain("secret-diagnostic-payload", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NetworkFailureMapsToRetryableUnavailable()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}") { FailWith = new HttpRequestException("socket refused (internal detail)") };
        var client = CreateClient(handler);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetBooksAsync());

        Assert.Equal(CatalogUnavailable, error.ErrorCode);
        Assert.True(error.Retryable);
        Assert.DoesNotContain("socket refused", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TimeoutMapsToRetryableUnavailable()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}") { Delay = TimeSpan.FromSeconds(5) };
        var client = CreateClient(handler, timeout: TimeSpan.FromMilliseconds(100));

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetBooksAsync());

        Assert.Equal(CatalogUnavailable, error.ErrorCode);
        Assert.True(error.Retryable);
    }

    [Fact]
    public async Task CancelledTokenPropagatesAsCancellation()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}") { Delay = TimeSpan.FromSeconds(5) };
        var client = CreateClient(handler);
        using var canceled = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetBooksAsync(canceled.Token));
    }

    [Fact]
    public async Task MissingBaseUrlMapsToNonRetryableUnavailable()
    {
        var client = CreateClient(new StubHandler(HttpStatusCode.OK, "{}"), baseUrl: "");

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetBooksAsync());

        Assert.Equal(CatalogUnavailable, error.ErrorCode);
        Assert.False(error.Retryable);
    }

    [Fact]
    public async Task MalformedSuccessBodyMapsToNonRetryableUnavailable()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "not-json-at-all");
        var client = CreateClient(handler);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetBooksAsync());

        Assert.Equal(CatalogUnavailable, error.ErrorCode);
        Assert.False(error.Retryable);
    }

    [Fact]
    public async Task EntriesWithoutUnitAttribute404ToBookNotFound()
    {
        var handler = new StubHandler(HttpStatusCode.NotFound, "{\"success\":false}");
        var client = CreateClient(handler);

        var bookError = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetEntriesAsync("missing", null, 1, 20));
        Assert.Equal(BookNotFound, bookError.ErrorCode);

        // 带 unitId 的 404 归因单元（书已由范围读取器经 units 预校验）。
        var unitError = await Assert.ThrowsAsync<LexarborCatalogException>(() => client.GetEntriesAsync("missing", "u1", 1, 20));
        Assert.Equal(UnitNotFound, unitError.ErrorCode);
    }

    [Fact]
    public async Task GeneratedEntriesMetadataPreservesWebJsonAndOpaqueKeys()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """
            {"SUCCESS":true,"DATA":{"ITEMS":[{"WORDID":"id","WORD":"word","NORMALIZEDWORD":"a\nb",
            "MEANINGID":"mid","MEANING":"text","MEANINGKEY":"c","POSITIONS":[{"UNITID":"u","UNITNUMBER":"2","SECTION":"A"}]}],
            "TOTALPAGE":"1","TOTALCOUNT":"1","WORDCOUNT":"1"}}
            """);
        var page = await CreateClient(handler).GetEntriesAsync("book", null, 1, 100);
        Assert.Equal(1, page.TotalPage);
        Assert.Equal(1, page.WordCount);
        var entry = Assert.Single(page.Items);
        Assert.Equal("a\nb", entry.NormalizedWord);
        Assert.Equal("c", entry.MeaningKey);
        Assert.Null(entry.PhoneticUk);
        Assert.Null(entry.PartOfSpeech);
        Assert.Equal(2, Assert.Single(entry.Positions).UnitNumber);
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("{\"success\":false,\"message\":\"secret diagnostic\"}")]
    [InlineData("{\"success\":true,\"data\":null}")]
    public async Task GeneratedEntriesMetadataKeepsUnavailableEnvelopeMapping(string body)
    {
        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() =>
            CreateClient(new StubHandler(HttpStatusCode.OK, body)).GetEntriesAsync("book", null, 1, 100));
        Assert.Equal(CatalogUnavailable, error.ErrorCode);
        Assert.DoesNotContain("secret diagnostic", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GeneratedEntriesMetadataPropagatesRequestCancellation()
    {
        using var canceled = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var client = CreateClient(new StubHandler(HttpStatusCode.OK, "{}") { Delay = TimeSpan.FromSeconds(5) });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetEntriesAsync("book", null, 1, 100, canceled.Token));
    }

    // ===== 范围读取器（伪造 ILexarborClient） =====

    [Fact]
    public async Task WholeBookScopeTakesWordCountFromTheFirstPage()
    {
        var client = new StubCatalogClient
        {
            EntryPages = [new LexarborEntryPage([Entry("m1", "apple")], TotalPage: 7, TotalCount: 700, WordCount: 500)],
        };
        var reader = new LexarborCatalogReader(client);

        var scope = await reader.ReadScopeAsync([new VocabPlanSegment("book-1", null)]);

        Assert.Equal(500, scope.WordCount);
        // 整书范围只取首页计数，不逐页拉取。
        Assert.Single(client.EntriesCalls);
        Assert.Null(client.EntriesCalls[0].UnitId);
        Assert.Equal(1, client.EntriesCalls[0].Page);
    }

    [Fact]
    public async Task UnitScopeDeduplicatesMeaningsAcrossPagesAndWordsAcrossUnits()
    {
        var client = new StubCatalogClient
        {
            Units = [Unit("u1"), Unit("u2")],
            // u1 两页：第二页重复出现 m1（跨页内容变化），m3 属于跨单元重复单词 apple。
            EntryPagesForUnit =
            {
                ["u1"] = [
                    new LexarborEntryPage([Entry("m1", "apple"), Entry("m2", "banana")], TotalPage: 2, TotalCount: 3, WordCount: 2),
                    new LexarborEntryPage([Entry("m1", "apple"), Entry("m3", "apple")], TotalPage: 2, TotalCount: 3, WordCount: 2),
                ],
                ["u2"] = [
                    new LexarborEntryPage([Entry("m4", "apple"), Entry("m5", "cherry")], TotalPage: 1, TotalCount: 2, WordCount: 2),
                ],
            },
        };
        var reader = new LexarborCatalogReader(client);

        var scope = await reader.ReadScopeAsync([new VocabPlanSegment("book-1", ["u1", "u2"])]);

        // apple/banana/cherry 去重后 3 个单词。
        Assert.Equal(3, scope.WordCount);
    }

    [Fact]
    public async Task UnitScopeWithUnknownUnitFailsWithUnitNotFound()
    {
        var client = new StubCatalogClient { Units = [Unit("u1")] };
        var reader = new LexarborCatalogReader(client);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => reader.ReadScopeAsync([new VocabPlanSegment("book-1", ["u1", "foreign-unit"])]));

        Assert.Equal(UnitNotFound, error.ErrorCode);
        Assert.Empty(client.EntriesCalls);
    }

    [Fact]
    public async Task UnitScopeWithNoEntriesYieldsZeroWords()
    {
        var client = new StubCatalogClient
        {
            Units = [Unit("u1")],
            EntryPagesForUnit = { ["u1"] = [new LexarborEntryPage([], TotalPage: 0, TotalCount: 0, WordCount: 0)] },
        };
        var reader = new LexarborCatalogReader(client);

        var scope = await reader.ReadScopeAsync([new VocabPlanSegment("book-1", ["u1"])]);

        Assert.Equal(0, scope.WordCount);
    }

    [Fact]
    public async Task DisabledBookSurfacesThroughTheUnitListCall()
    {
        var client = new StubCatalogClient { UnitsError = new LexarborCatalogException(BookDisabled, false, "The vocabulary book is disabled.") };
        var reader = new LexarborCatalogReader(client);

        var error = await Assert.ThrowsAsync<LexarborCatalogException>(() => reader.ReadScopeAsync([new VocabPlanSegment("book-1", ["u1"])]));

        Assert.Equal(BookDisabled, error.ErrorCode);
    }

    private static LexarborUnit Unit(string id) => new(id, 1, null, 1, 1);

    private static LexarborEntry Entry(string meaningId, string normalizedWord) => new(
        "w-" + normalizedWord, normalizedWord, normalizedWord, null, null, meaningId, null, "释义" + meaningId, "key-" + meaningId, null, []);

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly object _lock = new();

        public HttpStatusCode ResponseStatus { get; set; }

        public string ResponseBody { get; set; }

        public TimeSpan? Delay { get; set; }

        public Exception? FailWith { get; set; }

        public Uri? LastRequestUri { get; private set; }

        public StubHandler(HttpStatusCode status, string body)
        {
            ResponseStatus = status;
            ResponseBody = body;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (_lock) { LastRequestUri = request.RequestUri; }
            if (Delay.HasValue)
            {
                await Task.Delay(Delay.Value, cancellationToken);
            }
            if (FailWith is not null)
            {
                throw FailWith;
            }
            return new HttpResponseMessage(ResponseStatus)
            {
                Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json"),
            };
        }
    }

    private sealed class StubCatalogClient : ILexarborClient
    {
        public Task<LexarborAudio> GetAudioAsync(string wordId, string bookId, string meaningId, string locale, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public List<LexarborUnit> Units { get; set; } = [];

        public LexarborCatalogException? UnitsError { get; set; }

        public List<LexarborEntryPage> EntryPages { get; set; } = [];

        public Dictionary<string, List<LexarborEntryPage>> EntryPagesForUnit { get; } = [];

        public List<(string? UnitId, int Page, int Size)> EntriesCalls { get; } = [];

        public int EntriesIndex { get; private set; }

        public Task<IReadOnlyList<LexarborBook>> GetBooksAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LexarborBook>>([]);

        public Task<IReadOnlyList<LexarborUnit>> GetUnitsAsync(string bookId, CancellationToken cancellationToken = default)
        {
            if (UnitsError is not null)
            {
                throw UnitsError;
            }
            return Task.FromResult<IReadOnlyList<LexarborUnit>>(Units);
        }

        public Task<LexarborEntryPage> GetEntriesAsync(string bookId, string? unitId, int page, int size, CancellationToken cancellationToken = default)
        {
            EntriesCalls.Add((unitId, page, size));
            if (unitId is null)
            {
                return Task.FromResult(EntryPages[Math.Min(EntriesIndex++, EntryPages.Count - 1)]);
            }
            var pages = EntryPagesForUnit[unitId];
            return Task.FromResult(pages[Math.Min(page - 1, pages.Count - 1)]);
        }

        public Task<VocabGeneratedQuestion?> GetLearningQuestionAsync(LexarborLearningQuestionRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The scope reader does not generate questions.");
    }
}
