using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using static Ruoyu.Study.Student.Service.VocabularyCatalogErrorCodes;

namespace Ruoyu.Study.Student.Service;

public interface ILexarborClient
{
    Task<LexarborAudio> GetAudioAsync(string wordId, string bookId, string meaningId, string locale,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LexarborBook>> GetBooksAsync(CancellationToken cancellationToken = default);

    /// <summary>书不存在 → VOCAB_BOOK_NOT_FOUND；书停用 → VOCAB_BOOK_DISABLED。</summary>
    Task<IReadOnlyList<LexarborUnit>> GetUnitsAsync(string bookId, CancellationToken cancellationToken = default);

    /// <summary>
    /// 范围词条分页（page 从 1 起，size ≤ 100）。不带 unitId 时 404 归因书不存在；
    /// 带 unitId 时书已由调用方经 units 校验，404 归因单元读取中途被删。
    /// </summary>
    Task<LexarborEntryPage> GetEntriesAsync(string bookId, string? unitId, int page, int size, CancellationToken cancellationToken = default);

    /// <summary>
    /// On-demand question (Lexarbor POST /api/vocabulary/learning-question). Returns a validated question,
    /// or null only for 404 QUESTION_TARGET_NOT_FOUND or 422 QUESTION_SOURCE_UNAVAILABLE/QUESTION_UNAVAILABLE.
    /// Unlike the list calls, every other outcome (missing configuration, other statuses or codes, invalid
    /// responses, timeouts and network failures) throws VocabCatalogUnavailableException. Cancellation propagates.
    /// </summary>
    Task<VocabGeneratedQuestion?> GetLearningQuestionAsync(LexarborLearningQuestionRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// 计划范围读取器（IKKT4U）：Domain 端口 IVocabularyPlanScopeReader 的 Lexarbor 实现。
/// 单书段整书范围直接取词条分页响应中的 wordCount（范围内去重单词数，每页返回）；
/// 单元范围先经 units 校证书启用与单元归属（Lexarbor 对缺失书/停用书/缺失单元的
/// 404/422 语义在此区分），再逐单元分页读取，按 meaningId 去重应对跨页/跨单元的
/// 内容变化，按 normalizedWord 去重计数。多书段时逐段读取单词集合，跨书同一单词只计一次。
/// </summary>
public sealed class LexarborCatalogReader : IVocabularyPlanScopeReader
{
    /// <summary>Lexarbor 端 NormalizePaging 的 size 上限。</summary>
    private const int PageSize = 100;

    private readonly ILexarborClient _client;

    public LexarborCatalogReader(ILexarborClient client)
    {
        _client = client;
    }

    public async Task<VocabularyPlanScope> ReadScopeAsync(IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken = default)
    {
        if (segments.Count == 0)
        {
            throw new LexarborCatalogException(BookNotFound, retryable: false, "The vocabulary plan scope has no book.");
        }

        if (segments.Count == 1 && Normalize(segments[0].UnitIds) is null)
        {
            // 单书整书范围：wordCount 即范围内去重单词数（每页都返回），首页即可取得。
            var firstPage = await _client.GetEntriesAsync(RequireBookId(segments[0].BookId), null, page: 1, size: 1, cancellationToken).ConfigureAwait(false);
            return new VocabularyPlanScope(firstPage.WordCount);
        }

        var words = new HashSet<string>(StringComparer.Ordinal);
        foreach (var segment in segments)
        {
            await ReadSegmentWordsAsync(segment, words, cancellationToken).ConfigureAwait(false);
        }

        return new VocabularyPlanScope(words.Count);
    }

    private async Task ReadSegmentWordsAsync(VocabPlanSegment segment, HashSet<string> words, CancellationToken cancellationToken)
    {
        var bookId = RequireBookId(segment.BookId);
        var normalizedUnits = Normalize(segment.UnitIds);
        if (normalizedUnits is null)
        {
            // 整书书段：逐页读取单词（不带 unitId 的 404 归因书不存在）。
            await ReadPagesAsync(bookId, null, words, new HashSet<string>(StringComparer.Ordinal), cancellationToken).ConfigureAwait(false);
            return;
        }

        // 校证书存在且启用，并取得单元清单；请求的 unitId 必须属于该书
        // （Lexarbor 对「单元不存在」与「单元属其他书」同样 404，在此统一为 VOCAB_UNIT_NOT_FOUND）。
        var units = await _client.GetUnitsAsync(bookId, cancellationToken).ConfigureAwait(false);
        var knownUnitIds = units.Select(unit => unit.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var unitId in normalizedUnits)
        {
            if (!knownUnitIds.Contains(unitId))
            {
                throw new LexarborCatalogException(UnitNotFound, retryable: false,
                    $"The vocabulary unit was not found in book {bookId}.");
            }
        }

        var seenMeanings = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unitId in normalizedUnits.Distinct())
        {
            await ReadPagesAsync(bookId, unitId, words, seenMeanings, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ReadPagesAsync(string bookId, string? unitId, HashSet<string> words, HashSet<string> seenMeanings, CancellationToken cancellationToken)
    {
        for (var page = 1; ; page++)
        {
            var result = await _client.GetEntriesAsync(bookId, unitId, page, PageSize, cancellationToken).ConfigureAwait(false);
            foreach (var entry in result.Items)
            {
                // 跨页/跨单元重复 meaningId 只计一次；词数按 normalizedWord 去重。
                if (seenMeanings.Add(entry.MeaningId))
                {
                    words.Add(entry.NormalizedWord);
                }
            }

            // 读取中途内容被删导致页收缩时 items 为空，避免死循环。
            if (page >= result.TotalPage || result.Items.Count == 0)
            {
                break;
            }
        }
    }

    private static string RequireBookId(string? bookId) =>
        string.IsNullOrWhiteSpace(bookId)
            ? throw new LexarborCatalogException(BookNotFound, retryable: false, "The vocabulary book id is empty.")
            : bookId.Trim();

    private static List<string>? Normalize(IReadOnlyList<string>? unitIds)
    {
        if (unitIds is null || unitIds.Count == 0)
        {
            return null;
        }
        var trimmed = unitIds.Select(unitId => (unitId ?? string.Empty).Trim()).ToList();
        return trimmed.Any(string.IsNullOrEmpty) ? throw new ArgumentException("Unit ids must not be empty.") : trimmed;
    }
}
