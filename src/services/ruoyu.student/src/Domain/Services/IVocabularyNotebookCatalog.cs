using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>One meaning of a word in an enabled Lexarbor book; keys are Lexarbor's own comparison keys.</summary>
public sealed record VocabCatalogMeaning(
    string WordId,
    string Word,
    string WordKey,
    string? PhoneticUk,
    string? PhoneticUs,
    string BookId,
    string BookName,
    string MeaningId,
    string? PartOfSpeech,
    string Meaning,
    string MeaningKey);

public enum VocabSubmissionStatus
{
    Pending,
    Approved,
    Rejected,
}

/// <summary>
/// A Lexarbor meaning submission (ADR-0027). Result fields are set once approved. ReviewComment is the reviewer's
/// reason, which Lexarbor exposes only for a rejection or an approval that changed the definition; null otherwise.
/// </summary>
public sealed record VocabMeaningSubmission(
    string Id,
    VocabSubmissionStatus Status,
    string Word,
    string? PartOfSpeech,
    string Meaning,
    string WordKey,
    string MeaningKey,
    bool DefinitionKept,
    string? ResultBookId,
    string? ResultWordId,
    string? ResultMeaningId,
    string? ResultWord,
    string? ResultPartOfSpeech,
    string? ResultMeaning,
    string? ResultWordKey,
    string? ResultMeaningKey,
    string? ReviewComment = null);

/// <summary>
/// Lexarbor 生词本端口（ADR-0027）：搜索已有释义、提交投稿、批量查询投稿状态。
/// 词库不可用或未配置集成身份时抛 VocabCatalogUnavailableException（503，不改状态）。
/// </summary>
public interface IVocabularyNotebookCatalog
{
    Task<IReadOnlyList<VocabCatalogMeaning>> SearchAsync(string keyword, CancellationToken cancellationToken = default);

    Task<VocabMeaningSubmission> SubmitAsync(string word, string? partOfSpeech, string meaning, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VocabMeaningSubmission>> LookupAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default);
}

/// <summary>
/// 生词本作为新词来源（ADR-0027）：按加入先后返回生词本的全部条目，调用方再按记忆卡过滤未学词义。
/// 实现以尽力方式先同步审核结果；词库不可用时按现有快照返回。
/// Learning waits for approval: only ready items are new-word sources, and a memory card keyed by a pending item
/// is paused until its submission is approved.
/// </summary>
public interface IVocabularyNotebookSource
{
    Task<(VocabularyPlanScopeEntry Location, VocabNotebookFamilySource Source)?> ReadVerifiedFamilyAsync(
        Guid studentId, CardKey key, CancellationToken cancellationToken);

    /// <summary>The student's ready items in the order they were added; pending and rejected items are not learned.</summary>
    Task<IReadOnlyList<VocabularyPlanScopeEntry>> ReadNewWordSourcesAsync(Guid studentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Card keys of the student's pending items after a best-effort sync: these cards are not scheduled for review
    /// until their submission is approved.
    /// </summary>
    Task<IReadOnlySet<CardKey>> ReadPausedCardKeysAsync(Guid studentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The catalog location for a card whose questions so far came from a meaning submission (book ID
    /// VocabNotebook.SubmissionBookId), or null while the card gets no questions. A ready item with the card's key gives
    /// its location; a pending or rejected item gives null. Without an item for the key (the item was removed, or an
    /// approval changed the key), Lexarbor is asked about the submission: an approval that kept the card's key gives
    /// the approved location, anything else null. Lexarbor unavailable throws VocabCatalogUnavailableException.
    /// </summary>
    Task<VocabularyPlanScopeEntry?> ResolveSubmissionCardAsync(
        Guid studentId, CardKey key, string submissionId, CancellationToken cancellationToken = default);
}
