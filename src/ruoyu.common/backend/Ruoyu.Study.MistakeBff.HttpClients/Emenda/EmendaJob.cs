namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaJob(Guid Id, string StudentId, int Grade, string Status, int Version, string? ErrorCode, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, List<EmendaSource> Sources, List<EmendaQuestionView> Questions)
{
    internal bool HadRemoval { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EmendaReviewProgress? ReviewProgress { get; internal init; }
}
