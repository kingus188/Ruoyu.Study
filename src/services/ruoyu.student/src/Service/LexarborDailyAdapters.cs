using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using static Ruoyu.Study.Student.Service.VocabularyCatalogErrorCodes;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// 范围词条读取器（IKKT4V）：Domain 端口 IVocabularyScopeEntryReader 的 Lexarbor 实现。
/// 整书分页读取后按 IKKT3Y 技术决定排序：scope 单元顺序（单元范围 = 计划 unitIds 顺序；
/// 整书 = 单元号升序，未分配单元的词条排最后）、Section（A、B、无）、Lexarbor 返回顺序。
/// 词条在范围内的位置单元 = 排序所依据的单元（单元范围计划出题时作为 unitId）。
/// 词库不可用（含书/单元读取失败）统一映射为 VocabCatalogUnavailableException。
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
    /// 选择词条在范围内的排序位置：单元范围计划取 plan unitIds 顺序内最先命中的位置；
    /// 整书取单元号最小的位置（未分配单元 → 排最后）。Section 档位：A=0、B=1、无/其他=2。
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

        var byUnitNumber = positions.OrderBy(position => position.UnitNumber).First();
        return (byUnitNumber.UnitId, byUnitNumber.UnitNumber, SectionRank(byUnitNumber.Section));
    }

    private static int SectionRank(string? section) => section switch
    {
        "A" => 0,
        "B" => 1,
        _ => 2,
    };
}

/// <summary>
/// 出题生成器（IKKT4V）：Domain 端口 IVocabularyQuestionGenerator 的 Lexarbor 实现。
/// 词/词义/单元目标不存在（404）或单元内候选不足（422）返回 null（调用方按
/// “带 unitId 重试一次→跳过”处理）；词库不可用抛 VocabCatalogUnavailableException。
/// </summary>
public sealed class LexarborQuestionGenerator : IVocabularyQuestionGenerator
{
    private readonly ILexarborClient _client;

    public LexarborQuestionGenerator(ILexarborClient client)
    {
        _client = client;
    }

    public async Task<VocabGeneratedQuestion?> CreateAsync(VocabQuestionSpec spec, CancellationToken cancellationToken = default)
    {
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
