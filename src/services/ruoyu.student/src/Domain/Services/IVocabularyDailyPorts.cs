using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>
/// A meaning-level entry ordered by scope unit (plan unitIds or ascending book unit
/// number), section (unsectioned/other, A, B), then Lexarbor return order (IKKT3Y).
/// Whole-book entries without a unit come last. UnitId is the selected in-scope position.
/// </summary>
public sealed record VocabularyScopeEntry(
    string WordId,
    string NormalizedWord,
    string MeaningId,
    string MeaningKey,
    string? UnitId);

/// <summary>
/// 范围词条读取端口（IKKT4V）：实现负责访问词库（Lexarbor）并按上述顺序返回全部范围内词条。
/// 词库不可用（含书/单元读取失败）抛 VocabCatalogUnavailableException。
/// </summary>
public interface IVocabularyScopeEntryReader
{
    Task<IReadOnlyList<VocabularyScopeEntry>> ReadOrderedScopeEntriesAsync(
        string bookId, IReadOnlyList<string>? unitIds, CancellationToken cancellationToken = default);
}

/// <summary>出题请求（词库侧字段）。SameEntryKind=true 时未分类词条按单词处理（词库侧行为）。</summary>
public sealed record VocabQuestionSpec(
    string WordId,
    string BookId,
    string MeaningId,
    string? UnitId,
    VocabQuestionDirection Direction)
{
    public bool ChineseToEnglish => Direction is VocabQuestionDirection.ChineseToEnglish or VocabQuestionDirection.FillLetters;
}

/// <summary>Catalog prompt and options; correctness stays server-side to save the choice ID or answer word.</summary>
public sealed record VocabGeneratedQuestion(string Prompt, IReadOnlyList<VocabGeneratedOption> Options);

public sealed record VocabGeneratedOption(string Text, bool IsCorrect);

/// <summary>
/// 出题端口（IKKT4V）：实现调用 Lexarbor 单题接口。返回 null 表示目标不可用
/// （词/词义/单元 404 或单元内候选不足 422）——调用方按“带 unitId 重试一次→跳过”处理；
/// 词库不可用抛 VocabCatalogUnavailableException（503，不改状态）。
/// Lexarbor 响应中的 isCorrect 只经由本端口进入服务端落库，不出领域层。
/// </summary>
public interface IVocabularyQuestionGenerator
{
    Task<VocabGeneratedQuestion?> CreateAsync(VocabQuestionSpec spec, CancellationToken cancellationToken = default);
}
