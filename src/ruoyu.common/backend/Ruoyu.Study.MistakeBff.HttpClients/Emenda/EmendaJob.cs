namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaJob(Guid Id, string StudentId, int Grade, string Status, int Version, string? ErrorCode, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, List<EmendaSource> Sources, List<EmendaQuestionView> Questions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EmendaResultCounts? Summary { get; internal init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Attempt { get; init; }

    internal EmendaJob WithPortalImages(bool list = false)
    {
        var upstream = $"/api/intake/extractions/{Id:D}";
        var portal = $"/api/emenda/extractions/{Id:D}";
        var student = "?studentId=" + Uri.EscapeDataString(StudentId);
        EmendaDisplayLinks Links(EmendaDisplayLinks? links, string path) =>
            EmendaDisplayLinks.ForPortal(links, upstream + path,
                size => portal + path + student + (size == "full" ? "" : "&size=" + size), list);

        return this with
        {
            Attempt = !list && Status == "Failed" ? Attempt : null,
            Sources = Sources.Select(s => s with { Links = Links(s.Links, $"/sources/{s.Id:D}") }).ToList(),
            Questions = Questions.Select(q => q with
            {
                Images = q.Images.Select((crop, i) => crop with
                {
                    Links = Links(crop.Links, $"/questions/{q.Question.Id:D}/images/{Version}/{i}")
                }).ToList()
            }).ToList()
        };
    }

    public EmendaJob ForSubjects(IReadOnlySet<int> subjects) => this with
    {
        Questions = Questions.Where(view => subjects.Contains(view.Question.Subject)).ToList(),
        Attempt = null,
        Summary = null
    };
}
