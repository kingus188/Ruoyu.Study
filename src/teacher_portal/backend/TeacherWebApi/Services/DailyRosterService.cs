using System.Globalization;
using System.Text.Json.Nodes;
using Ruoyu.Study.Common.Learning;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace TeacherWebApi.Services;

/// <summary>
/// Class-wide summaries for the Daily page. Vocabulary reads support both the Lexarbor batch
/// and the individual reports that preserve partial results when a batch fails.
/// </summary>
public sealed class DailyRosterService(VocabularyStatisticsProxyService statistics, ListeningCalendarProxy listening, TimeProvider? clock = null,
    IConfiguration? configuration = null, ILogger<DailyRosterService>? logger = null)
{
    /// <summary>Concurrent students; each student issues up to three reads.</summary>
    private const int Concurrency = 4;
    /// <summary>The roster shows only each student's error-prone total, so one entry per page is enough.</summary>
    public const int ErrorProneSize = 1;
    /// <summary>Days before today returned in each recent calendar.</summary>
    private const int RecentDays = 7;
    private const int StatsBatch = 100;

    public async Task<JsonObject> VocabularyAsync(IReadOnlyList<Guid> students, CancellationToken ct)
    {
        JsonObject[] rows;
        if (configuration?.GetValue<bool>("Teacher:Statistics:BatchVocabularyRoster") == true)
        {
            var collected = new List<JsonObject>(students.Count);
            foreach (var chunk in students.Chunk(StatsBatch))
            {
                var data = await statistics.TryReadDataAsync(HttpMethod.Post, "roster/summary", new { studentIds = chunk },
                    node => VocabularyStatisticsProjection.Roster(node, chunk), ct);
                if (data is JsonArray batch)
                    collected.AddRange(batch.Select(row => row!.DeepClone().AsObject()));
                else
                {
                    logger?.LogWarning("Vocabulary roster batch fell back to individual reads for {StudentCount} students", chunk.Length);
                    collected.AddRange(await ReadIndividualAsync(chunk, ct));
                }
            }
            rows = collected.ToArray();
        }
        else rows = await ReadIndividualAsync(students, ct);
        return new JsonObject { ["students"] = new JsonArray(rows.Cast<JsonNode?>().ToArray()), ["unavailableCount"] = rows.Count(row => !row["available"]!.GetValue<bool>()) };
    }

    private async Task<JsonObject[]> ReadIndividualAsync(IReadOnlyList<Guid> students, CancellationToken ct)
    {
        var rows = await ForEachAsync(students, VocabularyRowAsync, ct);
        var owners = rows.Where(row => row["plan"] is JsonObject)
            .ToDictionary(row => Guid.Parse(row["plan"]!["id"]!.GetValue<string>()), row => Guid.Parse(row["studentId"]!.GetValue<string>()));
        var progress = new Dictionary<Guid, JsonNode?>();
        foreach (var chunk in owners.Keys.Chunk(StatsBatch))
        {
            var batch = chunk.ToDictionary(id => id, id => owners[id]);
            var data = await statistics.TryReadDataAsync(HttpMethod.Post, "plans/stats",
                new { planIds = chunk.Select(id => id.ToString()).ToArray(), tzOffsetMinutes = LearningDay.OffsetMinutes },
                node => VocabularyStatisticsProjection.PlanStats(node, batch), ct);
            foreach (var item in data?.AsArray() ?? [])
                if (item!["missing"]!.GetValue<bool>() == false)
                    progress[Guid.Parse(item["planId"]!.GetValue<string>())] = new JsonObject
                    {
                        ["learnedWords"] = item["learnedWords"]!.DeepClone(),
                        ["totalWords"] = item["totalWords"]!.DeepClone(),
                        ["learningProgress"] = item["learningProgress"]!.DeepClone(),
                    };
        }
        foreach (var row in rows.Where(row => row["available"]!.GetValue<bool>()))
            row["progress"] = row["plan"] is JsonObject plan && progress.TryGetValue(Guid.Parse(plan["id"]!.GetValue<string>()), out var value) ? value : null;
        return rows;
    }

    public async Task<JsonObject> ListeningAsync(IReadOnlyList<Guid> students, CancellationToken ct) =>
        new() { ["students"] = new JsonArray((await ForEachAsync(students, ListeningRowAsync, ct)).Cast<JsonNode?>().ToArray()) };

    private async Task<JsonObject> VocabularyRowAsync(Guid student, CancellationToken ct)
    {
        var overview = await statistics.TryReadDataAsync(HttpMethod.Get, $"students/{student}/overview?tzOffsetMinutes={LearningDay.OffsetMinutes}", null,
            node => VocabularyStatisticsProjection.Overview(node, student), ct);
        var today = overview is null
            ? LearningDay.Today(clock)
            : DateOnly.ParseExact(overview["localDate"]!.GetValue<string>(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var from = today.AddDays(-RecentDays);
        var checkIns = statistics.TryReadDataAsync(HttpMethod.Get,
            $"students/{student}/check-ins?from={Day(from)}&to={Day(today)}&tzOffsetMinutes={LearningDay.OffsetMinutes}", null,
            node => VocabularyStatisticsProjection.CheckIns(node, student, from, today), ct);
        var errorProne = overview is null ? Task.FromResult<JsonNode?>(null) : statistics.TryReadDataAsync(HttpMethod.Get,
            $"students/{student}/error-prone?page=1&size={ErrorProneSize.ToString(CultureInfo.InvariantCulture)}", null,
            node => VocabularyStatisticsProjection.ErrorProneSummary(node, student, ErrorProneSize), ct);
        await Task.WhenAll(checkIns, errorProne);
        return new JsonObject
        {
            ["studentId"] = student.ToString(),
            ["available"] = overview is not null,
            ["localDate"] = Day(today),
            ["vocabularySize"] = overview?["vocabularySize"]?.DeepClone(),
            ["dueReviews"] = overview?["dueReviews"]?.DeepClone(),
            ["plan"] = overview?["plan"]?.DeepClone(),
            ["checkIns"] = checkIns.Result,
            ["errorProne"] = errorProne.Result,
        };
    }

    private async Task<JsonObject> ListeningRowAsync(Guid student, CancellationToken ct)
    {
        var current = await listening.TryReadCalendarAsync(student, null, ct);
        if (current is null || !DateOnly.TryParseExact(current["today"]!.GetValue<string>(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var today))
            return Unavailable(student);
        var from = today.AddDays(-RecentDays);
        var days = Days(current);
        if (from.Month != today.Month)
        {
            var previous = await listening.TryReadCalendarAsync(student, from.ToString("yyyy-MM", CultureInfo.InvariantCulture), ct);
            if (previous is null) return Unavailable(student);
            days = [.. Days(previous), .. days];
        }
        var recent = days.Where(day => Date(day) >= from && Date(day) <= today).ToArray();
        // Each date appears once, so a calendar that skipped or repeated a day is rejected instead of shown.
        if (recent.Length != RecentDays + 1 || recent.Select(Date).Distinct().Count() != recent.Length) return Unavailable(student);
        var row = new JsonObject
        {
            ["studentId"] = student.ToString(),
            ["available"] = true,
            ["today"] = Day(today),
            ["trackingFrom"] = current["trackingFrom"]!.DeepClone(),
            ["days"] = new JsonArray(recent.OrderBy(Date).Select(day => (JsonNode?)day.DeepClone()).ToArray()),
            ["monthCheckIns"] = Days(current).Count(day => Date(day).Month == today.Month && Date(day) <= today && day["completed"]!.GetValue<bool>()),
        };
        // Studia's check-in goal, already validated by the proxy; absent only while Studia predates the field.
        if (current["goalMs"] is { } goal) row["goalMs"] = goal.DeepClone();
        return row;
    }

    private static async Task<JsonObject[]> ForEachAsync(IReadOnlyList<Guid> students, Func<Guid, CancellationToken, Task<JsonObject>> read, CancellationToken ct)
    {
        using var gate = new SemaphoreSlim(Concurrency);
        return await Task.WhenAll(students.Select(async student =>
        {
            await gate.WaitAsync(ct);
            try { return await read(student, ct); }
            finally { gate.Release(); }
        }));
    }

    private static JsonObject[] Days(JsonObject calendar) => calendar["days"]!.AsArray().Select(day => (JsonObject)day!).ToArray();
    private static DateOnly Date(JsonObject day) => DateOnly.ParseExact(day["date"]!.GetValue<string>(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static JsonObject Unavailable(Guid student) => new() { ["studentId"] = student.ToString(), ["available"] = false };
}
