using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Services;

/// <summary>Credential-free, read-only adapter. Never logs or returns upstream error details or playback tokens.</summary>
public sealed partial class StudentTextbookAudioProxyService(IHttpClientFactory clients)
{
    internal const string JsonClient = "StudentTextbookAudio";
    internal const string ContentClient = "StudentTextbookAudioContent";

    // A 50-level structure tree nests beyond the default JSON depth of 64.
    private static readonly JsonDocumentOptions ReadOptions = new() { MaxDepth = 256 };
    private static readonly JsonSerializerOptions WriteOptions = new() { MaxDepth = 256 };

    public async Task<IActionResult> GetAsync(string path, Func<JsonElement, JsonNode> project, CancellationToken ct)
    {
        try
        {
            using var client = clients.CreateClient(JsonClient);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (client.Timeout != Timeout.InfiniteTimeSpan) deadline.CancelAfter(client.Timeout);
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            var status = (int)response.StatusCode;
            if (status != 200) return Error(status is 400 or 404 ? status : 503);
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            using var document = await JsonDocument.ParseAsync(stream, ReadOptions, deadline.Token);
            if (!document.RootElement.GetProperty("success").GetBoolean()) return Error(503);
            var body = new JsonObject { ["success"] = true, ["data"] = project(document.RootElement.GetProperty("data")) };
            return new ContentResult { StatusCode = 200, ContentType = "application/json; charset=utf-8", Content = body.ToJsonString(WriteOptions) };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException
            or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or ArgumentException or NotSupportedException) { ct.ThrowIfCancellationRequested(); }
        return Error(503);
    }

    /// <summary>Forwards a listening report; Student answers 204 or a fixed error.</summary>
    public async Task<IActionResult> PutAsync(string path, JsonNode body, CancellationToken ct)
    {
        try
        {
            using var client = clients.CreateClient(JsonClient);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (client.Timeout != Timeout.InfiniteTimeSpan) deadline.CancelAfter(client.Timeout);
            using var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json") };
            using var response = await client.SendAsync(request, deadline.Token);
            var status = (int)response.StatusCode;
            return status == 204 ? new NoContentResult() : Error(status is 400 or 404 or 409 ? status : 503);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException) { ct.ThrowIfCancellationRequested(); }
        return Error(503);
    }

    /// <summary>Relays one byte request; failures after the first byte abort the connection instead of appending JSON.</summary>
    public async Task<IActionResult> RelayContentAsync(HttpContext context, string node, string audio, string token, CancellationToken ct)
    {
        using var client = clients.CreateClient(ContentClient);
        using var request = new HttpRequestMessage(HttpMethod.Get,
            TextbookAudioProjection.ContentPath(node, audio).TrimStart('/') + "?token=" + token);
        if (Range(context.Request) is { } range) request.Headers.TryAddWithoutValidation("Range", range);
        HttpResponseMessage response;
        try { response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException) { return Error(503); }
        using (response)
        {
            var status = (int)response.StatusCode;
            if (status == 404) return Error(404);
            var type = response.Content.Headers.ContentType?.MediaType;
            if (status is not (200 or 206 or 416) || status != 416 && !TextbookAudioProjection.IsAudioType(type)) return Error(503);
            Stream body;
            try { body = await response.Content.ReadAsStreamAsync(ct); }
            catch (Exception error) when (error is HttpRequestException or IOException) { ct.ThrowIfCancellationRequested(); return Error(503); }
            await using (body)
            {
                var output = context.Response;
                output.StatusCode = status;
                output.Headers.AcceptRanges = "bytes";
                if (response.Content.Headers.ContentRange is { } contentRange) output.Headers.ContentRange = contentRange.ToString();
                if (status == 416) return new EmptyResult();
                output.ContentType = type;
                output.ContentLength = response.Content.Headers.ContentLength;
                try { await body.CopyToAsync(output.Body, ct); }
                catch (Exception error) when (error is HttpRequestException or IOException && !ct.IsCancellationRequested) { context.Abort(); }
                return new EmptyResult();
            }
        }
    }

    public static IActionResult Error(int status) => new ObjectResult(new
    {
        success = false,
        errorCode = status switch
        {
            400 => "TEXTBOOK_AUDIO_INVALID_REQUEST", 404 => "TEXTBOOK_AUDIO_NOT_FOUND", 409 => "TEXTBOOK_LISTENING_CONFLICT",
            _ => "TEXTBOOK_AUDIO_UNAVAILABLE"
        },
        message = status switch
        {
            400 => "Textbook audio request is invalid.", 404 => "Textbook audio was not found.",
            409 => "The listening session belongs to another recording.",
            _ => "Textbook audio is temporarily unavailable."
        }
    }) { StatusCode = status };

    // Forward one well-formed single byte range; anything else is ignored and yields the full representation.
    private static string? Range(HttpRequest request) => request.Headers.Range is { Count: 1 } values
        && values[0] is { Length: <= 64 } value && SingleRange().IsMatch(value) ? value : null;

    [GeneratedRegex("^bytes=(?:[0-9]{1,18}-[0-9]{0,18}|-[0-9]{1,18})$")]
    private static partial Regex SingleRange();
}
