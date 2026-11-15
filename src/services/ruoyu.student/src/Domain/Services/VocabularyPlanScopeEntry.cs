using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>
/// 多书段计划范围内的一个词条（ADR-0019「持续计划」）：词条按书段顺序排列，段内沿用
/// IVocabularyScopeEntryReader 的顺序；同一卡键（单词 + 词义）出现在多个书段时只保留第一次。
/// BookId 是出题使用的书；UnitScoped 表示该书段限定了单元（出题时携带 UnitId）。
/// </summary>
public sealed record VocabularyPlanScopeEntry(string BookId, bool UnitScoped, VocabularyScopeEntry Entry)
{
    public bool FamilyOnly { get; init; }

    public bool FromNotebook { get; init; }

    public bool InPlanScope { get; init; } = true;

    public static async Task<IReadOnlyList<VocabularyPlanScopeEntry>> ReadAsync(
        IVocabularyScopeEntryReader reader, IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken = default)
    {
        var entries = new List<VocabularyPlanScopeEntry>();
        var seen = new HashSet<CardKey>();
        foreach (var segment in segments)
        {
            var unitScoped = segment.UnitIds is { Count: > 0 };
            var segmentEntries = await reader.ReadOrderedScopeEntriesAsync(
                segment.BookId, unitScoped ? segment.UnitIds : null, cancellationToken).ConfigureAwait(false);
            foreach (var entry in segmentEntries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (seen.Add(new CardKey(entry.NormalizedWord, entry.MeaningKey)))
                {
                    entries.Add(new VocabularyPlanScopeEntry(segment.BookId, unitScoped, entry));
                }
            }
        }

        return entries;
    }
}
