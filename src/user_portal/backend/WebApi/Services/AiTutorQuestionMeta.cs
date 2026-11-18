using System.Text.Json;

namespace WebApi.Services;

/// <summary>Allowlisted history projection; metadata is never accepted from browser chat input.</summary>
internal static class AiTutorQuestionMeta
{
    internal static object Project(JsonElement meta)
    {
        try { return ProjectCore(meta); }
        catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException)
        { throw new JsonException("Invalid question metadata.", error); }
    }

    private static object ProjectCore(JsonElement meta)
    {
        if (meta.ValueKind != JsonValueKind.Object || meta.GetRawText().Length > 128 * 1024 || Integer(meta, "version", 1, 1) != 1)
            throw new JsonException();
        var status = Text(meta, "status", 20);
        if (status is not ("prepared" or "pending")) throw new JsonException();
        return new { version = 1, status, problems = Elements(meta, "problems", 10).Select(Problem).ToArray() };
    }

    private static Dictionary<string, object> Problem(JsonElement problem)
    {
        var outcome = Text(problem, "outcome", 20);
        if (outcome is not ("unknown" or "incorrect" or "correct")) throw new JsonException();
        var result = new Dictionary<string, object>
        {
            ["id"] = Identity(problem.GetProperty("id")), ["subject"] = Integer(problem, "subject", 0, 9),
            ["statement"] = Text(problem, "statement", 4000), ["outcome"] = outcome,
            ["sourcePositions"] = Elements(problem, "sourcePositions", 10).Select(value => Number(value, 0, 79)).ToArray(),
            ["assetIds"] = Elements(problem, "assetIds", 10).Select(Identity).ToArray(),
            ["knowledgePoints"] = Elements(problem, "knowledgePoints", 10).Select(value => Bounded(value, 100)).ToArray()
        };
        foreach (var (name, maximum) in new[] { ("evidence", 4000), ("referenceAnswer", 8000) })
            if (problem.TryGetProperty(name, out var value)) result[name] = Bounded(value, maximum);
        if (problem.TryGetProperty("retractsMistake", out var retracted))
        {
            if (retracted.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw new JsonException();
            result["retractsMistake"] = retracted.GetBoolean();
        }
        if (problem.TryGetProperty("attempt", out var attempt))
        {
            var projected = new Dictionary<string, object> { ["position"] = Integer(attempt, "position", 0, 79), ["quote"] = Text(attempt, "quote", 2000) };
            if (attempt.TryGetProperty("assetId", out var id)) projected["assetId"] = Identity(id);
            result["attempt"] = projected;
        }
        if (outcome == "incorrect" && (!result.ContainsKey("attempt") || !result.TryGetValue("evidence", out var evidence) || string.IsNullOrWhiteSpace(evidence.ToString()))) throw new JsonException();
        return result;
    }

    private static JsonElement.ArrayEnumerator Elements(JsonElement value, string name, int maximum)
    {
        if (!value.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array || array.GetArrayLength() > maximum) throw new JsonException();
        return array.EnumerateArray();
    }
    private static int Integer(JsonElement value, string name, int minimum, int maximum) => Number(value.GetProperty(name), minimum, maximum);
    private static int Number(JsonElement value, int minimum, int maximum)
        => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number >= minimum && number <= maximum ? number : throw new JsonException();
    private static string Text(JsonElement value, string name, int maximum) => Bounded(value.GetProperty(name), maximum);
    private static string Bounded(JsonElement value, int maximum)
        => value.ValueKind == JsonValueKind.String && value.GetString() is { } text && AiTutorJson.CodePoints(text) <= maximum ? text : throw new JsonException();
    private static string Identity(JsonElement value)
        => value.ValueKind == JsonValueKind.String && Guid.TryParseExact(value.GetString(), "D", out var id) && id != Guid.Empty ? id.ToString("D") : throw new JsonException();
}
