using System.Text.Json.Nodes;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public sealed record VocabularyFamilyRequest(string? SourceWordKey, IReadOnlyList<VocabularyFamilyRequest.Selection?>? Items)
{
    private const int MinSelectionCount = 1;
    private const int MaxSelectionCount = 20;
    private const int MaxSelectionIdLength = 128;
    private const int MaxWordKeyLength = 100;
    private const int MinPage = 1;
    private const int DefaultPage = 1;
    private const int MinPageSize = 1;
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;
    private const int MaxQueryLength = 50;

    public sealed record Selection(string? RelationId, string? MeaningId);

    public JsonObject? ToBody(JsonObject actor)
    {
        if (!ValidWordKey(SourceWordKey) || Items is null || Items.Count is < MinSelectionCount or > MaxSelectionCount) return null;
        var selections = new JsonArray();
        foreach (var item in Items)
        {
            if (item is null || !ValidText(item.RelationId, MaxSelectionIdLength) || !ValidText(item.MeaningId, MaxSelectionIdLength)) return null;
            selections.Add(new JsonObject { ["relationId"] = item.RelationId, ["meaningId"] = item.MeaningId });
        }
        return new JsonObject { ["actor"] = actor, ["sourceWordKey"] = SourceWordKey, ["items"] = selections };
    }

    public static string? SourceFilters(string? query, int? page, int? size)
    {
        var pageNumber = page ?? DefaultPage;
        var pageSize = size ?? DefaultPageSize;
        var text = query?.Trim() ?? string.Empty;
        if (pageNumber < MinPage || pageSize is < MinPageSize or > MaxPageSize || (long)(pageNumber - 1) * pageSize > int.MaxValue
            || text.Length > MaxQueryLength || text.Contains('\0')) return null;
        return FormattableString.Invariant($"page={pageNumber}&size={pageSize}&q={Uri.EscapeDataString(text)}");
    }

    public static bool ValidWordKey(string? wordKey) => ValidText(wordKey, MaxWordKeyLength);

    private static bool ValidText(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength && !value.Contains('\0');
}
