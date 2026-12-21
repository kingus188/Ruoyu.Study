using Ruoyu.Study.PortalAuthBff.Shared.Sessions;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;

[ApiController]
[Authorize]
[Route("api/agent-questions")]
public abstract partial class AgentQuestionsControllerBase(AgentGateway gateway) : ControllerBase
{
    public sealed record Callback([property: JsonPropertyName("user_id")] string UserId);
    protected string Account => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? "";
    protected virtual int[]? AssignedSubjects() => null;
    protected abstract Task<bool> EligibleAsync(string account, CancellationToken ct);
    protected abstract Task<AgentSelection?> ResolveAsync(string studentId, int? subject, CancellationToken ct);

    [HttpPost("roles"), AllowAnonymous]
    public async Task<IActionResult> RolesAsync([FromBody] Callback request, CancellationToken ct)
    {
        if (!gateway.TrustedCallback(HttpContext.Connection.RemoteIpAddress)) return NotFound();
        bool allowed = Guid.TryParse(request.UserId, out _) && gateway.Allowed(request.UserId)
            && await EligibleAsync(request.UserId, ct);
        return Ok(new { roles = allowed ? new[] { gateway.Role } : Array.Empty<string>() });
    }

    [HttpGet("enabled")]
    public async Task<IActionResult> EnabledAsync(CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        bool enabled = gateway.Allowed(Account) && await EligibleAsync(Account, ct);
        return Ok(new { enabled, subjects = enabled ? AssignedSubjects() : null });
    }

    [HttpPost("forget")]
    public async Task<IActionResult> ForgetAsync(CancellationToken ct)
    {
        gateway.Forget(Account, Source());
        if (HttpContext.RequestServices.GetService<PortalSessionManager>() is { } manager)
            await manager.ForgetAsync(Request,Account,ct);
        if (AgentContextStore.BrowserKey(Request, Account) is { } key) Contexts.Forget(key);
        return NoContent();
    }

