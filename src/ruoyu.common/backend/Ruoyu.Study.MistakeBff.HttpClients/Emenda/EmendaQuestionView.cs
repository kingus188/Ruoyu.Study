namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaQuestionView(EmendaQuestion Question, Guid? ItemId, bool ItemDeleted, List<EmendaCrop> Images)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EmendaPrimaryImage? PrimaryImage { get; init; }

    private readonly bool legacyIncludedByRequest;
    public bool IncludedByRequest
    {
        get => Question.IncludedByRequest || legacyIncludedByRequest;
        init => legacyIncludedByRequest = value;
    }
}
