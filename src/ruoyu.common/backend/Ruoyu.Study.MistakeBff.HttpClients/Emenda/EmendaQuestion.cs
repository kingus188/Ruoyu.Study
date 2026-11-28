namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaQuestion(Guid Id, string? QuestionNumber, int Subject, string Statement, string? StudentAnswer, string ReferenceAnswer, string Explanation, string Outcome, string Evidence, List<EmendaRegion> Regions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IncludedByRequest { get; init; }
}
