using System.Text.Json.Nodes;

namespace TeacherWebApi.Services;

/// <summary>Validate consumed DTO shapes and discard unlisted upstream fields.</summary>
internal static class VocabularyStatisticsProjection
{
    public static JsonNode Overview(JsonNode? node, Guid student, int requestedOffset)
    {
        var data = Object(node);
        RequireOwner(data, student);
        var result = Fields(data, "studentId:g requestNow:t localDate:d tzOffsetMinutes:i vocabularySize:n dueReviews:n");
        result["stages"] = Fields(Object(data["stages"]), "new:n learning:n familiar:n mastered:n");
        if (!data.ContainsKey("plan")) throw Invalid();
        result["plan"] = data["plan"] is null ? null : Plan(Object(data["plan"]), student);
        if (data["plan"] is JsonObject plan && plan["status"]!.GetValue<string>() != "Active") throw Invalid();
        var offset = data["tzOffsetMinutes"]!.GetValue<int>();
        if (offset != 480) throw Invalid();
        return result;
    }
    public static JsonNode Roster(JsonNode? node, IReadOnlyList<Guid> students)
    {
        if (node is not JsonArray rows || rows.Count != students.Count) throw Invalid();
        var result = new JsonArray();
        for (var index = 0; index < students.Count; index++)
        {
            var student = students[index];
            var row = Object(rows[index]);
            RequireOwner(row, student);
            var output = Fields(row, "studentId:g localDate:d vocabularySize:n dueReviews:n");
            if (row["tzOffsetMinutes"]?.GetValue<int>() != 480 || !row.ContainsKey("plan") || !row.ContainsKey("progress")) throw Invalid();
            var date = DateOnly.ParseExact(output["localDate"]!.GetValue<string>(), "yyyy-MM-dd");
            var calendar = CheckIns(row["checkIns"], student, date.AddDays(-7), date);
            if (calendar["today"]!.GetValue<string>() != row["localDate"]!.GetValue<string>()) throw Invalid();
            var errorCount = Fields(row, "errorProneTotal:n");
            output["available"] = true;
            output["checkIns"] = calendar;
            output["errorProne"] = new JsonObject { ["total"] = errorCount["errorProneTotal"]!.DeepClone() };
            output["plan"] = null;
            output["progress"] = null;
            if (row["plan"] is JsonObject plan)
            {
                var projected = Plan(plan, student);
                if (projected["status"]!.GetValue<string>() != "Active" || !TryId(projected["id"], out var id)) throw Invalid();
                var stats = Object(row["progress"]);
                RequireOwner(stats, student);
                if (!TryId(stats["planId"], out var planId) || planId != id || stats["missing"]?.GetValue<bool>() != false ||
                    stats["status"]?.GetValue<string>() != "Active" || stats["totalWords"]?.GetValue<int>() != projected["totalWords"]!.GetValue<int>()) throw Invalid();
                output["plan"] = projected;
                output["progress"] = Fields(stats, "totalWords:n learnedWords:n learningProgress:r");
            }
            else if (row["plan"] is not null || row["progress"] is not null) throw Invalid();
            result.Add(output);
        }
        return result;
    }

