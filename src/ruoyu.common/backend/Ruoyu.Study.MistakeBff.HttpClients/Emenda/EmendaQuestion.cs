namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaQuestion(Guid Id, string? QuestionNumber, int Subject, string Statement, string? StudentAnswer, string ReferenceAnswer, string Explanation, string Outcome, string Evidence, List<EmendaRegion> Regions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Grade { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IncludedByRequest { get; init; }

    /// <summary>
    /// A mistake by judgment: incorrect, or unknown when the model could not judge it. Emenda collects both as ordinary
    /// pending mistakes, which a person confirms or removes; a correct answer is a mistake only when collected on request.
    /// A method, not a property: wire validation requires every property to be present upstream.
    /// </summary>
    public bool IsJudgedMistake() => Outcome is "incorrect" or "unknown";
}
