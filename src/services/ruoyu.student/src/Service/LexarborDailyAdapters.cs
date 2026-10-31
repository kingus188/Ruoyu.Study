using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using static Ruoyu.Study.Student.Service.VocabularyCatalogErrorCodes;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// Lexarbor implementation of the ordered scope reader (IKKT4V/IKKT3Y).
/// Entries follow scope unit order (plan unitIds for unit scopes, ascending unit number
/// for whole books), then section (unsectioned/other, A, B), then Lexarbor return order.
/// Whole-book entries without a unit come last. UnitId is the selected in-scope position
/// used for unit-scoped questions. Catalog failures become VocabCatalogUnavailableException.
/// </summary>
public sealed class LexarborScopeEntryReader : IVocabularyScopeEntryReader
{
    /// <summary>Lexarbor 端 NormalizePaging 的 size 上限。</summary>
    private const int PageSize = 100;

    private readonly ILexarborClient _client;

    public LexarborScopeEntryReader(ILexarborClient client)
    {
        _client = client;
    }

    public async Task<IReadOnlyList<VocabularyScopeEntry>> ReadOrderedScopeEntriesAsync(
        string bookId, IReadOnlyList<string>? unitIds, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(bookId))
        {
            throw new VocabCatalogUnavailableException();
        }

        var book = bookId.Trim();
        List<LexarborEntry> entries;
        try
        {
            entries = await ReadAllEntriesAsync(book, cancellationToken).ConfigureAwait(false);
        }
        catch (LexarborCatalogException)
        {
            throw new VocabCatalogUnavailableException();
        }

        var ordered = OrderByScope(entries, unitIds);
        return ordered
            .Select(pair => new VocabularyScopeEntry(
                pair.Entry.WordId,
                pair.Entry.NormalizedWord,
                pair.Entry.MeaningId,
                pair.Entry.MeaningKey,
                pair.UnitId))
            .ToList();
    }

    private async Task<List<LexarborEntry>> ReadAllEntriesAsync(string bookId, CancellationToken cancellationToken)
    {
        var entries = new List<LexarborEntry>();
        for (var page = 1; ; page++)
        {
            var result = await _client.GetEntriesAsync(bookId, null, page, PageSize, cancellationToken).ConfigureAwait(false);
            entries.AddRange(result.Items);
            // 读取中途内容被删导致页收缩时 items 为空，避免死循环。
            if (page >= result.TotalPage || result.Items.Count == 0)
            {
                break;
            }
        }

        return entries;
    }

    private static List<(LexarborEntry Entry, string? UnitId, int UnitRank, int SectionRank, int Index)> OrderByScope(
        List<LexarborEntry> entries, IReadOnlyList<string>? unitIds)
    {
        var unitOrder = unitIds is { Count: > 0 }
            ? unitIds.Select((unitId, index) => (unitId, index)).ToDictionary(pair => pair.unitId, pair => pair.index, StringComparer.Ordinal)
            : null;

        var ranked = new List<(LexarborEntry Entry, string? UnitId, int UnitRank, int SectionRank, int Index)>(entries.Count);
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            var position = SelectPosition(entry, unitOrder);
            if (position is null)
            {
                // 不在计划单元范围内的词条（单元范围计划）。
                continue;
            }

            var (unitId, unitRank, sectionRank) = position.Value;
            ranked.Add((entry, unitId, unitRank, sectionRank, index));
        }

        ranked.Sort((left, right) =>
        {
            var compare = left.UnitRank.CompareTo(right.UnitRank);
            if (compare != 0) return compare;
            compare = left.SectionRank.CompareTo(right.SectionRank);
            if (compare != 0) return compare;
            return left.Index.CompareTo(right.Index);
        });
        return ranked;
    }

    /// <summary>
    /// Select the earliest scope unit (plan order or ascending unit number), then its
    /// lowest section rank: unsectioned/other=0, A=1, B=2. Unassigned entries come last.
    /// </summary>
    private static (string? UnitId, int UnitRank, int SectionRank)? SelectPosition(
        LexarborEntry entry, Dictionary<string, int>? unitOrder)
    {
        var positions = entry.Positions;
        if (positions.Count == 0)
        {
            // 未分配单元：单元范围计划内不存在；整书范围内排最后。
            return unitOrder is null ? (null, int.MaxValue, SectionRank(null)) : null;
        }

        if (unitOrder is not null)
        {
            var inScope = positions
                .Where(position => unitOrder.TryGetValue(position.UnitId, out var order))
                .OrderBy(position => unitOrder[position.UnitId])
                .ThenBy(position => SectionRank(position.Section))
                .FirstOrDefault();
            return inScope is null
                ? null
                : (inScope.UnitId, unitOrder[inScope.UnitId], SectionRank(inScope.Section));
        }

        var byUnitNumber = positions
            .OrderBy(position => position.UnitNumber)
            .ThenBy(position => SectionRank(position.Section))
            .First();
        return (byUnitNumber.UnitId, byUnitNumber.UnitNumber, SectionRank(byUnitNumber.Section));
    }

    private static int SectionRank(string? section) => section switch
    {
        "A" => 1,
        "B" => 2,
        _ => 0,
    };
}

/// <summary>
/// 出题生成器（IKKT4V）：Domain 端口 IVocabularyQuestionGenerator 的 Lexarbor 实现。
/// 词/词义/单元目标不存在（404）或单元内候选不足（422）返回 null（调用方按
/// “带 unitId 重试一次→跳过”处理）；词库不可用抛 VocabCatalogUnavailableException。
/// </summary>
/// <remarks>
/// 书 ID 为 VocabNotebook.SubmissionBookId 的生词本待审词义（ADR-0027）改走 Lexarbor 投稿出题，
/// MeaningId 即投稿 ID；投稿被驳回或通过时改了字返回 null。
/// </remarks>
public sealed class LexarborQuestionGenerator : IVocabularyQuestionGenerator
{
    private readonly ILexarborClient _client;
    private readonly LexarborIntegrationClient? _integration;

    public LexarborQuestionGenerator(ILexarborClient client, LexarborIntegrationClient? integration = null)
    {
        _client = client;
        _integration = integration;
    }

    public async Task<VocabGeneratedQuestion?> CreateAsync(VocabQuestionSpec spec, CancellationToken cancellationToken = default)
    {
        if (spec.BookId == VocabNotebook.SubmissionBookId)
        {
            if (_integration is null) throw new VocabCatalogUnavailableException();
            var submitted = await _integration.CreateSubmissionQuestionAsync(spec.MeaningId, spec.ChineseToEnglish, cancellationToken).ConfigureAwait(false);
            return submitted is null ? null : new VocabGeneratedQuestion(
                submitted.Word,
                submitted.Options.Select(option => new VocabGeneratedOption(option.Meaning, option.IsCorrect)).ToList());
        }

        LexarborQuestion question;
        try
        {
            question = await _client.GetQuestionAsync(new LexarborQuestionRequest(
                spec.WordId,
                spec.BookId,
                spec.ChineseToEnglish,
                spec.MeaningId,
                spec.UnitId,
                SameEntryKind: true), cancellationToken).ConfigureAwait(false);
        }
        catch (LexarborCatalogException error) when (error.ErrorCode is QuestionTargetNotFound or QuestionCandidatesInsufficient)
        {
            return null;
        }
        catch (LexarborCatalogException)
        {
            throw new VocabCatalogUnavailableException();
        }

        return new VocabGeneratedQuestion(
            question.Word,
            question.Options.Select(option => new VocabGeneratedOption(option.Meaning, option.IsCorrect)).ToList());
    }
}
