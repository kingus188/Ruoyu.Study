using System.Text.Json.Nodes;

namespace WebApi.Services;

/// <summary>Validate consumed DTO shapes and discard unlisted upstream fields.</summary>
internal static class VocabularyStatsProjection
{
    public static JsonNode Overview(JsonNode? node, Guid student)
    {
        var data = Object(node);
        RequireOwner(data, student);
        var result = Fields(data, "studentId:g requestNow:t localDate:d tzOffsetMinutes:i vocabularySize:n dueReviews:n");
        result["stages"] = Fields(Object(data["stages"]), "new:n learning:n familiar:n mastered:n");
        if (!data.ContainsKey("plan")) throw Invalid();
        result["plan"] = data["plan"] is null ? null : Plan(Object(data["plan"]), student);
        return result;
    }
    private static JsonObject Plan(JsonObject data, Guid student)
    {
        RequireOwner(data, student);
        var result = Fields(data, "id:g studentId:g bookId:s dailyNewWords:n controller:s controllerTeacherId:g? status:s startDate:d totalWords:n version:n createdAt:t updatedAt:t");
        RequireEnum(data, "status", "Active", "Completed", "Ended");
        RequireEnum(data, "controller", "Student", "Teacher");
        if (!data.ContainsKey("unitIds") || (data["unitIds"] is not null && data["unitIds"] is not JsonArray)) throw Invalid();
        if (data["unitIds"] is JsonArray units && units.Any(unit => !Valid(unit, "s"))) throw Invalid();
        result["unitIds"] = data["unitIds"]?.DeepClone();
        result["segments"] = Segments(data);
        return result;
    }
    /// <summary>
    /// Ordered book list (ADR-0019 continuous plans). An upstream without segments is read as one
    /// segment built from bookId / unitIds; the first segment must match those legacy fields.
    /// </summary>
    private static JsonArray Segments(JsonObject data)
    {
        if (!data.ContainsKey("segments"))
            return new JsonArray(new JsonObject { ["bookId"] = data["bookId"]!.DeepClone(), ["unitIds"] = data["unitIds"]?.DeepClone() });
        if (data["segments"] is not JsonArray segments || segments.Count == 0 && data["bookId"]!.GetValue<string>() != string.Empty) throw Invalid();
        var result = new JsonArray();
        var books = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in segments)
        {
            var segment = Object(node);
            if (!Valid(segment["bookId"], "s") || !books.Add(segment["bookId"]!.GetValue<string>())) throw Invalid();
            if (!segment.ContainsKey("unitIds") || (segment["unitIds"] is not null && segment["unitIds"] is not JsonArray)) throw Invalid();
            if (segment["unitIds"] is JsonArray units && units.Any(unit => !Valid(unit, "s"))) throw Invalid();
            result.Add(new JsonObject { ["bookId"] = segment["bookId"]!.DeepClone(), ["unitIds"] = segment["unitIds"]?.DeepClone() });
        }
        if (result.Count > 0 && result[0]!["bookId"]!.GetValue<string>() != data["bookId"]!.GetValue<string>()) throw Invalid();
        return result;
    }
    public static JsonNode Plans(JsonNode? node, Guid student, IReadOnlyList<Guid> requested, ISet<Guid> found)
    {
        if (node is not JsonArray items || items.Count != requested.Count) throw Invalid();
        var byId = new Dictionary<Guid, JsonObject>();
        foreach (var item in items)
        {
            var data = Object(item);
            if (!TryId(data["planId"], out var id) || !requested.Contains(id) || byId.ContainsKey(id)
                || !Valid(data["missing"], "b")) throw Invalid();
            var result = Fields(data, "planId:g missing:b");
            if (!data["missing"]!.GetValue<bool>())
            {
                if (!found.Contains(id)) throw Invalid();
                RequireOwner(data, student);
                RequireEnum(data, "status", "Active", "Completed", "Ended");
                foreach (var pair in Fields(data, "studentId:g status:s totalWords:n learnedWords:n learningProgress:r checkInDays:n elapsedDays:n checkInRate:r previouslyLearnedWords:n"))
                    result[pair.Key] = pair.Value?.DeepClone();
            }
            byId.Add(id, result);
        }
        return new JsonArray(requested.Select(id => (JsonNode)byId[id]).ToArray());
    }
    /// <summary>Check-in calendar: exactly one day per requested date in order, known states, coherent totals.</summary>
    public static JsonNode CheckIns(JsonNode? node, Guid student, DateOnly from, DateOnly to)
    {
        var data = Object(node);
        RequireOwner(data, student);
        var result = Fields(data, "studentId:g today:d firstPlanDate:d? totalCheckInDays:n currentStreak:n");
        if (result["currentStreak"]!.GetValue<int>() > result["totalCheckInDays"]!.GetValue<int>()) throw Invalid();
        if (data["days"] is not JsonArray days || days.Count != to.DayNumber - from.DayNumber + 1) throw Invalid();
        var projected = new JsonArray();
        var expected = from;
        foreach (var item in days)
        {
            var day = Fields(Object(item), "date:d state:s");
            if (DateOnly.ParseExact(day["date"]!.GetValue<string>(), "yyyy-MM-dd") != expected) throw Invalid();
            if (day["state"]!.GetValue<string>() is not ("checkedIn" or "missed" or "noPlan" or "pending" or "future")) throw Invalid();
            projected.Add(day);
            expected = expected.AddDays(1);
        }
        result["days"] = projected;
        return result;
    }
    public static JsonNode ErrorProne(JsonNode? node, Guid student, int page, int size)
    {
        var data = Object(node);
        RequireOwner(data, student);
        var result = Fields(data, "studentId:g requestNow:t windowStart:t windowEnd:t page:n size:n total:n");
        if (data["page"]!.GetValue<int>() != page || data["size"]!.GetValue<int>() != size) throw Invalid();
        result["thresholds"] = Fields(Object(data["thresholds"]), "windowDays:n minimumAttempts:n errorRateThreshold:r minimumForgetCount:n");
        AddCoverage(data, result);
        if (data["items"] is not JsonArray items || items.Count > size) throw Invalid();
        var projected = new JsonArray();
        foreach (var item in items)
        {
            var row = Object(item);
            var output = Fields(row, "wordKey:s meaningKey:s word:s meaning:s snapshotIncomplete:b attemptCount:n errorCount:n errorRate:r? lastAnsweredAt:t? recordedForgetCount:n forgetCount:n?");
            AddCoverage(row, output);
            output["englishToChinese"] = Fields(Object(row["englishToChinese"]), "attempts:n errors:n correctRate:r?");
            output["chineseToEnglish"] = Fields(Object(row["chineseToEnglish"]), "attempts:n errors:n correctRate:r?");
            output["fillLetters"] = OptionalDirection(row, "fillLetters");
            output["partOfSpeechChoice"] = OptionalDirection(row, "partOfSpeechChoice");
            foreach (var key in new[] { "formChoice", "relationChoice", "formFill" })
                output[key] = OptionalDirection(row, key);
            if (row["reasons"] is not JsonArray reasons || reasons.Any(reason => reason?.ToString() is not ("high-error-rate" or "recorded-forgetting"))) throw Invalid();
            output["reasons"] = reasons.DeepClone();
            projected.Add(output);
        }
        result["items"] = projected;
        return result;
    }
    private static JsonObject OptionalDirection(JsonObject row, string key)
    {
        if (!row.ContainsKey(key))
            return new JsonObject { ["attempts"] = 0L, ["errors"] = 0L, ["correctRate"] = null };
        var result = Fields(Object(row[key]), "attempts:n errors:n correctRate:r?");
        var attempts = result["attempts"]!.GetValue<long>();
        var errors = result["errors"]!.GetValue<long>();
        var rate = result["correctRate"]?.GetValue<double>();
        if (errors > attempts || rate > 1 || (attempts == 0) != (rate is null)) throw Invalid();
        return result;
    }
    private static void AddCoverage(JsonObject source, JsonObject target)
    {
        foreach (var pair in Fields(source, "stateCoverageStart:t? answerCoverageStart:t? knownStateLogCount:n unknownStateLogCount:n historyInsufficient:b"))
            target[pair.Key] = pair.Value?.DeepClone();
    }
    private static JsonObject Fields(JsonObject source, string definitions)
    {
        var result = new JsonObject();
        foreach (var field in definitions.Split(' '))
        {
            var parts = field.Split(':');
            if (!source.ContainsKey(parts[0]) || !Valid(source[parts[0]], parts[1])) throw Invalid();
            result[parts[0]] = source[parts[0]]?.DeepClone();
        }
        return result;
    }
    private static bool Valid(JsonNode? node, string type)
    {
        if (node is null) return type.EndsWith('?');
        if (node is not JsonValue value) return false;
        return type.TrimEnd('?') switch
        {
            "s" => value.TryGetValue<string>(out var text) && text != null,
            "g" => TryId(node, out _), "b" => value.TryGetValue<bool>(out _),
            "i" => value.TryGetValue<int>(out _),
            "n" => value.TryGetValue<long>(out var count) && count >= 0,
            "r" => value.TryGetValue<double>(out var rate) && double.IsFinite(rate) && rate >= 0,
            "t" => value.TryGetValue<string>(out var instant) && DateTimeOffset.TryParse(instant, out _),
            "d" => value.TryGetValue<string>(out var date) && DateOnly.TryParseExact(date, "yyyy-MM-dd", out _),
            _ => false
        };
    }
    public static bool TryId(JsonNode? node, out Guid id)
    {
        id = Guid.Empty;
        return node is JsonValue value && value.TryGetValue<string>(out var text)
            && Guid.TryParse(text, out id) && id != Guid.Empty;
    }
    private static void RequireOwner(JsonObject data, Guid student)
    {
        if (!TryId(data["studentId"], out var owner) || owner != student) throw Invalid();
    }
    private static void RequireEnum(JsonObject data, string key, params string[] values)
    {
        if (!Valid(data[key], "s") || !values.Contains(data[key]!.GetValue<string>())) throw Invalid();
    }
    private static JsonObject Object(JsonNode? node) => node as JsonObject ?? throw Invalid();
    private static InvalidOperationException Invalid() => new("Invalid statistics response.");
}
