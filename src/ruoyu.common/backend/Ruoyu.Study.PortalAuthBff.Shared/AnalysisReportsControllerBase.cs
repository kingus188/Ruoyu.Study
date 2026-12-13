using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Ruoyu.Study.PortalAuthBff.Shared;

[ApiController, Authorize, Route("api/students/{student:guid}/analysis-reports")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class AnalysisReportsControllerBase(
    IHttpClientFactory clients, IConfiguration config, string audience) : ControllerBase
{
    protected abstract Task<bool> MayReadAsync(Guid student, int? subject, CancellationToken ct);

    [HttpGet]
    public Task<IActionResult> List(Guid student, [Range(1, 9)] int? subject, [StringLength(64)] string? term,
        [Range(1, 100000)] int page = 1, CancellationToken ct = default) =>
        ReadAsync(student, subject, null, null, null, page, term, ct);

    [HttpGet("{id:guid}/revisions/{version:int:min(1)}")]
    public Task<IActionResult> Detail(Guid student, [Range(1, 9)] int? subject, Guid id, int version, CancellationToken ct) =>
        ReadAsync(student, subject, id, version, null, 1, null, ct);

    [HttpGet("{id:guid}/revisions/{version:int:min(1)}/files/{file:guid}")]
    public Task<IActionResult> Download(Guid student, [Range(1, 9)] int? subject, Guid id, int version, Guid file, CancellationToken ct) =>
        ReadAsync(student, subject, id, version, file, 1, null, ct);

    private async Task<IActionResult> ReadAsync(Guid student, int? subject, Guid? id, int? version,
        Guid? file, int page, string? term, CancellationToken ct)
    {
        try
        {
            if (!await MayReadAsync(student, subject, ct)) return Forbid();
            var key = config["AnalysisArchive:PortalKey"];
            if (key is not { Length: >= 32 and <= 4096 } || key.Any(c => c < '!' || c > '~'))
                return StatusCode(503);
            var path = $"api/students/{student:D}/analysis-reports";
            if (id.HasValue) path += $"/{id:D}/revisions/{version}";
            if (file.HasValue) path += $"/files/{file:D}";
            path += $"?page={page}";
            if (subject.HasValue) path += $"&subject={subject}";
            if (!string.IsNullOrWhiteSpace(term)) path += "&term=" + Uri.EscapeDataString(term);

            using var client = clients.CreateClient("AnalysisArchive");
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Headers.Add("X-Archive-Audience", audience);
            using var response = await client.SendAsync(request, ct);
            if (response.StatusCode != HttpStatusCode.OK)
                return StatusCode(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden
                    ? (int)response.StatusCode : 503);

            if (file.HasValue)
            {
                if (response.Content.Headers.ContentType?.MediaType != "application/octet-stream") return StatusCode(502);
                var bytes = await response.Content.ReadAsByteArrayAsync(ct);
                if (!bytes.AsSpan().StartsWith("%PDF-"u8)) return StatusCode(502);
                Response.Headers["X-Content-Type-Options"] = "nosniff";
                return File(bytes, "application/octet-stream", $"{file:D}.pdf");
            }

            using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
            var root = doc.RootElement;
            bool Matches(JsonElement item) => item.GetProperty("subject").GetInt32() is >= 1 and <= 9 &&
                (subject == null || item.GetProperty("subject").GetInt32() == subject);
            if (root.GetProperty("studentId").GetGuid() != student) return StatusCode(502);
            if (id.HasValue)
            {
                if (!Matches(root) || root.GetProperty("id").GetGuid() != id ||
                    root.GetProperty("revision").GetInt32() != version ||
                    root.GetProperty("body").TryGetProperty("evidence", out _) ||
                    root.GetProperty("files").EnumerateArray().Any(f =>
                        f.GetProperty("audience").GetString() is not "student" &&
                        !(audience == "teacher" && f.GetProperty("audience").GetString() == "teacher")))
                    return StatusCode(502);
            }
            else if (!root.GetProperty("items").EnumerateArray().All(Matches)) return StatusCode(502);
            return Ok(root.Clone());
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or KeyNotFoundException)
        { return StatusCode(502); }
        catch (HttpRequestException) { return StatusCode(503); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return StatusCode(503); }
    }
}
