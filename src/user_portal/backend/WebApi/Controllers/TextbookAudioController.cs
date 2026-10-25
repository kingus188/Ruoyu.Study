using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/textbook-audio")]
public sealed class TextbookAudioController(StudentAuthorizationService authorization, StudentTextbookAudioProxyService proxy) : ControllerBase
{
    [HttpGet("documents")]
    public Task<IActionResult> DocumentsAsync(CancellationToken ct) =>
        ReadAsync([], _ => "api/textbook-audio/documents", (data, _) => TextbookAudioProjection.Documents(data), ct);

    [HttpGet("documents/{documentId}/structure")]
    public Task<IActionResult> StructureAsync(string? documentId, CancellationToken ct) =>
        ReadAsync([documentId], ids => $"api/textbook-audio/documents/{ids[0]}/structure",
            (data, ids) => TextbookAudioProjection.Structure(data, ids[0]), ct);

    [HttpGet("nodes/{nodeId}/audio")]
    public Task<IActionResult> NodeAudioAsync(string? nodeId, CancellationToken ct) =>
        ReadAsync([nodeId], ids => $"api/textbook-audio/nodes/{ids[0]}/audio",
            (data, ids) => TextbookAudioProjection.NodeAudio(data, ids[0]), ct);

    [HttpGet("nodes/{nodeId}/audio/{audioId}/playback")]
    public Task<IActionResult> PlaybackAsync(string? nodeId, string? audioId, CancellationToken ct) =>
        ReadAsync([nodeId, audioId], ids => $"api/textbook-audio/nodes/{ids[0]}/audio/{ids[1]}/playback",
            (data, ids) => TextbookAudioProjection.Playback(data, ids[0], ids[1]), ct);

    /// <summary>Cumulative listening progress for one recording (ADR-0022), forwarded with the verified student only.</summary>
    [HttpPut("listening/{sessionId}")]
    public async Task<IActionResult> ListeningAsync(string? sessionId, CancellationToken ct)
    {
        if (!TryIds([sessionId], out var ids) || Request.ContentLength is > 4096) return StudentTextbookAudioProxyService.Error(400);
        JsonNode report;
        try { report = TextbookAudioProjection.ListeningReport(await Request.ReadFromJsonAsync<JsonElement>(ct)); }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { return StudentTextbookAudioProxyService.Error(400); }
        if (!Request.Query.TryGetValue("studentId", out var student) || student.Count != 1 || !Guid.TryParse(student[0], out var id) || id == Guid.Empty)
            return StudentTextbookAudioProxyService.Error(400);
        var canonical = await authorization.ValidateAsync(User, id.ToString("D"), ct);
        if (canonical is null || !Guid.TryParse(canonical, out var verified) || verified != id)
            return StudentAuthorizationService.StudentForbidden();
        return await proxy.PutAsync($"api/textbook-audio/listening/{ids[0]}?studentId={verified:D}", report, ct);
    }

    /// <summary>
    /// A media element cannot send the Portal bearer token, so the short-lived Doctheca token issued to an authorized
    /// playback request is the capability. No studentId, address or storage location is accepted.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("nodes/{nodeId}/audio/{audioId}/content")]
    public async Task<IActionResult> ContentAsync(string? nodeId, string? audioId, CancellationToken ct)
    {
        if (!TryIds([nodeId, audioId], out var ids) || !Request.Query.TryGetValue("token", out var token) || token.Count != 1)
            return StudentTextbookAudioProxyService.Error(400);
        if (!TextbookAudioProjection.IsToken(token[0])) return StudentTextbookAudioProxyService.Error(404);
        return await proxy.RelayContentAsync(HttpContext, ids[0], ids[1], token[0]!, ct);
    }

    private async Task<IActionResult> ReadAsync(string?[] values, Func<string[], string> path,
        Func<JsonElement, string[], JsonNode> project, CancellationToken ct)
    {
        if (!TryIds(values, out var ids) || !Request.Query.TryGetValue("studentId", out var student) || student.Count != 1
            || !Guid.TryParse(student[0], out var id) || id == Guid.Empty)
            return StudentTextbookAudioProxyService.Error(400);
        var canonical = await authorization.ValidateAsync(User, id.ToString("D"), ct);
        if (canonical is null || !Guid.TryParse(canonical, out var verified) || verified != id)
            return StudentAuthorizationService.StudentForbidden();
        return await proxy.GetAsync(path(ids) + "?studentId=" + verified.ToString("D"), data => project(data, ids), ct);
    }

    private static bool TryIds(string?[] values, out string[] ids)
    {
        ids = new string[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            if (!TextbookAudioProjection.TryId(values[i], out var id)) return false;
            ids[i] = id;
        }
        return true;
    }
}
