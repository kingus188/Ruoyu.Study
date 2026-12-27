using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

internal static class ExamReportProjection
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 128, AllowDuplicateProperties = false, PropertyNameCaseInsensitive = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private sealed record Error(string ErrorCode, int? CurrentRevision, int? Line, int? Column);
    private sealed record Entry(int Revision, DateTime PublishedAt, [property: JsonRequired] bool Stale);
    private sealed record Draft(int Number, string Body, int FormatVersion, int Subject);
    private sealed record Receipt(int Revision, DateTime PublishedAt, string Fingerprint);
    private sealed record Document(int Version, Node[] Blocks);
    private sealed record Node(string Kind, int Line, string? Text, string? Target, int? Level, Node[]? Children, JsonElement? Value);
    private sealed record Sources(string? Title, DateOnly? Date, int Subject, Score Score, Page[] Originals, Correction[] Corrections);
    private sealed record Score(decimal? Earned, decimal? Maximum, decimal? A, decimal? MaxA, decimal? B, decimal? MaxB);
    private sealed record Page(Guid Id, int Position, string Mime, int Width, int Height, int? Orientation, Marks? Annotations);
    private sealed record Marks(int Version, [property: JsonPropertyName("marks")] Mark[] Items);
    private sealed record Mark(string Id, string BatchId, string Type, string Color, double Width, double? X, double? Y,
        double? Size, double? FontSize, string? Text, Point[]? Points);
    private sealed record Point(double X, double Y);
    private sealed record Correction(Guid Id, string Question, string? Answer, string? Explanation);
    private sealed record Published(Entry Publication, Document Document, Sources Sources, string Profile);
    private sealed record Location(string Field, int? Line, int? Column, int? Page);
    private sealed record Finding(string Code, string Severity, Location Location);
    private sealed record Preview(int Revision, int? Published, string Fingerprint, Document Document, Sources Sources,
        string Profile, bool? Ready, Finding[]? Issues);

    internal static EmendaCollectionResponse Read(ExamReportCall call, int status, byte[] bytes)
    {
        using var json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 128, AllowDuplicateProperties = false });
        var root = json.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException();
        if (status != 200)
        {
            if (status is not (400 or 404 or 409 or 410 or 413 or 422 or 429)) throw new JsonException();
            var error = root.Deserialize<Error>(Wire) ?? throw new JsonException();
            if (error.ErrorCode is not { Length: > 0 and <= 80 } ||
                error.ErrorCode.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_')) throw new JsonException();
            return new(JsonSerializer.SerializeToUtf8Bytes(new { success = false, error.ErrorCode, error.CurrentRevision,
                error.Line, error.Column }, Wire), "application/json", status);
        }
        if (!root.TryGetProperty("success", out var success) || success.ValueKind != JsonValueKind.True ||
            !root.TryGetProperty("data", out var data)) throw new JsonException();
        T Read<T>() where T : class => data.Deserialize<T>(Wire) ?? throw new JsonException();
        bool Expected(int revision) => revision > 0 && (call.Revision == null || call.Revision == revision);
        bool Valid(Document doc, Sources sources, string profile) =>
            doc is { Version: 1, Blocks: not null } && profile == "exam-analysis-v1" &&
            sources is { Originals.Length: > 0, Corrections: not null, Score: not null } &&
            sources.Subject == call.Subject && ValidInventory(sources) && doc.Blocks.All(ValidNode);

        object safe = call.Action switch
        {
            ExamReportAction.Export => ExamExportCall.Project(call.Export!, call.Teacher.HasValue, data, Wire),
            ExamReportAction.History when Read<Entry[]>() is var entries &&
                entries.All(e => e is { Revision: > 0 } && e.PublishedAt != default) &&
                entries.Zip(entries.Skip(1)).All(pair => pair.First.Revision > pair.Second.Revision) => entries,
            ExamReportAction.Published when Read<Published>() is { Publication: { } entry } report &&
                Expected(entry.Revision) && entry.PublishedAt != default && Valid(report.Document, report.Sources, report.Profile) => report,
            ExamReportAction.Draft or ExamReportAction.Save when Read<Draft>() is { FormatVersion: 1, Body.Length: > 0 } draft &&
                Expected(draft.Number) && draft.Subject == call.Subject &&
                (call.Edit == null || draft.Number == call.Edit.ExpectedRevision + 1 && draft.Body == call.Edit.Body) => draft,
            ExamReportAction.Preview when Read<Preview>() is { Revision: > 0, Fingerprint.Length: 64 } preview &&
                Valid(preview.Document, preview.Sources, preview.Profile) => preview,
            ExamReportAction.Publish when Read<Receipt>() is var receipt && receipt.PublishedAt != default &&
                receipt.Revision == call.Publication?.ExpectedRevision && receipt.Fingerprint == call.Publication.Fingerprint => receipt,
            _ => throw new JsonException()
        };
        return new(JsonSerializer.SerializeToUtf8Bytes(new { success = true, data = safe }, Wire), "application/json");
    }

    private static bool ValidInventory(Sources sources)
    {
        var pages = new HashSet<Guid>();
        foreach (var page in sources.Originals)
        {
            if (page is not { Mime: "image/jpeg" or "image/png", Width: > 0, Height: > 0 } ||
                page.Id == Guid.Empty || !pages.Add(page.Id) || page.Position != pages.Count ||
                page.Annotations is not (null or { Version: 1, Items: not null })) return false;
        }
        var items = new HashSet<Guid>();
        return sources.Corrections.All(i => i != null && i.Id != Guid.Empty && items.Add(i.Id));
    }

    // Only the scalar properties of v1 directive payloads can enter an otherwise typed document.
    private static bool ValidNode(Node node) => node is { Kind.Length: > 0, Line: > 0 } &&
        (node.Children == null || node.Children.All(ValidNode)) &&
        (node.Value == null || ValidValue(node.Value.Value));

    private static bool ValidValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => value.EnumerateArray().All(ValidValue),
        JsonValueKind.Object => value.EnumerateObject().All(p =>
            p.Value.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array) &&
            p.Name is "title" or "date" or "subject" or "earned" or "maximum" or "a" or "maxA" or "b" or "maxB"
                or "label" or "id" or "question" or "answer" or "explanation" or "picture"),
        _ => true
    };
}
