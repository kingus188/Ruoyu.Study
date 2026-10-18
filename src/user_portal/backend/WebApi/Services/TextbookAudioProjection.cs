using System.Text.Json;
using System.Text.Json.Nodes;

namespace WebApi.Services;

internal static class TextbookAudioProjection
{
    internal static JsonNode Page(JsonElement data, string book, string unit, int page, int size)
    {
        var count = data.GetProperty("totalCount").GetInt32();
        var pages = data.GetProperty("totalPage").GetInt32();
        var items = data.GetProperty("items");
        if (count < 0 || pages != ((long)count + size - 1) / size || items.ValueKind != JsonValueKind.Array
            || items.GetArrayLength() != Math.Max(0L, Math.Min(size, (long)count - ((long)page - 1) * size))) throw Invalid();
        var projected = new JsonArray();
        foreach (var item in items.EnumerateArray())
        {
            var id = Text(item, "id"); var parentBook = Text(item, "bookId"); var parentUnit = Text(item, "unitId");
            var title = Text(item, "title"); var version = Text(item, "version");
            var order = item.GetProperty("displayOrder").GetInt32(); var duration = item.GetProperty("durationSeconds").GetDouble();
            if (parentBook != book || parentUnit != unit || order < 0 || !double.IsFinite(duration) || duration <= 0) throw Invalid();
            projected.Add(new JsonObject { ["id"] = id, ["bookId"] = parentBook, ["unitId"] = parentUnit, ["title"] = title,
                ["displayOrder"] = order, ["durationSeconds"] = duration, ["version"] = version });
        }
        return new JsonObject { ["items"] = projected, ["totalCount"] = count, ["totalPage"] = pages };
    }

    internal static JsonNode Playback(JsonElement data, string track)
    {
        var id = Text(data, "trackId"); var link = Text(data, "url"); var expiry = Text(data, "expiresAt");
        if (id != track || !Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")
            || !(expiry.EndsWith("Z", StringComparison.Ordinal) || expiry.EndsWith("+00:00", StringComparison.Ordinal))
            || !data.GetProperty("expiresAt").TryGetDateTimeOffset(out var time) || time.Offset != TimeSpan.Zero) throw Invalid();
        return new JsonObject { ["trackId"] = id, ["url"] = link, ["expiresAt"] = expiry };
    }

    private static string Text(JsonElement data, string key) => data.GetProperty(key).GetString() is { } text
        && !string.IsNullOrWhiteSpace(text) ? text : throw Invalid();
    private static JsonException Invalid() => new("Textbook audio response is invalid.");
}
