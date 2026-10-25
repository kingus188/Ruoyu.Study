using System.Text.Json;
using System.Text.Json.Nodes;

namespace WebApi.Services;

/// <summary>Rebuilds Student textbook recording responses from exact field whitelists.</summary>
internal static class TextbookAudioProjection
{
    private static readonly HashSet<string> AudioTypes = new(StringComparer.OrdinalIgnoreCase)
    { "audio/mpeg", "audio/mp4", "audio/wav", "audio/ogg", "audio/flac" };

    internal static JsonNode Documents(JsonElement data)
    {
        var items = new JsonArray();
        foreach (var item in Array(data, "items"))
        {
            var count = Count(item, "audioCount");
            if (count < 1) throw Invalid();
            items.Add(new JsonObject { ["id"] = Id(item, "id"), ["title"] = Text(item, "title"), ["subject"] = Optional(item, "subject"),
                ["grade"] = Optional(item, "grade"), ["audioCount"] = count });
        }
        return new JsonObject { ["items"] = items };
    }

    internal static JsonNode Structure(JsonElement data, string document)
    {
        if (Id(data, "documentId") != document) throw Invalid();
        return new JsonObject { ["documentId"] = document, ["nodes"] = Nodes(data, "nodes") };
    }

    internal static JsonNode NodeAudio(JsonElement data, string node)
    {
        if (Id(data, "nodeId") != node) throw Invalid();
        var items = new JsonArray();
        foreach (var item in Array(data, "items"))
        {
            var type = Text(item, "contentType"); var size = item.GetProperty("sizeBytes").GetInt64();
            if (!AudioTypes.Contains(type) || size <= 0) throw Invalid();
            items.Add(new JsonObject { ["id"] = Id(item, "id"), ["fileName"] = Text(item, "fileName"), ["contentType"] = type, ["sizeBytes"] = size });
        }
        return new JsonObject { ["nodeId"] = node, ["items"] = items };
    }

    internal static JsonNode Playback(JsonElement data, string node, string audio)
    {
        var link = Text(data, "url"); var expiry = Text(data, "expiresAt");
        var prefix = ContentPath(node, audio) + "?token=";
        if (Id(data, "audioId") != audio || !link.StartsWith(prefix, StringComparison.Ordinal) || !IsToken(link[prefix.Length..])
            || !(expiry.EndsWith("Z", StringComparison.Ordinal) || expiry.EndsWith("+00:00", StringComparison.Ordinal))
            || !data.GetProperty("expiresAt").TryGetDateTimeOffset(out var time) || time.Offset != TimeSpan.Zero) throw Invalid();
        return new JsonObject { ["audioId"] = audio, ["url"] = link, ["expiresAt"] = expiry };
    }

    /// <summary>Rebuilds a listening report from its exact fields; Student re-validates ranges and content.</summary>
    internal static JsonNode ListeningReport(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object || data.EnumerateObject().Count() != 9) throw Invalid();
        var report = new JsonObject();
        foreach (var key in new[] { "visitId", "documentId", "scopeNodeId", "nodeId", "audioId" }) report[key] = Id(data, key);
        foreach (var key in new[] { "listenedMs", "maxPositionMs" }) report[key] = Milliseconds(data.GetProperty(key), 0);
        report["durationMs"] = data.GetProperty("durationMs") is { ValueKind: JsonValueKind.Null } ? null : Milliseconds(data.GetProperty("durationMs"), 1);
        report["completed"] = data.GetProperty("completed").ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => throw Invalid() };
        return report;
    }

    private static long Milliseconds(JsonElement value, long minimum) => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)
        && number >= minimum && number <= 24L * 60 * 60 * 1000 ? number : throw Invalid();

    /// <summary>Same-origin relative link served by this Portal's anonymous content route.</summary>
    internal static string ContentPath(string node, string audio) => $"/api/textbook-audio/nodes/{node}/audio/{audio}/content";

    internal static bool IsToken(string? value) => value is { Length: > 0 and <= 2048 }
        && value.All(c => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_');

    internal static bool IsAudioType(string? value) => value is not null && AudioTypes.Contains(value);

    /// <summary>Canonical lowercase hyphenated nonempty GUID.</summary>
    internal static bool TryId(string? value, out string id)
    {
        id = Guid.TryParseExact(value, "D", out var guid) && guid != Guid.Empty ? guid.ToString("D") : "";
        return id.Length > 0;
    }

    private static JsonArray Nodes(JsonElement parent, string key)
    {
        var nodes = new JsonArray();
        foreach (var node in Array(parent, key))
            nodes.Add(new JsonObject { ["id"] = Id(node, "id"), ["levelName"] = Text(node, "levelName"), ["name"] = Text(node, "name"),
                ["path"] = Text(node, "path"), ["audioCount"] = Count(node, "audioCount"), ["children"] = Nodes(node, "children") });
        return nodes;
    }

    private static JsonElement.ArrayEnumerator Array(JsonElement data, string key) => data.GetProperty(key) is { ValueKind: JsonValueKind.Array } items
        ? items.EnumerateArray() : throw Invalid();

    private static int Count(JsonElement data, string key) => data.GetProperty(key).GetInt32() is var count and >= 0 ? count : throw Invalid();

    private static string Id(JsonElement data, string key) => TryId(data.GetProperty(key).GetString(), out var id) ? id : throw Invalid();

    private static string? Optional(JsonElement data, string key) => data.GetProperty(key) switch
    {
        { ValueKind: JsonValueKind.Null } => null,
        { ValueKind: JsonValueKind.String } value => value.GetString(),
        _ => throw Invalid()
    };

    private static string Text(JsonElement data, string key) => data.GetProperty(key).GetString() is { } text
        && !string.IsNullOrWhiteSpace(text) ? text : throw Invalid();

    private static JsonException Invalid() => new("Textbook audio response is invalid.");
}