    public static JsonNode PlanPair(JsonNode? node, Guid student)
    {
        var data = Object(node);
        if (!data.ContainsKey("active")) throw Invalid();
        var result = new JsonObject
        {
            ["active"] = data["active"] is null ? null : Plan(Object(data["active"]), student),
            ["latestFinished"] = null,
        };
        if (data["active"] is JsonObject plan && plan["status"]!.GetValue<string>() != "Active") throw Invalid();
        return result;
    }
    public static JsonNode ErrorProne(JsonNode? node, Guid student, int page, int size)
    {
        var data = Object(node);
        RequireOwner(data, student);
        var result = Fields(data, "studentId:g requestNow:t windowStart:t windowEnd:t page:n size:n total:n");
        if (data["page"]!.GetValue<int>() != page || data["size"]!.GetValue<int>() != size) throw Invalid();
        result["thresholds"] = Fields(Object(data["thresholds"]), "windowDays:n minimumAttempts:n errorRateThreshold:q minimumForgetCount:n");
        var thresholds = result["thresholds"]!;
        if (thresholds["windowDays"]!.GetValue<int>() is < 1 or > 3650 || thresholds["minimumAttempts"]!.GetValue<int>() < 1
            || thresholds["minimumForgetCount"]!.GetValue<int>() < 1) throw Invalid();
        AddCoverage(data, result);
        if (data["items"] is not JsonArray items || items.Count > size) throw Invalid();
        var projected = new JsonArray();
        foreach (var item in items)
        {
            var row = Object(item);
            var output = Fields(row, "wordKey:s meaningKey:s word:s meaning:s snapshotIncomplete:b attemptCount:l errorCount:l errorRate:q? lastAnsweredAt:t? recordedForgetCount:l forgetCount:l?");
            AddCoverage(row, output);
            output["englishToChinese"] = Fields(Object(row["englishToChinese"]), "attempts:l errors:l correctRate:q?");
            output["chineseToEnglish"] = Fields(Object(row["chineseToEnglish"]), "attempts:l errors:l correctRate:q?");
            foreach (var key in new[] { "fillLetters", "partOfSpeechChoice", "formChoice", "relationChoice", "formFill" })
                output[key] = row.ContainsKey(key)
                    ? Fields(Object(row[key]), "attempts:l errors:l correctRate:q?")
                    : new JsonObject { ["attempts"] = 0L, ["errors"] = 0L, ["correctRate"] = null };
            if (row["reasons"] is not JsonArray reasons || reasons.Any(reason => reason?.ToString() is not ("high-error-rate" or "recorded-forgetting"))) throw Invalid();
            if (reasons.Count == 0 || reasons.Select(reason => reason!.ToString()).Distinct().Count() != reasons.Count) throw Invalid();
            if (row["errorCount"]!.GetValue<long>() > row["attemptCount"]!.GetValue<long>()) throw Invalid();
            foreach (var key in new[] { "englishToChinese", "chineseToEnglish", "fillLetters", "partOfSpeechChoice", "formChoice", "relationChoice", "formFill" })
            {
                var direction = output[key]!;
                if (direction["errors"]!.GetValue<long>() > direction["attempts"]!.GetValue<long>()
                    || (direction["attempts"]!.GetValue<long>() == 0) != (direction["correctRate"] is null)) throw Invalid();
            }
            if ((row["attemptCount"]!.GetValue<long>() == 0) != (row["errorRate"] is null)
                || (row["attemptCount"]!.GetValue<long>() == 0) != (row["lastAnsweredAt"] is null)
                || row["historyInsufficient"]!.GetValue<bool>() != (row["forgetCount"] is null)) throw Invalid();
            output["reasons"] = reasons.DeepClone();
            projected.Add(output);
        }
        result["items"] = projected;
        return result;
    }
    /// <summary>
    /// One page of mastered words (any meaning mastered) or due reviews (exactly one meaning per item).
    /// </summary>
    public static JsonNode Words(JsonNode? node, Guid student, string view, string? query, int page, int size)
    {
        var data = Object(node);
        RequireOwner(data, student);
        var result = Fields(data, "studentId:g requestNow:t view:s query:s? page:n size:n total:n");
        if (data["view"]!.GetValue<string>() != view || data["query"]?.GetValue<string>() != query
            || data["page"]!.GetValue<int>() != page || data["size"]!.GetValue<int>() != size) throw Invalid();
        result["counts"] = Fields(Object(data["counts"]), "mastered:n due:n");
        if (query is null && data["total"]!.GetValue<int>() != result["counts"]![view]!.GetValue<int>()) throw Invalid();
        if (data["items"] is not JsonArray items || items.Count > size) throw Invalid();
        var projected = new JsonArray();
        foreach (var item in items)
        {
            var row = Object(item);
            var output = Fields(row, "wordKey:s word:s snapshotIncomplete:b");
            if (row["meanings"] is not JsonArray meanings || meanings.Count == 0 || (view == "due" && meanings.Count != 1)) throw Invalid();
            var list = new JsonArray();
            foreach (var meaning in meanings)
            {
                var entry = Object(meaning);
                RequireEnum(entry, "stage", "learning", "familiar", "mastered");
                var safeMeaning = Fields(entry, "meaningKey:s meaning:s snapshotIncomplete:b stage:s dueAt:t reps:n lapses:n firstLearnedAt:t lastReviewedAt:t");
                if (entry.TryGetPropertyValue("latestLinkedQuestionType", out var type))
                {
                    if (type is not JsonValue value || !value.TryGetValue<string>(out var name)
                        || name is not ("FormChoice" or "RelationChoice" or "FormFill")) throw Invalid();
                    safeMeaning["latestLinkedQuestionType"] = name;
                }
                list.Add(safeMeaning);
            }
            if (view == "mastered" && !list.Any(entry => entry!["stage"]!.GetValue<string>() == "mastered")) throw Invalid();
            output["meanings"] = list;
            projected.Add(output);
        }
        result["items"] = projected;
        return result;
    }
    public static JsonNode BatchOwners(JsonNode? node, IReadOnlySet<Guid> requested)
    {
        var data = Object(node);
        if (data["plans"] is not JsonArray plans) throw Invalid();
        var found = new HashSet<Guid>();
        var result = new JsonArray();
        foreach (var nodePlan in plans)
        {
            var plan = Object(nodePlan);
            if (!TryId(plan["id"], out var id) || !requested.Contains(id) || !found.Add(id)) throw Invalid();
            result.Add(Fields(plan, "id:g studentId:g"));
        }
        return result;
    }
    public static JsonNode PlanStats(JsonNode? node, IReadOnlySet<Guid> requested, IReadOnlySet<Guid> authorized, Guid student) =>
        PlanStats(node, requested.ToDictionary(id => id, _ => student), authorized);
    /// <summary>Plan statistics for plans of several students; each plan must still belong to its expected owner.</summary>
    public static JsonNode PlanStats(JsonNode? node, IReadOnlyDictionary<Guid, Guid> owners, IReadOnlySet<Guid> authorized)
    {
        if (node is not JsonArray rows) throw Invalid();
        var seen = new HashSet<Guid>();
        var result = new JsonArray();
        foreach (var nodeRow in rows)
        {
            var row = Object(nodeRow);
            if (!TryId(row["planId"], out var id) || !owners.ContainsKey(id) || !seen.Add(id) || !Valid(row["missing"], "b")) throw Invalid();
            if (row["missing"]!.GetValue<bool>())
            {
                result.Add(Fields(row, "planId:g missing:b"));
                continue;
            }
            if (!authorized.Contains(id)) throw Invalid();
            RequireOwner(row, owners[id]);
            RequireEnum(row, "status", "Active", "Completed", "Ended");
            var output = Fields(row, "planId:g missing:b studentId:g status:s totalWords:n learnedWords:n learningProgress:r checkInDays:n elapsedDays:n checkInRate:r previouslyLearnedWords:n");
            if (row["elapsedDays"]!.GetValue<int>() < 1 || row["previouslyLearnedWords"]!.GetValue<int>() > row["learnedWords"]!.GetValue<int>()) throw Invalid();
            result.Add(output);
        }
        if (seen.Count != owners.Count) throw Invalid();
        return result;
    }
    /// <summary>Check-in calendar for one inclusive local-date range, in ascending order.</summary>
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
    /// <summary>Only the total; the entries stay on the per-student read.</summary>
    public static JsonNode ErrorProneSummary(JsonNode? node, Guid student, int size)
    {
        var page = ErrorProne(node, student, 1, size);
        return new JsonObject { ["total"] = page["total"]!.DeepClone() };
    }
    private static void AddCoverage(JsonObject source, JsonObject target)
    {
        foreach (var pair in Fields(source, "stateCoverageStart:t? answerCoverageStart:t? knownStateLogCount:l unknownStateLogCount:l historyInsufficient:b"))
            target[pair.Key] = pair.Value?.DeepClone();
    }
    private static JsonObject Plan(JsonObject data, Guid student)
    {
        RequireOwner(data, student);
        var result = Fields(data, "id:g studentId:g bookId:s dailyNewWords:n controller:s controllerTeacherId:g? status:s startDate:d totalWords:n version:n createdAt:t updatedAt:t");
        RequireEnum(data, "status", "Active", "Completed", "Ended");
        RequireEnum(data, "controller", "Student", "Teacher");
        if (data["dailyNewWords"]!.GetValue<int>() is < 1 or > 200) throw Invalid();
        if ((data["controller"]!.GetValue<string>() == "Teacher") != (data["controllerTeacherId"] is not null)) throw Invalid();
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
            "g" => TryId(node, out _),
            "b" => value.TryGetValue<bool>(out _),
            "i" => value.TryGetValue<int>(out _),
            "n" => value.TryGetValue<int>(out var count) && count >= 0,
            "l" => value.TryGetValue<long>(out var longCount) && longCount >= 0,
            "q" => value.TryGetValue<double>(out var ratio) && double.IsFinite(ratio) && ratio is >= 0 and <= 1,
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
