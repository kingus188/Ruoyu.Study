namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaJob(Guid Id, string StudentId, int Grade, string Status, int Version, string? ErrorCode, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, List<EmendaSource> Sources, List<EmendaQuestionView> Questions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EmendaResultCounts? Summary { get; internal init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Attempt { get; init; }

    public string? ReanalysisScope { get; init; }
    public string? ReanalysisStatus { get; init; }

    internal EmendaJob WithPortalImages(bool list = false)
    {
        var upstream = $"/api/intake/extractions/{Id:D}";
        var portal = $"/api/emenda/extractions/{Id:D}";
        var student = "?studentId=" + Uri.EscapeDataString(StudentId);
        EmendaDisplayLinks Links(EmendaDisplayLinks? links, string path) =>
            EmendaDisplayLinks.ForPortal(links, upstream + path,
                size => portal + path + student + (size == "full" ? "" : "&size=" + size), list);

        EmendaDisplayLinks CropLinks(EmendaQuestionView question, EmendaDisplayLinks? links, int index)
        {
            if (question.ItemId is Guid itemId && links is not null)
            {
                var itemPath = $"/api/mistakes/{itemId:D}/images/{index}";
                if (links.OriginalUrl == itemPath || links.OriginalUrl == itemPath + "?size=full")
                    return EmendaDisplayLinks.ForPortal(links, itemPath,
                        size => $"/api/mistake/{itemId:D}/images/{index}" + student + (size == "full" ? "" : "&size=" + size), list);
            }
            return Links(links, $"/questions/{question.Question.Id:D}/images/{Version}/{index}");
        }

        return this with
        {
            Attempt = !list && Status == "Failed" ? Attempt : null,
            Sources = Sources.Select(s => s with { Links = Links(s.Links, $"/sources/{s.Id:D}") }).ToList(),
            Questions = Questions.Select(q => q with
            {
                Images = q.Images.Select((crop, i) => crop with
                {
                    Links = CropLinks(q, crop.Links, i)
                }).ToList(),
                PrimaryImage = q.PrimaryImage is { Links: { } links } primary && q.ItemId is { } itemId && !q.ItemDeleted
                    ? primary with
                    {
                        Links = EmendaDisplayLinks.ForPortal(links, $"/api/mistakes/{itemId:D}/images/0",
                            size => $"/api/mistake/{itemId:D}/images/0" + student + (size == "full" ? "" : "&size=" + size), list)
                    }
                    : null
            }).ToList()
        };
    }

    public EmendaJob ForSubjects(IReadOnlySet<int> subjects)
    {
        var visible = Questions.Where(view => subjects.Contains(view.Question.Subject)).ToList();
        var sharedWithHidden = Questions.Where(view => !subjects.Contains(view.Question.Subject))
            .SelectMany(view => view.Question.Regions).Select(region => region.SourceId).ToHashSet();
        var visibleSources = visible.SelectMany(view => view.Question.Regions)
            .Select(region => region.SourceId).ToHashSet();
        return this with
        {
            Questions = visible,
            Sources = Sources.Where(source => visibleSources.Contains(source.Id) && !sharedWithHidden.Contains(source.Id)).ToList(),
            Attempt = null,
            Summary = null
        };
    }
}
