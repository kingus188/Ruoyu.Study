using System.Net;
using System.Text.Json;

namespace WebApi.Services;

public enum ConsoleAssignOutcome
{
    Created,
    /// <summary>The provider rejected this Portal's credential (401/403).</summary>
    NotAuthorized,
    /// <summary>The provider refused this group (400/403 student_conflict/404/409); <c>ErrorKind</c> says why.</summary>
    Rejected,
    Unavailable,
}

public sealed record ConsoleAssignResult(ConsoleAssignOutcome Outcome, IReadOnlyList<string> CreatedItemIds, string? ErrorKind);

/// <summary>
/// Creates mistake items from an Upload Record for the console (ADR-0030), through
/// <c>POST /api/mistakes/upload</c>. Emenda authenticates this Portal with its per-caller
/// credential (ADR-0031). The Portal validates the upload revision before sending the
/// image paths that Emenda Standalone accepts.
/// </summary>
public sealed class ConsoleMistakeClient(HttpClient http, ILogger<ConsoleMistakeClient> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ConsoleAssignResult> SubmitAsync(
        Guid studentId, Guid recordId, int subject, int grade, IReadOnlyList<string> imagePaths,
        string? comments, CancellationToken ct)
    {
        var payload = new
        {
            studentId = studentId.ToString(),
            subject,
            grade,
            imagePaths,
            rootCause = comments,
            sourceUploadId = recordId.ToString(),
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/mistakes/upload")
        {
            Content = JsonContent.Create(payload, options: Json),
        };

        try
        {
            using var response = await http.SendAsync(request, ct);
            JsonElement body = default;
            try
            {
                body = await response.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
            {
                // An unreadable body is judged by its status alone.
            }

            var errorKind = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("errorKind", out var kind) && kind.ValueKind == JsonValueKind.String
                ? kind.GetString()
                : null;

            if (response.IsSuccessStatusCode && body.ValueKind == JsonValueKind.Object
                && body.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
                && data.TryGetProperty("createdItemIds", out var ids) && ids.ValueKind == JsonValueKind.Array)
            {
                return new(ConsoleAssignOutcome.Created, ids.EnumerateArray().Select(i => i.GetString() ?? string.Empty).ToList(), null);
            }

            logger.LogWarning("Console mistake assignment failed: {Status} {ErrorKind}", (int)response.StatusCode, errorKind ?? "-");
            var outcome = (response.StatusCode, errorKind) switch
            {
                (HttpStatusCode.Forbidden, "student_conflict") => ConsoleAssignOutcome.Rejected,
                (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, _) => ConsoleAssignOutcome.NotAuthorized,
                (HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.NotFound, _) => ConsoleAssignOutcome.Rejected,
                _ => ConsoleAssignOutcome.Unavailable,
            };
            return new(outcome, [], errorKind);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning("Console mistake assignment failed: {Error}", ex.GetType().Name);
            return new(ConsoleAssignOutcome.Unavailable, [], null);
        }
    }
}
