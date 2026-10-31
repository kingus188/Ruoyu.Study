using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Ruoyu.Study.Student.Service.VocabularyCatalogErrorCodes;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// Lexarbor 公共只读词表客户端（IKKT4U）。内网匿名调用（ADR-0019 第 3 条：不带任何凭据），
/// 超时 5 秒由 HttpClient 注册处设置。错误映射（状态码语义已在 prepare 阶段与 Lexarbor #239 核对）：
/// 404 → VOCAB_BOOK_NOT_FOUND / VOCAB_UNIT_NOT_FOUND；422 → VOCAB_BOOK_DISABLED；
/// 429/5xx/超时/网络故障 → VOCAB_CATALOG_UNAVAILABLE（可重试）。异常消息为固定英文描述，
/// 不包含 Lexarbor 响应体内容。
/// </summary>
public sealed partial class LexarborClient : ILexarborClient
{
    private static readonly JsonSerializerOptions ReadJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly LexarborOptions _options;
    private readonly ILogger<LexarborClient>? _logger;

    public LexarborClient(HttpClient httpClient, IOptions<LexarborOptions> options, ILogger<LexarborClient>? logger = null)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>启用词书；补充词书（ADR-0027）不在计划可选书单中。</summary>
    public async Task<IReadOnlyList<LexarborBook>> GetBooksAsync(CancellationToken cancellationToken = default)
    {
        var books = await GetListAsync<LexarborBookList, IReadOnlyList<LexarborBook>>("api/vocabulary-books/all", BookNotFound, static list => (IReadOnlyList<LexarborBook>)list.Books, cancellationToken).ConfigureAwait(false);
        return books.Where(book => !IsSupplementary(book.Id)).ToList();
    }

    public Task<IReadOnlyList<LexarborUnit>> GetUnitsAsync(string bookId, CancellationToken cancellationToken = default)
    {
        RejectSupplementary(bookId);
        return GetListAsync<LexarborUnitList, IReadOnlyList<LexarborUnit>>($"api/vocabulary-books/{EscapeSegment(bookId)}/units", BookNotFound, static list => (IReadOnlyList<LexarborUnit>)list.Units, cancellationToken);
    }

    public Task<LexarborEntryPage> GetEntriesAsync(string bookId, string? unitId, int page, int size, CancellationToken cancellationToken = default)
    {
        RejectSupplementary(bookId);
        // 书已由调用方（范围读取器）经 units 校验；此处 404 在带 unitId 时归因为单元
        // 在读取中途被删（Lexarbor 对缺失书与缺失单元不区分）。
        var notFound = string.IsNullOrEmpty(unitId) ? BookNotFound : UnitNotFound;
        var query = $"?page={page}&size={size}";
        if (!string.IsNullOrEmpty(unitId))
        {
            query += $"&unitId={Uri.EscapeDataString(unitId)}";
        }
        return GetAsync<LexarborEntryPage>($"api/vocabulary-books/{EscapeSegment(bookId)}/entries{query}", notFound, cancellationToken);
    }

