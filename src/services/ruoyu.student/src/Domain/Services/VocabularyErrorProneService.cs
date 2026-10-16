using System.Text.Json;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

public sealed class VocabularyErrorProneService(IVocabularyErrorProneRepository repository,
    VocabularyMemoryService memory, IOptions<VocabularyErrorProneOptions> options, TimeProvider clock)
{
    public static bool ValidPaging(int page, int size) => page >= 1 && size is >= 1 and <= 100 && (long)(page - 1) * size <= int.MaxValue;

    public async Task<VocabularyErrorProne?> GetAsync(Guid studentId, int page = 1, int size = 20, CancellationToken cancellationToken = default)
    {
        if (studentId == Guid.Empty) throw new ArgumentException("Student id is required.", nameof(studentId));
        if (!ValidPaging(page, size)) throw new ArgumentException("Paging is invalid.", nameof(page));
        cancellationToken.ThrowIfCancellationRequested();
        var now = clock.GetUtcNow().ToUniversalTime();
        var config = options.Value;
        var start = now.AddDays(-config.WindowDays);
        await using var snapshot = await repository.OpenAsync(studentId, cancellationToken).ConfigureAwait(false);
        if (!snapshot.StudentExists) return null;
        var coverage = await snapshot.ReadCoverageAsync(now, start, cancellationToken).ConfigureAwait(false);
        var rows = await snapshot.ReadCardsAsync(now, start, cancellationToken).ConfigureAwait(false);
        var eligible = new List<VocabularyErrorProneRow>();
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (memory.GetStage(new MemoryCardModel { StudentId = studentId, WordKey = row.WordKey, MeaningKey = row.MeaningKey, Stability = row.Stability }) == MemoryStage.Mastered) continue;
            if (HighError(row, config) || row.RecordedForgetCount >= config.MinimumForgetCount) eligible.Add(row);
        }
        var ordered = eligible.OrderByDescending(row => Rate(row.ErrorCount, row.AttemptCount))
            .ThenByDescending(row => row.ErrorCount).ThenBy(row => row.WordKey, StringComparer.Ordinal)
            .ThenBy(row => row.MeaningKey, StringComparer.Ordinal);
        var pageRows = ordered.Skip((page - 1) * size).Take(size).ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        var displays = pageRows.Length == 0 ? new Dictionary<CardKey, VocabularyErrorProneDisplay>() :
            await snapshot.ReadSnapshotsAsync(pageRows.Select(row => new CardKey(row.WordKey, row.MeaningKey)).ToArray(),
                now, cancellationToken).ConfigureAwait(false);
        var items = new List<VocabularyErrorProneItem>();
        foreach (var projection in pageRows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = displays.TryGetValue(new CardKey(projection.WordKey, projection.MeaningKey), out var display)
                ? projection with { SnapshotDirection = display.Direction, Prompt = display.Prompt,
                    OptionsSnapshot = display.OptionsSnapshot, CorrectOptionId = display.CorrectOptionId, AnswerWord = display.AnswerWord } : projection;
            var (word, meaning, incomplete) = ReadDisplay(row);
            var insufficient = row.Coverage.IsInsufficient(start);
            var reasons = new List<string>();
            if (HighError(row, config)) reasons.Add("high-error-rate");
            if (row.RecordedForgetCount >= config.MinimumForgetCount) reasons.Add("recorded-forgetting");
            items.Add(new(row.WordKey, row.MeaningKey, word, meaning, incomplete, row.AttemptCount, row.ErrorCount,
                Rate(row.ErrorCount, row.AttemptCount), Direction(row.EnglishAttempts, row.EnglishErrors),
                Direction(row.ChineseAttempts, row.ChineseErrors), Direction(row.FillAttempts, row.FillErrors), row.LastAnsweredAt, row.RecordedForgetCount,
                insufficient ? null : row.RecordedForgetCount, row.Coverage.StateCoverageStart, row.Coverage.AnswerCoverageStart,
                row.Coverage.KnownStateLogCount, row.Coverage.UnknownStateLogCount, insufficient, reasons));
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new(studentId, now, start, now, page, size, eligible.Count,
            new(config.WindowDays, config.MinimumAttempts, config.ErrorRateThreshold, config.MinimumForgetCount),
            coverage.StateCoverageStart, coverage.AnswerCoverageStart, coverage.KnownStateLogCount,
            coverage.UnknownStateLogCount, coverage.IsInsufficient(start), items);
    }

    private static bool HighError(VocabularyErrorProneRow row, VocabularyErrorProneOptions config) =>
        row.AttemptCount >= config.MinimumAttempts && (double)row.ErrorCount / row.AttemptCount >= config.ErrorRateThreshold;
    private static double? Rate(long errors, long attempts) => attempts == 0 ? null : (double)errors / attempts;
    private static VocabularyErrorProneItem.Direction Direction(long attempts, long errors) => new(attempts, errors,
        attempts == 0 ? null : (double)(attempts - errors) / attempts);

    private static (string Word, string Meaning, bool Incomplete) ReadDisplay(VocabularyErrorProneRow row)
    {
        if (row.SnapshotDirection == 3)
            return !string.IsNullOrWhiteSpace(row.AnswerWord) && !string.IsNullOrWhiteSpace(row.Prompt)
                ? (row.AnswerWord, row.Prompt, false) : (row.WordKey, row.MeaningKey, true);
        if (row.SnapshotDirection is not (1 or 2) || string.IsNullOrWhiteSpace(row.Prompt) || row.CorrectOptionId is null || row.OptionsSnapshot is null)
            return (row.WordKey, row.MeaningKey, true);
        try
        {
            using var document = JsonDocument.Parse(row.OptionsSnapshot);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return (row.WordKey, row.MeaningKey, true);
            string? answer = null;
            foreach (var option in document.RootElement.EnumerateArray())
            {
                if (option.ValueKind != JsonValueKind.Object || !option.TryGetProperty("optionId", out var id) ||
                    id.ValueKind != JsonValueKind.String || !id.TryGetGuid(out var value) || value != row.CorrectOptionId) continue;
                if (answer is not null || !option.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.String)
                    return (row.WordKey, row.MeaningKey, true);
                answer = text.GetString();
            }
            if (string.IsNullOrWhiteSpace(answer)) return (row.WordKey, row.MeaningKey, true);
            return row.SnapshotDirection == 1 ? (row.Prompt, answer, false) : (answer, row.Prompt, false);
        }
        catch (JsonException) { return (row.WordKey, row.MeaningKey, true); }
    }
}
