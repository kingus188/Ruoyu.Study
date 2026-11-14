using System.Text;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>One photo as uploaded: its bytes and declared media type. It is passed on and never stored.</summary>
public sealed record VocabPhoto(byte[] Content, string ContentType);

/// <summary>One recognized line and its normalized position (top-left origin, 0..1).</summary>
public sealed record VocabRecognizedLine(string Text, double X0, double Y0, double X1, double Y1);

/// <summary>
/// One block StructaDoc recognized, in reading order: plain text (with its lines), a table as HTML, or a formula as
/// LaTeX. Figures carry no text.
/// </summary>
public sealed record VocabRecognizedBlock(string Type, string? Content, string? ContentFormat, IReadOnlyList<VocabRecognizedLine> Lines);

/// <summary>
/// One vocabulary entry the model read from the recognized text: the text as printed (Recognized) and the entry after
/// evident spelling corrections (Word). One entry per definition, or an empty Meaning for a spelling-only entry.
/// </summary>
public sealed record VocabPhotoEntry(string Recognized, string Word, string? PartOfSpeech, string Meaning);

/// <summary>A printed definition and the existing Lexarbor meanings of the same word the model compares it with.</summary>
public sealed record VocabPhotoMatchQuestion(int Index, string Word, string? PartOfSpeech, string Meaning, IReadOnlyList<VocabCatalogMeaning> Meanings);

/// <summary>Photo text recognition (StructaDoc image recognition). Off, unavailable or timed out → VocabPhotoImportUnavailableException.</summary>
public interface IVocabularyPhotoRecognizer
{
    Task<IReadOnlyList<VocabRecognizedBlock>> RecognizeAsync(VocabPhoto photo, CancellationToken cancellationToken = default);
}

/// <summary>
/// The model check of photo import (ADR-0027). It receives recognized text and catalog meanings only, never the image
/// or a student identity. Off, unavailable, timed out or unreadable → VocabPhotoImportUnavailableException.
/// </summary>
public interface IVocabularyPhotoChecker
{
    /// <summary>Turns recognized text into entries with optional definitions, correcting spelling and dropping non-entries.</summary>
    Task<IReadOnlyList<VocabPhotoEntry>> StructureAsync(IReadOnlyList<VocabRecognizedBlock> blocks, CancellationToken cancellationToken = default);

    /// <summary>
    /// For each question, the meaning ID among its meanings with the same sense as the printed definition, or null
    /// when none clearly has it. Answers for unknown indexes or IDs are ignored by the caller.
    /// </summary>
    Task<IReadOnlyDictionary<int, string?>> MatchAsync(IReadOnlyList<VocabPhotoMatchQuestion> questions, CancellationToken cancellationToken = default);
}

public enum VocabPhotoCandidateState
{
    /// <summary>A catalog meaning matches the printed sense, or there is exactly one catalog sense for a spelling-only entry.</summary>
    Matched,

    /// <summary>The word exists and needs the user to pick a meaning or supply a definition.</summary>
    Choose,

    /// <summary>The word is not in Lexarbor: the user supplies or confirms a definition for review.</summary>
    New,
}

/// <summary>
/// One preview candidate. Recognized is the printed spelling when the model corrected it, otherwise null. MeaningId is
/// the preselected meaning (Matched only); Meanings are the word's existing meanings to choose from. Meaning is empty
/// when the photo provides only the spelling.
/// </summary>
public sealed record VocabPhotoCandidate(
    string Word,
    string? Recognized,
    string? PartOfSpeech,
    string Meaning,
    VocabPhotoCandidateState State,
    string? MeaningId,
    IReadOnlyList<VocabCatalogMeaning> Meanings);

/// <summary>
/// Photo import preview (ADR-0027 "Photo import"): StructaDoc recognizes the photo, the model structures and corrects
/// the text, and each candidate is matched against Lexarbor, preferring an existing meaning with the same sense.
/// Nothing is written: the user confirms candidates through the ordinary notebook additions. The photo is not kept.
/// Any of StructaDoc, the model or Lexarbor unavailable fails the whole preview (503); there is no fallback.
/// </summary>
public sealed class VocabularyPhotoImportService
{
    /// <summary>The largest photo accepted, below StructaDoc's own image bound.</summary>
    public const int MaxPhotoBytes = 20 * 1024 * 1024;

    private const int SearchConcurrency = 4;

    private readonly IStudentProfileRepository _studentRepository;
    private readonly IVocabularyPhotoRecognizer _recognizer;
    private readonly IVocabularyPhotoChecker _checker;
    private readonly IVocabularyNotebookCatalog _catalog;
    private readonly ILogger<VocabularyPhotoImportService>? _logger;

