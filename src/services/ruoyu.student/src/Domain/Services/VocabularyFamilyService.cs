using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

public sealed class VocabularyFamilyService(IVocabularyWordListRepository words, IVocabNotebookRepository items,
    IVocabularyFamilyCatalog catalog, VocabularyMemoryService memory, VocabularyNotebookService notebook, TimeProvider clock)
{
    private const int MaxFamilyLookupItems = 100;
    private const int MaxConcurrentFamilyLookups = 4;

    public async Task<VocabularyFamilySources> SourcesAsync(Guid studentId, VocabNotebookActor actor,
        string? query, int page, int size, CancellationToken cancellationToken)
    {
        if (!VocabularyWordListService.ValidQuery(query) || !VocabularyErrorProneService.ValidPaging(page, size))
            throw new VocabNotebookInvalidException();
        var filter = query?.Trim();
        var source = await ReadSourcesAsync(studentId, actor, filter, exact: false, cancellationToken).ConfigureAwait(false);
        if (source.Eligible.Count == 0) return new(page, size, 0, []);

        var notebookItems = await items.ListAsync(studentId, cancellationToken).ConfigureAwait(false);
        var availability = new CandidateAvailability(source.Learned, notebookItems);
        var offset = (page - 1) * size;
        var total = 0;
        var result = new List<VocabularyFamilySourceSummary>(size);
        foreach (var wave in source.Eligible.Chunk(MaxFamilyLookupItems).Chunk(MaxConcurrentFamilyLookups))
        {
            var lookups = await Task.WhenAll(wave.Select(async batch =>
            {
                var ids = batch.Select(word => word.WordId).Distinct(StringComparer.Ordinal).ToArray();
                var families = await catalog.LookupFamiliesAsync(ids, cancellationToken).ConfigureAwait(false);
                return batch.Select(word => (Word: word, Relations: families[word.WordId]));
            })).ConfigureAwait(false);
            foreach (var (word, relations) in lookups.SelectMany(batch => batch))
            {
                var addable = relations
                    .Where(relation => relation.WordKey != word.Key && relation.Meanings.Any(meaning =>
                        availability.CanSelect(relation.WordKey, availability.FindItem(meaning))))
                    .Select(relation => relation.WordKey).Distinct(StringComparer.Ordinal).Count();
                if (addable == 0) continue;
                if (total >= offset && result.Count < size)
                    result.Add(new(word.Key, word.Word, word.LastReviewedAt, addable));
                total++;
            }
        }
        return new(page, size, total, result);
    }

    public async Task<VocabularyFamilyCandidates> CandidatesAsync(Guid studentId, VocabNotebookActor actor,
        string wordKey, CancellationToken cancellationToken)
    {
        var source = await ReadSourcesAsync(studentId, actor, Required(wordKey), exact: true, cancellationToken).ConfigureAwait(false);
        var word = source.Eligible.SingleOrDefault() ?? throw new VocabularyFamilySourceForbiddenException();
        var relations = await catalog.GetFamilyAsync(word.WordId, cancellationToken).ConfigureAwait(false);
        var notebookItems = await items.ListAsync(studentId, cancellationToken).ConfigureAwait(false);
        var candidates = BuildCandidates(word, relations, new CandidateAvailability(source.Learned, notebookItems));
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
        CandidateAvailability availability)
    {
        return relations.Where(relation => relation.WordKey != source.Key).Select(relation =>
        {
            var meanings = relation.Meanings.Select(meaning =>
            {
                var existing = availability.FindItem(meaning);
                return new VocabularyFamilyMeaning(meaning.MeaningId, meaning.PartOfSpeech, meaning.Meaning, meaning.BookName,
                    existing is not null, availability.CanSelect(relation.WordKey, existing));
            }).ToArray();
            var hint = relation.Direction == "outgoing" ? relation.TargetMeaningId : relation.SourceMeaningId;
            var sourceHint = relation.Direction == "outgoing" ? relation.SourceMeaningId : relation.TargetMeaningId;
            var matched = meanings.Where(meaning => PosMatches(relation.Type, meaning.PartOfSpeech)).Take(2).ToArray();
            var preferred = meanings.Any(meaning => meaning.MeaningId == hint) ? hint : matched.Length == 1 ? matched[0].MeaningId : null;
            var status = availability.IsLearned(relation.WordKey) ? "learned"
                : meanings.Any(meaning => meaning.InNotebook) || availability.HasFamilyItem(relation.WordKey) ? "in-notebook"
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

    private sealed class CandidateAvailability(IReadOnlySet<string> learned, IReadOnlyList<VocabNotebookItemModel> notebookItems)
    {
        private readonly Dictionary<CardKey, VocabNotebookItemModel> _byKey = notebookItems.ToDictionary(item => item.Key);
        private readonly HashSet<string> _familyWords = notebookItems.Where(item => item.FamilyOnly)
            .Select(item => item.WordKey).ToHashSet(StringComparer.Ordinal);

        public VocabNotebookItemModel? FindItem(VocabCatalogMeaning meaning) => _byKey.GetValueOrDefault(new(meaning.WordKey, meaning.MeaningKey));
        public bool IsLearned(string wordKey) => learned.Contains(wordKey);
        public bool HasFamilyItem(string wordKey) => _familyWords.Contains(wordKey);
        public bool CanSelect(string wordKey, VocabNotebookItemModel? existing) => !IsLearned(wordKey) && existing?.FamilySource is null
            && (existing is not null || !HasFamilyItem(wordKey));
    }

    private sealed record Source(string Key, string Word, string WordId, DateTimeOffset LastReviewedAt, IReadOnlySet<string> MeaningIds);
    private sealed record SourceSnapshot(IReadOnlyList<Source> Eligible, IReadOnlySet<string> Learned);
}

public sealed class VocabularyFamilySourceForbiddenException : Exception
{
    public VocabularyFamilySourceForbiddenException() : base("This word is not eligible for family expansion.") { }
}
