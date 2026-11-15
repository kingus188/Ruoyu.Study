using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

public sealed class VocabularyFamilyService(IVocabularyWordListRepository words, IVocabNotebookRepository items,
    IVocabularyFamilyCatalog catalog, VocabularyMemoryService memory, VocabularyNotebookService notebook, TimeProvider clock)
{
    public async Task<VocabularyFamilySources> SourcesAsync(Guid studentId, VocabNotebookActor actor,
        string? query, int page, int size, CancellationToken cancellationToken)
    {
        if (!VocabularyWordListService.ValidQuery(query) || !VocabularyErrorProneService.ValidPaging(page, size))
            throw new VocabNotebookInvalidException();
        var filter = query?.Trim();
        var source = await ReadSourcesAsync(studentId, actor, filter, exact: false, cancellationToken).ConfigureAwait(false);
        var pageRows = source.Eligible.Skip((page - 1) * size).Take(size).ToArray();
        if (pageRows.Length == 0) return new(page, size, source.Eligible.Count, []);
        var ids = pageRows.Select(word => word.WordId).Distinct(StringComparer.Ordinal).ToArray();
        var families = await catalog.LookupFamiliesAsync(ids, cancellationToken).ConfigureAwait(false);
        var notebookItems = await items.ListAsync(studentId, cancellationToken).ConfigureAwait(false);
        var result = pageRows.Select(word =>
        {
            var candidates = BuildCandidates(word, families[word.WordId], source.Learned, notebookItems);
            var addable = candidates.Where(candidate => candidate.Status == "addable").Select(candidate => candidate.WordKey)
                .Distinct(StringComparer.Ordinal).Count();
            return new VocabularyFamilySourceSummary(word.Key, word.Word, word.LastReviewedAt, addable);
        }).ToList();
        return new(page, size, source.Eligible.Count, result);
    }

    public async Task<VocabularyFamilyCandidates> CandidatesAsync(Guid studentId, VocabNotebookActor actor,
        string wordKey, CancellationToken cancellationToken)
    {
        var source = await ReadSourcesAsync(studentId, actor, Required(wordKey), exact: true, cancellationToken).ConfigureAwait(false);
        var word = source.Eligible.SingleOrDefault() ?? throw new VocabularyFamilySourceForbiddenException();
        var relations = await catalog.GetFamilyAsync(word.WordId, cancellationToken).ConfigureAwait(false);
        var notebookItems = await items.ListAsync(studentId, cancellationToken).ConfigureAwait(false);
        var candidates = BuildCandidates(word, relations, source.Learned, notebookItems);
        return new(word.Key, word.Word, candidates.Where(candidate => candidate.IsDerived).ToArray(),
            candidates.Where(candidate => !candidate.IsDerived).ToArray());
    }

    public async Task<IReadOnlyList<VocabularyFamilyAddResult>> AddAsync(Guid studentId, VocabNotebookActor actor,
        string? sourceWordKey, IReadOnlyList<VocabularyFamilySelection?>? selections, CancellationToken cancellationToken)
    {
        if (selections is null || selections.Count is < 1 or > 20
            || selections.Any(selection => selection is null || !ValidId(selection.RelationId) || !ValidId(selection.MeaningId)))
            throw new VocabNotebookInvalidException();

        var source = await ReadSourcesAsync(studentId, actor, Required(sourceWordKey), exact: true, cancellationToken).ConfigureAwait(false);
        var word = source.Eligible.SingleOrDefault() ?? throw new VocabularyFamilySourceForbiddenException();
        var relations = (await catalog.GetFamilyAsync(word.WordId, cancellationToken).ConfigureAwait(false))
            .ToDictionary(relation => relation.RelationId, StringComparer.Ordinal);
        var results = new List<VocabularyFamilyAddResult>(selections.Count);
        var acceptedWords = new HashSet<string>(StringComparer.Ordinal);
        foreach (var selection in selections.OfType<VocabularyFamilySelection>())
        {
            var status = "invalid-relation";
            if (relations.TryGetValue(selection.RelationId!, out var relation) && relation.WordKey != word.Key)
            {
                var meaning = relation.Meanings.FirstOrDefault(item => item.MeaningId == selection.MeaningId);
                status = meaning is null ? "invalid-meaning" : "in-notebook";
                if (meaning is not null && !acceptedWords.Contains(relation.WordKey))
                {
                    var link = new VocabNotebookFamilySource(word.Key, word.Word, word.WordId, relation.Type, relation.Direction);
                    status = await notebook.AddFamilyAsync(studentId, actor, meaning, link, cancellationToken).ConfigureAwait(false);
                    if (status is "added" or "linked") acceptedWords.Add(relation.WordKey);
                }
            }
            results.Add(new(selection.RelationId!, selection.MeaningId!, status));
        }
        return results;
    }

    private async Task<SourceSnapshot> ReadSourcesAsync(Guid studentId, VocabNotebookActor actor, string? query, bool exact,
        CancellationToken cancellationToken)
    {
        await using var snapshot = await words.OpenAsync(studentId, cancellationToken).ConfigureAwait(false);
        if (!snapshot.StudentExists) throw new VocabStudentNotFoundException();
        var cards = await snapshot.ReadCardsAsync(cancellationToken).ConfigureAwait(false);
        var learned = cards.Select(card => card.WordKey).ToHashSet(StringComparer.Ordinal);
        var eligible = cards.GroupBy(card => card.WordKey, StringComparer.Ordinal)
            .Where(group => (string.IsNullOrEmpty(query) || (exact ? group.Key == query : group.Key.Contains(query, StringComparison.OrdinalIgnoreCase)))
                && (actor.Type == VocabNotebookActorType.Teacher || group.Any(card =>
                    memory.GetStage(new MemoryCardModel { StudentId = studentId, WordKey = card.WordKey,
                        MeaningKey = card.MeaningKey, Stability = card.Stability }) >= MemoryStage.Familiar)))
            .ToArray();
        var keys = eligible.SelectMany(group => group.Select(card => new CardKey(card.WordKey, card.MeaningKey))).ToArray();
        var displays = await snapshot.ReadSnapshotsAsync(keys, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        var sources = new List<Source>(eligible.Length);
        foreach (var group in eligible)
        {
            var available = group.OrderByDescending(card => card.LastReviewedAt).ThenBy(card => card.MeaningKey, StringComparer.Ordinal)
                .Select(card => displays.GetValueOrDefault(new(card.WordKey, card.MeaningKey)))
                .Where(display => display?.BookId != VocabNotebook.SubmissionBookId && !string.IsNullOrWhiteSpace(display?.WordId)
                    && !string.IsNullOrWhiteSpace(display.MeaningId))
                .ToArray();
            if (available.FirstOrDefault() is not { } latest) continue;
            var (displayWord, _, _) = VocabularyCardDisplay.Read(group.Key, group.First().MeaningKey, latest);
            var meaningIds = available.Where(display => display!.WordId == latest.WordId)
                .Select(display => display!.MeaningId!).ToHashSet(StringComparer.Ordinal);
            sources.Add(new(group.Key, displayWord, latest.WordId!, group.Max(card => card.LastReviewedAt), meaningIds));
        }
        return new(sources.OrderByDescending(word => word.LastReviewedAt).ThenBy(word => word.Key, StringComparer.Ordinal).ToArray(), learned);
    }

    private static IReadOnlyList<VocabularyFamilyCandidate> BuildCandidates(Source source, IReadOnlyList<VocabularyFamilyRelation> relations,
        IReadOnlySet<string> learned, IReadOnlyList<VocabNotebookItemModel> notebookItems)
    {
        var byKey = notebookItems.ToDictionary(item => item.Key);
        var familyWords = notebookItems.Where(item => item.FamilyOnly).Select(item => item.WordKey).ToHashSet(StringComparer.Ordinal);
        return relations.Where(relation => relation.WordKey != source.Key).Select(relation =>
        {
            var meanings = relation.Meanings.Select(meaning =>
            {
                var existing = byKey.GetValueOrDefault(new(meaning.WordKey, meaning.MeaningKey));
                var canSelect = !learned.Contains(relation.WordKey) && existing?.FamilySource is null
                    && (existing is not null || !familyWords.Contains(relation.WordKey));
                return new VocabularyFamilyMeaning(meaning.MeaningId, meaning.PartOfSpeech, meaning.Meaning, meaning.BookName,
                    existing is not null, canSelect);
            }).ToArray();
            var hint = relation.Direction == "outgoing" ? relation.TargetMeaningId : relation.SourceMeaningId;
            var sourceHint = relation.Direction == "outgoing" ? relation.SourceMeaningId : relation.TargetMeaningId;
            var matched = meanings.Where(meaning => PosMatches(relation.Type, meaning.PartOfSpeech)).Take(2).ToArray();
            var preferred = meanings.Any(meaning => meaning.MeaningId == hint) ? hint : matched.Length == 1 ? matched[0].MeaningId : null;
            var status = learned.Contains(relation.WordKey) ? "learned"
                : meanings.Any(meaning => meaning.InNotebook) || familyWords.Contains(relation.WordKey) ? "in-notebook"
                : meanings.Length == 0 ? "unavailable" : "addable";
            return new VocabularyFamilyCandidate(relation.RelationId, relation.Type, relation.Direction, relation.UsageNote,
                relation.Word, relation.WordKey, status, preferred, sourceHint is not null && source.MeaningIds.Contains(sourceHint), meanings);
        }).ToArray();
    }

    private static bool PosMatches(string relationType, string? partOfSpeech) => (relationType, partOfSpeech?.Trim().ToLowerInvariant()) switch
    {
        ("derived_noun" or "plural", "n." or "n" or "noun") => true,
        ("derived_verb" or "past_tense" or "past_participle" or "ing_form" or "third_person_singular",
            "v." or "v" or "verb" or "vt." or "vt" or "vi." or "vi") => true,
        ("derived_adjective" or "comparative" or "superlative", "adj." or "adj" or "adjective") => true,
        ("derived_adverb" or "comparative" or "superlative", "adv." or "adv" or "adverb") => true,
        _ => false,
    };

    private static string Required(string? wordKey) =>
        !string.IsNullOrWhiteSpace(wordKey) && wordKey.Length <= VocabNotebook.MaxWordLength && !wordKey.Contains('\0')
            ? wordKey : throw new VocabNotebookInvalidException();

    private static bool ValidId(string? id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 128 && !id.Contains('\0');

    private sealed record Source(string Key, string Word, string WordId, DateTimeOffset LastReviewedAt, IReadOnlySet<string> MeaningIds);
    private sealed record SourceSnapshot(IReadOnlyList<Source> Eligible, IReadOnlySet<string> Learned);
}

public sealed class VocabularyFamilySourceForbiddenException : Exception
{
    public VocabularyFamilySourceForbiddenException() : base("This word is not eligible for family expansion.") { }
}