    public VocabularyPhotoImportService(
        IStudentProfileRepository studentRepository,
        IVocabularyPhotoRecognizer recognizer,
        IVocabularyPhotoChecker checker,
        IVocabularyNotebookCatalog catalog,
        ILogger<VocabularyPhotoImportService>? logger = null)
    {
        _studentRepository = studentRepository;
        _recognizer = recognizer;
        _checker = checker;
        _catalog = catalog;
        _logger = logger;
    }

    public async Task<IReadOnlyList<VocabPhotoCandidate>> PreviewAsync(Guid studentId, VocabPhoto photo, CancellationToken cancellationToken = default)
    {
        RequireImage(photo);
        if (!await _studentRepository.ExistsAsync(studentId, cancellationToken).ConfigureAwait(false))
            throw new VocabStudentNotFoundException();

        var blocks = await _recognizer.RecognizeAsync(photo, cancellationToken).ConfigureAwait(false);
        var printed = PrintedText(blocks);
        if (printed.Length == 0) return [];

        var entries = await _checker.StructureAsync(blocks, cancellationToken).ConfigureAwait(false);
        var kept = Ground(entries, printed);
        var meanings = await SearchAsync(kept.Select(entry => entry.Word), cancellationToken).ConfigureAwait(false);

        var questions = kept
            .Select((entry, index) => new VocabPhotoMatchQuestion(index, entry.Word, entry.PartOfSpeech, entry.Meaning, meanings[CatalogKey(entry.Word)]))
            .Where(question => question.Meaning.Length > 0 && question.Meanings.Count > 0)
            .ToList();
        var answers = questions.Count == 0
            ? new Dictionary<int, string?>()
            : await _checker.MatchAsync(questions, cancellationToken).ConfigureAwait(false);

        var candidates = kept.Select((entry, index) =>
        {
            var options = meanings[CatalogKey(entry.Word)];
            var recognized = string.Equals(entry.Recognized, entry.Word, StringComparison.OrdinalIgnoreCase) ? null : entry.Recognized;
            if (options.Count == 0)
                return new VocabPhotoCandidate(entry.Word, recognized, entry.PartOfSpeech, entry.Meaning, VocabPhotoCandidateState.New, null, options);
            // For a spelling-only entry, duplicate senses in different books count as one option for preselection.
            VocabCatalogMeaning? chosen = null;
            if (entry.Meaning.Length == 0 && options.All(option => option.MeaningKey == options[0].MeaningKey))
                chosen = options[0];
            else if (entry.Meaning.Length > 0 && answers.TryGetValue(index, out var id))
                chosen = options.FirstOrDefault(option => option.MeaningId == id);
            return chosen is null
                ? new VocabPhotoCandidate(options[0].Word, recognized, entry.PartOfSpeech, entry.Meaning, VocabPhotoCandidateState.Choose, null, options)
                : new VocabPhotoCandidate(chosen.Word, recognized, entry.PartOfSpeech, entry.Meaning, VocabPhotoCandidateState.Matched, chosen.MeaningId, options);
        }).ToList();
        _logger?.LogInformation(
            "Vocabulary photo preview for student {StudentId}: {Entries} entries from the model, {Candidates} kept, {Matched} matched.",
            studentId, entries.Count, candidates.Count, candidates.Count(candidate => candidate.State == VocabPhotoCandidateState.Matched));
        return candidates;
    }

    /// <summary>A JPEG or PNG by signature, not empty and not above MaxPhotoBytes; otherwise VocabPhotoInvalidException.</summary>
    private static void RequireImage(VocabPhoto photo)
    {
        var bytes = photo.Content;
        if (bytes.Length is 0 or > MaxPhotoBytes) throw new VocabPhotoInvalidException();
        var jpeg = bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        var png = bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        if (!jpeg && !png) throw new VocabPhotoInvalidException();
    }