    private string Source() => AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var value)
        && value.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase) ? value.Parameter ?? "" : "";

    // Only the routes below may reach the fixed upstream. No arbitrary URL, claims or context are forwarded.
    [HttpPost("chat/stream"), HttpPost("chat"), HttpPost("files")]
    [HttpGet("conversations"), HttpGet("conversations/search")]
    [HttpGet("conversations/{id}"), HttpDelete("conversations/{id}")]
    [HttpGet("conversations/{id}/stream"), HttpPost("conversations/{id}/cancel")]
    [HttpGet("files/{id}/download")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> ForwardAsync([FromQuery] string studentId, [FromQuery] int? subject,
        [FromRoute] string? id, CancellationToken ct)
    {
        Response.Headers.CacheControl = "private, no-store";
        if (!gateway.Allowed(Account)) return NotFound();
        if (Request.Query.Any(q => q.Value.Count != 1) || (id != null && !ValidId(id))) return BadRequest();
        var route = ControllerContext.ActionDescriptor.AttributeRouteInfo!.Template!;
        string path = route.Split("agent-questions/", StringSplitOptions.None)[^1]
            .Replace("{id}", id, StringComparison.Ordinal);
        return await ExecuteAsync(path, studentId, subject, ct);
    }

    private async Task<IActionResult> ExecuteAsync(string path, string studentId, int? subject, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromMinutes(5));
        try
        {
            var selection = await ResolveAsync(studentId, subject, deadline.Token);
            if (selection == null) { gateway.Forget(Account, Source()); return Forbid(); }
            var token = await gateway.ExchangeAsync(Account, Source(), deadline.Token);
            if (token == null) return Forbid();
            var remaining = token.Expires - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero) return Forbid();
            deadline.CancelAfter(remaining);
            using var body = await BuildAsync(path, selection, deadline.Token);
            bool download = path.EndsWith("/download", StringComparison.Ordinal);
            if (download)
            {
                string cid = Request.Query["conversationId"].ToString();
                if (!ValidId(cid)) return BadRequest();
                path += "?conversationId=" + Uri.EscapeDataString(cid);
            }
            if (path == "conversations/search")
            {
                string keyword = Request.Query["keyword"].ToString();
                if (string.IsNullOrWhiteSpace(keyword) || keyword.Length > 100) return BadRequest();
                path += "?keyword=" + Uri.EscapeDataString(keyword);
            }
            if (path == "conversations" || path.StartsWith("conversations/search?", StringComparison.Ordinal))
            {
                if (!int.TryParse(Request.Query["skip"].FirstOrDefault() ?? "0", out int skip) || skip < 0) return BadRequest();
                path += (path.Contains('?') ? "&" : "?") + $"skip={skip}&take=30";
            }
            using var response = await gateway.SendAsync(new HttpMethod(Request.Method), path, selection,
                token, body, deadline.Token);
            if (!response.IsSuccessStatusCode)
            {
                int status = (int)response.StatusCode;
                if (status is 401 or 403) gateway.Forget(Account, Source());
                return StatusCode(status switch { 401 => 403, 400 or 403 or 404 or 409 or 413 or 429 => status, _ => 502 });
            }
            if (!response.Headers.TryGetValues("X-OpenAgent-Contract", out var versions)
                || !versions.SequenceEqual(["1"])) return StatusCode(502);
            if ((int)response.StatusCode == 204) return NoContent();
            if (path.EndsWith("/stream", StringComparison.Ordinal))
            {
                var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
                Response.ContentType = "text/event-stream";
                Response.Headers["X-Accel-Buffering"] = "no";
                await AgentStream.CopyAsync(stream, Response, async () =>
                    await ContextValidAsync(deadline.Token) && (await ResolveAsync(studentId, subject, deadline.Token))?.ScopeId == selection.ScopeId, deadline.Token);
                return new EmptyResult();
            }
            if (download)
            {
                Response.ContentType = "application/octet-stream";
                Response.Headers.ContentDisposition = "attachment";
                await response.Content.CopyToAsync(Response.Body, deadline.Token);
                return new EmptyResult();
            }
            if (Request.Method == "DELETE" || path.EndsWith("/cancel", StringComparison.Ordinal))
                return NoContent();
            var result = await response.Content.ReadFromJsonAsync<JsonElement>(deadline.Token);
            return Ok(AgentStream.Project(result));
        }
        catch (InvalidDataException) { return BadRequest(); }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException
            or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            if (Response.HasStarted || ct.IsCancellationRequested) { HttpContext.Abort(); return new EmptyResult(); }
            return StatusCode(ex is OperationCanceledException ? 504 : 502);
        }
    }

    private static bool ValidId(string id) => Regex.IsMatch(id, @"\A[a-zA-Z0-9_-]{1,128}\z");

    private async Task<HttpContent?> BuildAsync(string path, AgentSelection selection, CancellationToken ct)
    {
        if (path == "files")
        {
            if (!Request.HasFormContentType) throw new InvalidDataException();
            var form = await Request.ReadFormAsync(ct);
            if (form.Files.Count != 1 || form.Files[0].Length is 0 or > 10485760) throw new InvalidDataException();
            var file = form.Files[0];
            if (file.ContentType is not ("image/jpeg" or "image/png" or "application/pdf"))
                throw new InvalidDataException();
            var upload = new MultipartFormDataContent();
            var content = new StreamContent(file.OpenReadStream());
            content.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
            upload.Add(content, "file", file.ContentType switch
                { "image/jpeg" => "image.jpg", "image/png" => "image.png", _ => "document.pdf" });
            return upload;
        }
        if (path is not ("chat" or "chat/stream")) return null;
        if (!Request.HasJsonContentType() || Request.ContentLength > 65536) throw new InvalidDataException();
        try
        {
            using var doc = await JsonDocument.ParseAsync(Request.Body,
                new JsonDocumentOptions { MaxDepth = 4, AllowDuplicateProperties = false }, ct);
            var root = doc.RootElement;
            if (root.EnumerateObject().Any(p => p.Name is not ("message" or "conversationId" or "fileIds")))
                throw new InvalidDataException();
            string? message = root.GetProperty("message").GetString();
            if (string.IsNullOrWhiteSpace(message) || message.Length > 8000) throw new InvalidDataException();
            var context = new Dictionary<string, object> { ["agentId"] = gateway.Agent,
                ["scopeId"] = selection.ScopeId, ["externalContext"] = selection.Context };
            if (root.TryGetProperty("conversationId", out var conversation))
            {
                if (conversation.GetString() is not { Length: <= 64 } value || !ValidId(value)) throw new InvalidDataException();
                context["conversationId"] = value;
            }
            var fileIds = root.TryGetProperty("fileIds", out var files) ? files.Deserialize<string[]>() : [];
            if (fileIds == null || fileIds.Length > 4 || fileIds.Any(f => f == null || !ValidId(f))) throw new InvalidDataException();
            return JsonContent.Create(new { message, context, fileIds });
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        { throw new InvalidDataException("Invalid question.", ex); }
    }
}