    /// <summary>
    /// 单题生成（Lexarbor POST /api/vocabulary/question，#240）。404 → 词/词义/单元目标不存在；
    /// 422 → 单元内同类候选不足（Lexarbor 不自动回退整书，调用方决定重试）；
    /// 429/5xx/超时/网络故障 → VOCAB_CATALOG_UNAVAILABLE（可重试）。响应中的 isCorrect
    /// 只流向服务端落库（IKKT4V 保证：正确答案不出现在任何返回给 Portal 的响应中）。
    /// </summary>
    public async Task<LexarborQuestion> GetQuestionAsync(LexarborQuestionRequest request, CancellationToken cancellationToken = default)
    {
        var baseUrl = (_options.BaseUrl ?? string.Empty).TrimEnd('/');
        if (baseUrl.Length == 0)
        {
            throw new LexarborCatalogException(CatalogUnavailable, retryable: false,
                "The vocabulary catalog is not configured (Lexarbor:BaseUrl is empty).");
        }

        var payload = JsonSerializer.Serialize(request, WriteJsonOptions);
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PostAsync(
                baseUrl + "/api/vocabulary/question",
                new StringContent(payload, System.Text.Encoding.UTF8, "application/json"),
                cancellationToken).ConfigureAwait(false);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger?.LogWarning("Vocabulary question request timed out.");
            throw new LexarborCatalogException(CatalogUnavailable, retryable: true,
                "The vocabulary catalog did not respond in time.");
        }
        catch (HttpRequestException)
        {
            _logger?.LogWarning("Vocabulary question request failed.");
            throw new LexarborCatalogException(CatalogUnavailable, retryable: true,
                "The vocabulary catalog is unreachable.");
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            switch (status)
            {
                case 200:
                    var envelope = await ReadEnvelopeAsync<LexarborQuestion>(response, cancellationToken).ConfigureAwait(false);
                    if (envelope is null || !envelope.Success || envelope.Data is null)
                    {
                        throw new LexarborCatalogException(CatalogUnavailable, retryable: false,
                            "The vocabulary catalog returned an unreadable response.");
                    }
                    return envelope.Data!;

                case 404:
                    throw new LexarborCatalogException(QuestionTargetNotFound, retryable: false,
                        "The vocabulary question target was not found.");

                case 422:
                    throw new LexarborCatalogException(QuestionCandidatesInsufficient, retryable: false,
                        "The vocabulary unit has too few candidate options.");

                case 429:
                case >= 500:
                    _logger?.LogWarning("Vocabulary question endpoint answered {Status}.", status);
                    throw new LexarborCatalogException(CatalogUnavailable, retryable: true,
                        "The vocabulary catalog is temporarily unavailable.");

                default:
                    _logger?.LogWarning("Vocabulary question endpoint answered unexpected {Status}.", status);
                    throw new LexarborCatalogException(CatalogUnavailable, retryable: false,
                        "The vocabulary catalog answered an unexpected status.");
            }
        }
    }

    private static readonly JsonSerializerOptions WriteJsonOptions = new(JsonSerializerDefaults.Web);

    private async Task<TResult> GetListAsync<TList, TResult>(string relativeUrl, string notFoundError, Func<TList, TResult> select, CancellationToken cancellationToken)
        where TList : class
    {
        var list = await GetAsync<TList>(relativeUrl, notFoundError, cancellationToken).ConfigureAwait(false);
        return select(list);
    }

    private async Task<T> GetAsync<T>(string relativeUrl, string notFoundError, CancellationToken cancellationToken)
    {
        var baseUrl = (_options.BaseUrl ?? string.Empty).TrimEnd('/');
        if (baseUrl.Length == 0)
        {
            throw new LexarborCatalogException(CatalogUnavailable, retryable: false,
                "The vocabulary catalog is not configured (Lexarbor:BaseUrl is empty).");
        }

        var requestUri = baseUrl + "/" + relativeUrl;
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.GetAsync(requestUri, cancellationToken).ConfigureAwait(false);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient 超时（请求未取消）：可重试的暂时不可用。
            _logger?.LogWarning("Vocabulary catalog request timed out: {Url}", relativeUrl);
            throw new LexarborCatalogException(CatalogUnavailable, retryable: true,
                "The vocabulary catalog did not respond in time.");
        }
        catch (HttpRequestException)
        {
            _logger?.LogWarning("Vocabulary catalog request failed: {Url}", relativeUrl);
            throw new LexarborCatalogException(CatalogUnavailable, retryable: true,
                "The vocabulary catalog is unreachable.");
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            switch (status)
            {
                case 200:
                    T? payload;
                    var envelope = await ReadEnvelopeAsync<T>(response, cancellationToken).ConfigureAwait(false);
                    if (envelope is null || !envelope.Success || envelope.Data is null)
                    {
                        throw new LexarborCatalogException(CatalogUnavailable, retryable: false,
                            "The vocabulary catalog returned an unreadable response.");
                    }
                    payload = envelope.Data;
                    return payload!;

                case 404:
                    throw new LexarborCatalogException(notFoundError, retryable: false,
                        notFoundError == BookNotFound
                            ? "The vocabulary book was not found."
                            : "The vocabulary unit was not found.");

                case 422:
                    throw new LexarborCatalogException(BookDisabled, retryable: false,
                        "The vocabulary book is disabled.");

                case 429:
                case >= 500:
                    _logger?.LogWarning("Vocabulary catalog answered {Status} for {Url}", status, relativeUrl);
                    throw new LexarborCatalogException(CatalogUnavailable, retryable: true,
                        "The vocabulary catalog is temporarily unavailable.");

                default:
                    _logger?.LogWarning("Vocabulary catalog answered unexpected {Status} for {Url}", status, relativeUrl);
                    throw new LexarborCatalogException(CatalogUnavailable, retryable: false,
                        "The vocabulary catalog answered an unexpected status.");
            }
        }
    }

    private static async Task<LexarborEnvelope<T>?> ReadEnvelopeAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var options = typeof(T) == typeof(LexarborEntryPage) ? EntryPageJsonContext.Default.Options : ReadJsonOptions;
            return await JsonSerializer.DeserializeAsync<LexarborEnvelope<T>>(stream, options, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    private bool IsSupplementary(string? bookId) =>
        !string.IsNullOrWhiteSpace(_options.SupplementaryBookId)
        && string.Equals(bookId?.Trim(), _options.SupplementaryBookId.Trim(), StringComparison.Ordinal);

    /// <summary>补充词书不能作为计划范围：按“书不存在”回答，计划创建与修改因此被拒绝。</summary>
    private void RejectSupplementary(string bookId)
    {
        if (IsSupplementary(bookId))
            throw new LexarborCatalogException(BookNotFound, retryable: false, "The vocabulary book was not found.");
    }

    private static string EscapeSegment(string segment) => Uri.EscapeDataString((segment ?? string.Empty).Trim());

    private sealed record LexarborEnvelope<T>(bool Success, T? Data, string? Message);
}
