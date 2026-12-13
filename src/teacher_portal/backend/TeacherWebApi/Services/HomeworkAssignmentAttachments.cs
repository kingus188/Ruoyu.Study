using System.Text.Json.Nodes;
using Ruoyu.Study.Common.Services;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace TeacherWebApi.Services;

public static class HomeworkAssignmentAttachments
{
    public static readonly HomeworkJsonParser.FieldDefinition[] Fields =
    {
        new("assignmentImagePartIds", HomeworkJsonParser.FieldType.StringArray),
        new("assignmentImagePaths", HomeworkJsonParser.FieldType.StringArray),
        new("assignmentLinks", HomeworkJsonParser.FieldType.StringArray),
    };

    public static async Task<JsonArray?> BuildAsync(JsonObject input, JsonObject? existing,
        Guid homeworkId, string studentId, IStudentHttpClient? studentClient, CancellationToken ct,
        Func<List<string>, Task>? registerUploads = null, bool published = false)
    {
        if (!Fields.Any(field => input.ContainsKey(field.CanonicalName))) return null;
        var old = existing?["attachments"] as JsonArray ?? new JsonArray();
        var oldPaths = old.OfType<JsonObject>().Where(a => a["kind"]?.GetValue<string>() == "image")
            .Select(a => a["imagePath"]!.GetValue<string>()).ToList();
        var paths = Strings(input, "assignmentImagePaths") ?? oldPaths;
        if (paths.Any(path => !oldPaths.Contains(path, StringComparer.Ordinal)))
            throw new ArgumentException("HOMEWORK_INVALID_IMAGE_PATH");
        var parts = (Strings(input, "assignmentImagePartIds") ?? new()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (parts.Any(part => !Guid.TryParseExact(part, "N", out _)))
            throw new ArgumentException("HOMEWORK_INVALID_IMAGE_PATH");
        var links = Strings(input, "assignmentLinks") ?? old.OfType<JsonObject>()
            .Where(a => a["kind"]?.GetValue<string>() == "link").Select(a => a["url"]!.GetValue<string>()).ToList();
        // The exercise belongs to the original report revision. Keep its URL and label across edits.
        static bool IsExercise(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.AbsolutePath.StartsWith("/api/students/", StringComparison.Ordinal)
            && uri.AbsolutePath.Contains("/analysis-reports/", StringComparison.Ordinal)
            && uri.Query.EndsWith("&exercise=1", StringComparison.Ordinal);
        var exercises = old.OfType<JsonObject>().Where(a => a["kind"]?.GetValue<string>() == "link"
            && IsExercise(a["url"]!.GetValue<string>())).ToArray();
        if (links.Any(link => IsExercise(link.Trim()) && !exercises.Any(e => e["url"]!.GetValue<string>() == link.Trim())))
            throw new ArgumentException("HOMEWORK_INVALID_LINK");
        links.RemoveAll(url => IsExercise(url.Trim()));
        if (paths.Count + parts.Count > 9 || links.Count + exercises.Length > 10)
            throw new ArgumentException("HOMEWORK_INVALID_ATTACHMENT_COUNT");
        if (links.Any(url => url.Length > 2048 || url.Any(char.IsControl)
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || string.IsNullOrEmpty(uri.Host) || uri.UserInfo.Length > 0))
            throw new ArgumentException("HOMEWORK_INVALID_LINK");
        if (parts.Count > 0)
        {
            if (!Guid.TryParse(studentId, out var canonicalStudent) || canonicalStudent == Guid.Empty)
                throw new ArgumentException("HOMEWORK_INVALID_STUDENT_ID");
            if (studentClient == null) throw new InvalidOperationException("Student client is required");
            var expected = parts.Select(part => $"uploads/homework_assignments/{homeworkId:D}/{canonicalStudent:D}/{Guid.ParseExact(part, "N"):N}.jpg").ToList();
            if (!published)
            {
                if (registerUploads == null) throw new InvalidOperationException("Durable upload registration is required");
                await registerUploads(expected);
                var result = await studentClient.PromoteHomeworkAssignmentImagesAsync(studentId, homeworkId.ToString(), parts, ct);
                if (!result.Success || !result.ImagePaths.SequenceEqual(expected, StringComparer.Ordinal))
                    throw new ArgumentException("HOMEWORK_IMAGE_PROMOTION_FAILED");
            }
            // A published worksheet verifies these deterministic references against its original receipt.
            paths = paths.Concat(expected).Distinct(StringComparer.Ordinal).ToList();
        }
        var attachments = new JsonArray();
        foreach (var path in paths) attachments.Add(new JsonObject { ["kind"] = "image", ["imagePath"] = path });
        foreach (var exercise in exercises)
            attachments.Add(new JsonObject { ["kind"] = "link", ["url"] = exercise["url"]!.DeepClone(),
                ["displayName"] = exercise["displayName"]?.DeepClone() });
        foreach (var url in links) attachments.Add(new JsonObject { ["kind"] = "link", ["url"] = url.Trim() });
        return attachments;
    }

    public static async Task RegisterUploadsAsync(HomeworkProxyService proxy, Guid homeworkId, string studentId,
        Guid actorId, List<string> paths, CancellationToken ct)
    {
        using var content = System.Net.Http.Json.JsonContent.Create(new { homeworkId, studentId, actorId, imagePaths = paths });
        using var response = await proxy.ForwardWithPathAsync("POST", "api/homework/assignment-uploads", content, ct);
        if (!response.IsSuccessStatusCode) throw new ArgumentException("HOMEWORK_IMAGE_PROMOTION_FAILED");
    }

    private static List<string>? Strings(JsonObject input, string name) =>
        (input[name] as JsonArray)?.Select(node => node!.GetValue<string>()).ToList();
}
