using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Domain.Models;

public sealed record VocabularyFamilyRelation(string RelationId, string Type, string Direction, string? UsageNote,
    string Word, string WordKey, IReadOnlyList<VocabCatalogMeaning> Meanings, string? SourceMeaningId, string? TargetMeaningId)
{
    public bool IsDerived => Type is "derived_noun" or "derived_verb" or "derived_adjective" or "derived_adverb";

    public static bool ValidType(string? type) => type is "derived_noun" or "derived_verb" or "derived_adjective" or "derived_adverb"
        or "past_tense" or "past_participle" or "ing_form" or "third_person_singular" or "plural" or "comparative" or "superlative";
}