    /// <summary>
    /// Keep spellings that occur in the recognized text and allow small spelling corrections. An ungrounded definition
    /// leaves a spelling-only entry when the word has no grounded definition. Repeated entries are kept once.
    /// </summary>
    private static List<VocabPhotoEntry> Ground(IReadOnlyList<VocabPhotoEntry> entries, string printed)
    {
        var kept = new List<VocabPhotoEntry>();
        var seen = new HashSet<(string, string)>();
        foreach (var entry in entries)
        {
            var recognized = Collapse(entry.Recognized);
            var word = Collapse(entry.Word);
            var meaning = Collapse(entry.Meaning);
            var pos = string.IsNullOrWhiteSpace(entry.PartOfSpeech) ? null : Collapse(entry.PartOfSpeech);
            if (recognized.Length == 0 || word.Length == 0 || word.Length > VocabNotebook.MaxWordLength) continue;
            var spelled = Compact(recognized);
            if (spelled.Length == 0 || !printed.Contains(spelled, StringComparison.Ordinal)) continue;
            if (Distance(recognized.ToLowerInvariant(), word.ToLowerInvariant()) > Math.Max(2, recognized.Length / 4)) continue;
            if (meaning.Length > VocabNotebook.MaxMeaningLength || (meaning.Length > 0 && !Printed(meaning, printed)))
                meaning = string.Empty;
            if (pos?.Length > VocabNotebook.MaxPartOfSpeechLength) pos = null;
            if (seen.Add((CatalogKey(word), Compact(meaning)))) kept.Add(new VocabPhotoEntry(recognized, word, pos, meaning));
        }

        var wordsWithDefinitions = kept.Where(entry => entry.Meaning.Length > 0)
            .Select(entry => CatalogKey(entry.Word)).ToHashSet(StringComparer.Ordinal);
        return kept.Where(entry => entry.Meaning.Length > 0 || !wordsWithDefinitions.Contains(CatalogKey(entry.Word))).ToList();
    }

    /// <summary>At least 60% of the definition's letters, digits and CJK characters were printed.</summary>
    private static bool Printed(string meaning, string printed)
    {
        var characters = Compact(meaning);
        if (characters.Length == 0) return false;
        var present = characters.Count(character => printed.Contains(character));
        return present * 5 >= characters.Length * 3;
    }

    private async Task<Dictionary<string, IReadOnlyList<VocabCatalogMeaning>>> SearchAsync(IEnumerable<string> words, CancellationToken cancellationToken)
    {
        var keys = words.GroupBy(CatalogKey, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var results = new Dictionary<string, IReadOnlyList<VocabCatalogMeaning>>(StringComparer.Ordinal);
        using var gate = new SemaphoreSlim(SearchConcurrency);
        var searches = keys.Select(async pair =>
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // Lexarbor's search also lists longer words with the same prefix; only the word itself counts.
                var found = await _catalog.SearchAsync(pair.Value, cancellationToken).ConfigureAwait(false);
                return (pair.Key, Meanings: (IReadOnlyList<VocabCatalogMeaning>)found
                    .Where(meaning => meaning.WordKey == pair.Key || CatalogKey(meaning.Word) == pair.Key).ToList());
            }
            finally
            {
                gate.Release();
            }
        }).ToList();
        foreach (var (key, meanings) in await Task.WhenAll(searches).ConfigureAwait(false)) results[key] = meanings;
        return results;
    }

    /// <summary>Lexarbor's catalog key: trimmed, inner whitespace collapsed, ASCII letters lowered.</summary>
    private static string CatalogKey(string word)
    {
        var builder = new StringBuilder(word.Length);
        foreach (var character in Collapse(word)) builder.Append(character is >= 'A' and <= 'Z' ? (char)(character + 32) : character);
        return builder.ToString();
    }

    /// <summary>All recognized text, compacted: tags removed, case folded, whitespace and punctuation dropped.</summary>
    private static string PrintedText(IReadOnlyList<VocabRecognizedBlock> blocks)
    {
        var builder = new StringBuilder();
        foreach (var block in blocks)
        {
            if (block.Content is { } content)
                builder.Append(block.ContentFormat == "html" ? StripTags(content) : content).Append('\n');
            foreach (var line in block.Lines) builder.Append(line.Text).Append('\n');
        }

        return Compact(builder.ToString());
    }

    private static string StripTags(string html)
    {
        var builder = new StringBuilder(html.Length);
        var inTag = false;
        foreach (var character in html)
        {
            if (character == '<') inTag = true;
            else if (character == '>') { inTag = false; builder.Append(' '); }
            else if (!inTag) builder.Append(character);
        }

        return System.Net.WebUtility.HtmlDecode(builder.ToString());
    }

    private static string Collapse(string? text) =>
        string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Normalize(NormalizationForm.FormKC);

    private static string Compact(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormKC))
        {
            if (char.IsLetterOrDigit(character)) builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }

    private static int Distance(string left, string right)
    {
        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];
        for (var j = 0; j <= right.Length; j++) previous[j] = j;
        for (var i = 1; i <= left.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= right.Length; j++)
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (left[i - 1] == right[j - 1] ? 0 : 1));
            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }
}

/// <summary>Not a JPEG or PNG, empty, or larger than VocabularyPhotoImportService.MaxPhotoBytes.</summary>
public sealed class VocabPhotoInvalidException() : Exception("The photo must be one JPEG or PNG image of at most 20 MB.");

/// <summary>Photo import is off, or StructaDoc or the model is unavailable, timed out or answered unreadably.</summary>
public sealed class VocabPhotoImportUnavailableException(string? reason = null)
    : Exception(reason ?? "Photo import is temporarily unavailable.");
