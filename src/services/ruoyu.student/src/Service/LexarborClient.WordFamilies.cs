using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

public sealed partial class LexarborClient : IVocabularyFamilyCatalog
{
    public async Task<IReadOnlyList<VocabularyFamilyRelation>> GetFamilyAsync(string wordId, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, FamilyUrl($"api/vocabulary/{EscapeSegment(wordId)}/relations"));
        var data = await ReadFamilyAsync<FamilyResult>(request, allowMissingWord: true, cancellationToken).ConfigureAwait(false);
        return data is null ? [] : ReadRelations(wordId, data);
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<VocabularyFamilyRelation>>> LookupFamiliesAsync(
        IReadOnlyList<string> wordIds, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, FamilyUrl("api/vocabulary/relations/lookup"))
        {
            Content = JsonContent.Create(new { wordIds }),
        };
        var data = await ReadFamilyAsync<FamilyBatch>(request, allowMissingWord: false, cancellationToken).ConfigureAwait(false);
        if (data?.Items is not { } items || items.Count != wordIds.Count) throw new VocabCatalogUnavailableException();

        var results = new Dictionary<string, IReadOnlyList<VocabularyFamilyRelation>>(StringComparer.Ordinal);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item?.Found is null || item.WordId != wordIds[i] || item.Items is null || (!item.Found.Value && item.Items.Count != 0))
                throw new VocabCatalogUnavailableException();
            results.Add(wordIds[i], ReadRelations(wordIds[i], item));
        }
        return results;
    }

    private string FamilyUrl(string relativeUrl)
    {
        var baseUrl = GetBaseUrl();
        if (baseUrl.Length == 0) throw new VocabCatalogUnavailableException();
        return baseUrl + "/" + relativeUrl;
    }

    private async Task<T?> ReadFamilyAsync<T>(HttpRequestMessage request, bool allowMissingWord, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (allowMissingWord && response.StatusCode == HttpStatusCode.NotFound)
            {
                var missing = await response.Content.ReadFromJsonAsync<FamilyEnvelope<T>>(ReadJsonOptions, cancellationToken).ConfigureAwait(false);
                if (missing is { Success: false, Message: "Vocabulary word was not found." }) return null;
            }
            if (response.IsSuccessStatusCode)
            {
                var envelope = await response.Content.ReadFromJsonAsync<FamilyEnvelope<T>>(ReadJsonOptions, cancellationToken).ConfigureAwait(false);
                if (envelope is { Success: true, Data: { } data }) return data;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
        catch (HttpRequestException) { }
        catch (JsonException) { }
        catch (NotSupportedException) { }

        throw new VocabCatalogUnavailableException();
    }

    private static IReadOnlyList<VocabularyFamilyRelation> ReadRelations(string wordId, FamilyResult data)
    {
        if (data.WordId != wordId || data.Items is null) throw new VocabCatalogUnavailableException();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var relations = new List<VocabularyFamilyRelation>(data.Items.Count);
        foreach (var item in data.Items)
        {
            if (item?.RelationId is not { } id || string.IsNullOrWhiteSpace(id) || !seen.Add(id)
                || !VocabularyFamilyRelation.ValidType(item.Type) || item.Direction is not ("incoming" or "outgoing")
                || item.Word is not { } word || string.IsNullOrWhiteSpace(word.WordId) || string.IsNullOrWhiteSpace(word.Word)
                || string.IsNullOrWhiteSpace(word.NormalizedWord) || item.Meanings is null)
                throw new VocabCatalogUnavailableException();
            var meanings = item.Meanings.Select(meaning =>
            {
                if (meaning is null || string.IsNullOrWhiteSpace(meaning.BookId) || string.IsNullOrWhiteSpace(meaning.BookName)
                    || string.IsNullOrWhiteSpace(meaning.MeaningId) || string.IsNullOrWhiteSpace(meaning.Meaning)
                    || string.IsNullOrWhiteSpace(meaning.MeaningKey))
                    throw new VocabCatalogUnavailableException();
                return new VocabCatalogMeaning(word.WordId!, word.Word!, word.NormalizedWord!, null, null, meaning.BookId,
                    meaning.BookName, meaning.MeaningId, meaning.PartOfSpeech, meaning.Meaning, meaning.MeaningKey);
            }).ToArray();
            relations.Add(new(id, item.Type!, item.Direction, item.UsageNote, word.Word, word.NormalizedWord, meanings,
                item.SourceMeaningId, item.TargetMeaningId));
        }
        return relations;
    }

    private sealed record FamilyEnvelope<T>(bool? Success, T? Data, string? Message);
    private sealed record FamilyBatch(List<FamilyResult?>? Items);
    private sealed record FamilyResult(string? WordId, bool? Found, List<FamilyRelation?>? Items);
    private sealed record FamilyRelation(string? RelationId, string? Type, string? Direction, string? UsageNote,
        FamilyWord? Word, List<FamilyMeaning?>? Meanings, string? SourceMeaningId, string? TargetMeaningId);
    private sealed record FamilyWord(string? WordId, string? Word, string? NormalizedWord);
    private sealed record FamilyMeaning(string? BookId, string? BookName, string? MeaningId, string? PartOfSpeech,
        string? Meaning, string? MeaningKey);
}
