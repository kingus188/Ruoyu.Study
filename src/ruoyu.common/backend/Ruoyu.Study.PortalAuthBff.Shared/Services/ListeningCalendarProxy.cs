using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>Shared credential-free, whitelisted listening calendar transport for student and teacher portals.</summary>
public sealed class ListeningCalendarProxy(IHttpClientFactory clients)
{
    public const string ClientName = "StudentListeningCalendar";

    /// <summary>Largest number of items one detail read may carry.</summary>
    private const int MaxDetailItemCount = 100;

    /// <summary>Largest number of days one calendar read may carry.</summary>
    private const int MaxCalendarDayCount = 31;

    /// <summary>Number of fields one listening report must carry.</summary>
    private const int ExpectedFieldCount = 9;

    /// <summary>Number of leading identifier fields in a listening report.</summary>
    private const int GuidFieldCount = 5;

    /// <summary>Number of numeric fields in a listening report.</summary>
    private const int NumericFieldCount = 3;

    /// <summary>Largest accepted duration or goal, in milliseconds (24 hours).</summary>
    private const long MaxDurationMilliseconds = 86_400_000;

    private const string DetailFields = "studentId:g today:d trackingFrom:d date:d listenedMs:n? completed:b page:n pageSize:n totalCount:n";
    private const string CalendarFields = "studentId:g today:d trackingFrom:d month:m";
    private const string DetailItemFields = "id:g startedAt:t documentTitle:s scopePath:s nodePath:s fileName:s listenedMs:n";
    private const string CalendarDayFields = "date:d listenedMs:n? completed:b state:s";
    public async Task<IActionResult> ReadAsync(Guid student, string path, bool details, CancellationToken ct)
    {
        try
        {
            using var client = clients.CreateClient(ClientName);
            using var response = await client.GetAsync("api/textbook-audio/" + path, ct);
            if (response.StatusCode != System.Net.HttpStatusCode.OK) return Error((int)response.StatusCode is 400 or 404 ? (int)response.StatusCode : 503);
            var root = await response.Content.ReadFromJsonAsync<JsonObject>(ct);
            if (root?["success"]?.GetValue<bool>() != true || root["data"] is not JsonObject data || data["studentId"]?.GetValue<Guid>() != student) return Error(503);
            var result = Fields(data, details ? DetailFields : CalendarFields);
            CopyGoal(data, result);
            var list = data[details ? "items" : "days"] as JsonArray ?? throw new JsonException();
            if (list.Count > (details ? MaxDetailItemCount : MaxCalendarDayCount)) throw new JsonException();
            result[details ? "items" : "days"] = new JsonArray(list.Select(item => Fields(item as JsonObject ?? throw new JsonException(),
                details ? DetailItemFields : CalendarDayFields)).Cast<JsonNode?>().ToArray());
            return new OkObjectResult(new JsonObject { ["success"] = true, ["data"] = result });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException or FormatException or OverflowException or ArgumentException) { return Error(503); }
    }
    /// <summary>One month of the validated calendar (the server's current month when null), or null when the read failed.</summary>
    public async Task<JsonObject?> TryReadCalendarAsync(Guid student, string? month, CancellationToken ct)
    {
        var path = "listening-calendar?studentId=" + student + (month is null ? "" : "&month=" + Uri.EscapeDataString(month));
        return await ReadAsync(student, path, false, ct) is OkObjectResult { Value: JsonObject root } ? root["data"] as JsonObject : null;
    }
    public static JsonObject Report(JsonElement data)
    {
        var names = new[] { "visitId", "documentId", "scopeNodeId", "nodeId", "audioId", "listenedMs", "coveredMs", "durationMs", "completed" };
        if (data.ValueKind != JsonValueKind.Object || data.EnumerateObject().Count() != ExpectedFieldCount || data.EnumerateObject().Any(p => !names.Contains(p.Name))) throw new JsonException();
        var result = new JsonObject();
        foreach (var key in names.Take(GuidFieldCount)) { if (!Guid.TryParseExact(data.GetProperty(key).GetString(), "D", out var id) || id == Guid.Empty) throw new JsonException(); result[key] = id; }
        foreach (var key in names.Skip(GuidFieldCount).Take(NumericFieldCount)) { var n = data.GetProperty(key).GetInt64(); if (n < 0 || n > MaxDurationMilliseconds || key == "durationMs" && n == 0) throw new JsonException(); result[key] = n; }
        if (result["coveredMs"]!.GetValue<long>() > result["listenedMs"]!.GetValue<long>() || result["listenedMs"]!.GetValue<long>() > result["durationMs"]!.GetValue<long>()) throw new JsonException();
        result["completed"] = data.GetProperty("completed").GetBoolean(); return result;
    }
    /// <summary>
    /// Copies Studia's daily check-in goal. It is optional so that the calendar keeps working against a Studia
    /// released before the field existed; when present it must be a positive whole number of milliseconds within one day.
    /// </summary>
    private static void CopyGoal(JsonObject source, JsonObject result)
    {
        if (!source.TryGetPropertyValue("goalMs", out var value)) return;
        var goal = value?.GetValue<long>() ?? throw new JsonException();
        if (goal is <= 0 or > MaxDurationMilliseconds) throw new JsonException();
        result["goalMs"] = goal;
    }
    private static JsonObject Fields(JsonObject source, string fields)
    {
        var result = new JsonObject();
        foreach (var field in fields.Split(' '))
        {
            var parts = field.Split(':'); var key = parts[0]; var type = parts[1];
            if (!source.ContainsKey(key)) throw new JsonException(); var value = source[key];
            if (type == "n?" && value is null) { result[key] = null; continue; }
            if (value is null) throw new JsonException();
            var valid = type switch
            {
                "g" => Guid.TryParse(value.GetValue<string>(), out var id) && id != Guid.Empty,
                "d" => DateOnly.TryParseExact(value.GetValue<string>(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
                "m" => DateOnly.TryParseExact(value.GetValue<string>() + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
                "t" => DateTimeOffset.TryParse(value.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) && t.Offset == TimeSpan.Zero,
                "n" or "n?" => value.GetValue<long>() >= 0,
                "b" => value.GetValueKind() is JsonValueKind.True or JsonValueKind.False,
                _ => !string.IsNullOrWhiteSpace(value.GetValue<string>())
            };
            if (!valid) throw new JsonException(); result[key] = value.DeepClone();
        }
        return result;
    }
    public static IActionResult Error(int status) => new ObjectResult(new { success = false, errorCode = status == 400 ? "TEXTBOOK_AUDIO_INVALID_REQUEST" : status == 404 ? "TEXTBOOK_AUDIO_NOT_FOUND" : "TEXTBOOK_AUDIO_UNAVAILABLE", message = "Listening calendar is unavailable." }) { StatusCode = status };
}
