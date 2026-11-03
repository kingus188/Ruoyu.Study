namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// Whether a notebook item points at a catalog meaning, at a meaning submission still under review,
/// or at a submission Lexarbor rejected. A rejected item stays in the notebook with the reason and is not learned.
/// </summary>
public enum VocabNotebookItemStatus : short
{
    Ready = 1,
    Pending = 2,
    Rejected = 3,
}

/// <summary>Who added a notebook item; only a teacher can remove an item a teacher added (ADR-0027).</summary>
public enum VocabNotebookActorType : short
{
    Student = 1,
    Teacher = 2,
}

public sealed record VocabNotebookActor(VocabNotebookActorType Type, Guid? TeacherId)
{
    public static VocabNotebookActor AsStudent() => new(VocabNotebookActorType.Student, null);

    public static VocabNotebookActor AsTeacher(Guid teacherId) => new(VocabNotebookActorType.Teacher, teacherId);
}

/// <summary>
/// A notebook item (ADR-0027): one meaning of one Student, keyed like a Memory Card by (word_key, meaning_key).
/// Ready points at a Lexarbor meaning (book/word/meaning ID); Pending points at a meaning submission under review
/// (SubmissionId); Rejected keeps the rejected submission's ID and Lexarbor's reason (ReviewComment).
/// Word / PartOfSpeech / Meaning are a display snapshot that stays readable while the catalog is unavailable.
/// </summary>
public sealed class VocabNotebookItemModel
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string WordKey { get; set; } = string.Empty;
    public string MeaningKey { get; set; } = string.Empty;
    public string Word { get; set; } = string.Empty;
    public string? PartOfSpeech { get; set; }
    public string Meaning { get; set; } = string.Empty;
    public VocabNotebookItemStatus Status { get; set; }
    public string? BookId { get; set; }
    public string? WordId { get; set; }
    public string? MeaningId { get; set; }
    public string? SubmissionId { get; set; }

    /// <summary>Lexarbor's reason for a rejected submission; null on other items or when no reason was given.</summary>
    public string? ReviewComment { get; set; }

    public VocabNotebookActorType AddedBy { get; set; }
    public Guid? AddedByTeacherId { get; set; }
    public DateTimeOffset AddedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public CardKey Key => new(WordKey, MeaningKey);
}

/// <summary>An item as a reader sees it: Learned means the student already holds a memory card for it.</summary>
public sealed record VocabNotebookEntry(VocabNotebookItemModel Item, bool Learned);

public static class VocabNotebook
{
    /// <summary>
    /// Saved in place of a Lexarbor book ID for a meaning still under review: questions about it are
    /// generated from the submission, and it has no pronunciation until approved.
    /// </summary>
    public const string SubmissionBookId = "lexarbor-submission";

    public const int MaxWordLength = 100;
    public const int MaxMeaningLength = 500;
    public const int MaxPartOfSpeechLength = 32;

    /// <summary>Lexarbor's documented maximum for a review comment; a longer value is cut to this length.</summary>
    public const int MaxReviewCommentLength = 500;
}
