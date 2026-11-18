using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using WebApi.Services;

namespace WebApi.Controllers;

/// <summary>Rechecks durable collection authority without retaining or accepting a user credential.</summary>
[ApiController, AllowAnonymous, Route("api/ai-tutor/collection/authorize")]
public sealed class AiTutorCollectionAuthorizationController(AiTutorOptions options, IHttpClientFactory clients) : ControllerBase
{
    public sealed record AuthorizationRequest(string ActorId, string StudentId, string OwnerId);

    [HttpPost, RequestSizeLimit(4096)]
    public async Task<IActionResult> AuthorizeAsync([FromBody] AuthorizationRequest input, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var keys = Request.Headers["X-Question-Collection-Key"];
        if (!options.CollectMistakes || Request.Headers.ContainsKey("Origin") || Request.Headers.ContainsKey("Sec-Fetch-Site")
            || keys.Count != 1 || keys[0] is not { Length: >= 32 and <= 256 } key
            || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(key)), SHA256.HashData(Encoding.UTF8.GetBytes(options.CollectionKey))))
            return Unauthorized();
        if (!Valid(input.ActorId, 128) || !Valid(input.StudentId, 36) || !Valid(input.OwnerId, 256)) return BadRequest();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(10));
        var upstreamCt = budget.Token;
        try
        {
            using var client = clients.CreateClient("AiTutorCollectionAuthorization");
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/accounts/" + Uri.EscapeDataString(input.ActorId) + "/students");
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, upstreamCt);
            if (!response.IsSuccessStatusCode || !AiTutorJson.IsJson(response.Content.Headers.ContentType?.ToString(), response.Content.Headers.ContentEncoding))
                throw new InvalidDataException();
            await using var stream = await response.Content.ReadAsStreamAsync(upstreamCt);
            var bytes = await AiTutorJson.ReadAsync(stream, response.Content.Headers.ContentLength, upstreamCt, 256 * 1024) ?? throw new InvalidDataException();
            using var document = AiTutorJson.Parse(bytes);
            var root = document.RootElement;
            if (!root.TryGetProperty("success", out var success) || success.ValueKind != JsonValueKind.True
                || !root.TryGetProperty("data", out var data) || !data.TryGetProperty("students", out var associated)
                || associated.ValueKind != JsonValueKind.Array || associated.GetArrayLength() > 1000) throw new InvalidDataException();
            StudentInfo? student = null;
            foreach (var candidate in associated.EnumerateArray())
            {
                var id = AiTutorJson.String(candidate, "id");
                if (!Valid(id, 36)) throw new InvalidDataException();
                if (string.Equals(id, input.StudentId, StringComparison.OrdinalIgnoreCase)) student = new StudentInfo { Id = id! };
            }
            upstreamCt.ThrowIfCancellationRequested();
            return Ok(new { authorized = student is not null && string.Equals(student.Id, input.StudentId, StringComparison.Ordinal)
                && string.Equals(AiTutorStudentContext.Owner(student), input.OwnerId, StringComparison.Ordinal) });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return StatusCode(502, new { code = "STUDENT_AUTHORIZATION_UNAVAILABLE" }); }
    }

    private static bool Valid(string? value, int maximum)
        => !string.IsNullOrWhiteSpace(value) && value.Length <= maximum && !value.Any(char.IsControl);
}
