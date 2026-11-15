using System.Text.Json.Nodes;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public sealed record VocabularyFamilyRequest(string? SourceWordKey, IReadOnlyList<VocabularyFamilyRequest.Selection?>? Items)
{
    public sealed record Selection(string? RelationId, string? MeaningId);

    public JsonObject? ToBody(JsonObject actor)
    {
        if (!ValidWordKey(SourceWordKey) || Items is null || Items.Count is < 1 or > 20) return null;
        var selections = new JsonArray();
        foreach (var item in Items)
        {
            if (item is null || !ValidText(item.RelationId, 128) || !ValidText(item.MeaningId, 128)) return null;
            selections.Add(new JsonObject { ["relationId"] = item.RelationId, ["meaningId"] = item.MeaningId });
        }
        return new JsonObject { ["actor"] = actor, ["sourceWordKey"] = SourceWordKey, ["items"] = selections };
    }

    public static string? SourceFilters(string? query, int? page, int? size)
    {
        var pageNumber = page ?? 1;
        var pageSize = size ?? 20;
        var text = query?.Trim() ?? string.Empty;
        if (pageNumber < 1 || pageSize is < 1 or > 100 || (long)(pageNumber - 1) * pageSize > int.MaxValue
            || text.Length > 50 || text.Contains('\0')) return null;
        return FormattableString.Invariant($"page={pageNumber}&size={pageSize}&q={Uri.EscapeDataString(text)}");
    }

    public static bool ValidWordKey(string? wordKey) => ValidText(wordKey, 100);

    private static bool ValidText(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength && !value.Contains('\0');
}
