using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Services;

/// <summary>Credential-free, read-only adapter. Never logs or returns upstream error details.</summary>
public sealed class StudentTextbookAudioProxyService(IHttpClientFactory clients)
{
    public async Task<IActionResult> GetAsync(HttpContext context, string book, string unit, string? track,
        string student, int page, int size, CancellationToken ct)
    {
        var path = "api/textbook-audio/books/" + Uri.EscapeDataString(book) + "/units/" + Uri.EscapeDataString(unit) + "/tracks";
        path += track is null ? $"?studentId={student}&page={page}&size={size}"
            : "/" + Uri.EscapeDataString(track) + "/playback?studentId=" + student;
        try
        {
            using var client = clients.CreateClient("StudentTextbookAudio");
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (client.Timeout != Timeout.InfiniteTimeSpan) deadline.CancelAfter(client.Timeout);
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            var status = (int)response.StatusCode;
            if (status != 200)
            {
                if (status == 429 && RetryAfter(response) is { } seconds)
                    context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                return Error(status is 400 or 404 or 422 or 429 ? status : 503);
            }
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: deadline.Token);
            if (!document.RootElement.GetProperty("success").GetBoolean()) return Error(503);
            var data = document.RootElement.GetProperty("data");
            return new OkObjectResult(new JsonObject { ["success"] = true, ["data"] = track is null
                ? TextbookAudioProjection.Page(data, book, unit, page, size) : TextbookAudioProjection.Playback(data, track) });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException
            or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or ArgumentException or NotSupportedException) { ct.ThrowIfCancellationRequested(); }
        return Error(503);
    }

    private static int? RetryAfter(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Retry-After", out var values)) return null;
        var headers = values.ToArray();
        if (headers.Length != 1 || !System.Net.Http.Headers.RetryConditionHeaderValue.TryParse(headers[0], out var retry)) return null;
        var seconds = retry.Delta?.TotalSeconds ?? (retry.Date - DateTimeOffset.UtcNow)?.TotalSeconds;
        return seconds is > 0 and <= 86400 ? (int)Math.Ceiling(seconds.Value) : null;
    }

    public static IActionResult Error(int status) => new ObjectResult(new
    {
        success = false,
        errorCode = status switch
        {
            400 => "TEXTBOOK_AUDIO_INVALID_REQUEST", 404 => "TEXTBOOK_AUDIO_NOT_FOUND",
            422 => "TEXTBOOK_AUDIO_BOOK_DISABLED", 429 => "TEXTBOOK_AUDIO_RATE_LIMITED", _ => "TEXTBOOK_AUDIO_UNAVAILABLE"
        },
        message = status switch
        {
            400 => "Textbook audio request is invalid.", 404 => "Textbook audio was not found.",
            422 => "The textbook is disabled.", 429 => "Too many textbook audio requests. Retry later.",
            _ => "Textbook audio is temporarily unavailable."
        }
    }) { StatusCode = status };
}
