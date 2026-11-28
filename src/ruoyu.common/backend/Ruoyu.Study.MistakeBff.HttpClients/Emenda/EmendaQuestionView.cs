namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaQuestionView(EmendaQuestion Question, Guid? ItemId, bool ItemDeleted, List<EmendaCrop> Images)
{
    private readonly bool legacyIncludedByRequest;
    public bool IncludedByRequest
    {
        get => Question.IncludedByRequest || legacyIncludedByRequest;
        init => legacyIncludedByRequest = value;
    }
}
