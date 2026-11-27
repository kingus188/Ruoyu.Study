namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaQuestionView(EmendaQuestion Question, Guid? ItemId, bool ItemDeleted, List<EmendaCrop> Images)
{
    public bool IncludedByRequest { get; init; }
}
