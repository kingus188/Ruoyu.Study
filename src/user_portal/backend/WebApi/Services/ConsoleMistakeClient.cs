using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace WebApi.Services;

public enum ConsoleAssignOutcome
{
    Created,
    /// <summary>Mistake did not accept the administrator (401/403): its AdminAudience lacks this console.</summary>
    NotAuthorized,
    /// <summary>The record changed since it was read (409), or the request was refused (400).</summary>
    Rejected,
    Unavailable,
}

public sealed record ConsoleAssignResult(ConsoleAssignOutcome Outcome, IReadOnlyList<string> CreatedItemIds, string? ErrorKind);

/// <summary>
/// Creates mistake items from an Upload Record for the console (ADR-0030), through Mistake's
/// administrator-only <c>POST /api/mistakes/upload</c> in its managed form: the record's content
/// revision and a request key make a retry idempotent and a stale page fail instead of creating
/// items from images that changed. The administrator's own SignaCore access token is the Bearer,
/// so Mistake records who created the items.
/// </summary>
public sealed class ConsoleMistakeClient(HttpClient http, ILogger<ConsoleMistakeClient> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ConsoleAssignResult> SubmitAsync(
        string accessToken, Guid studentId, Guid recordId, Guid contentRevision, Guid requestKey,
        int subject, int grade, IReadOnlyList<string> imagePaths, string? comments, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/mistakes/upload")
        {
            Content = JsonContent.Create(new
            {
                expectedContentRevision = contentRevision,
                requestKey,
                studentId = studentId.ToString(),
                subject,
                grade,
                imagePaths,
                rootCause = comments,
                sourceUploadId = recordId.ToString(),
            }, options: Json),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using var response = await http.SendAsync(request, ct);
            JsonElement body = default;
            try
            {
                body = await response.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
            }
            catch (JsonException)
            {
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
            var outcome = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => ConsoleAssignOutcome.NotAuthorized,
                HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.NotFound => ConsoleAssignOutcome.Rejected,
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
