using System.Security.Claims;
using System.Net.Http.Json;
using System.Text.Json;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace WebApi.Services;

/// <summary>Send server-resolved actor and student assertions using independent service credentials.</summary>
public sealed class AiTutorCollectionClient(IHttpClientFactory clients)
{
    internal TimeSpan OperationTimeout { get; init; } = TimeSpan.FromSeconds(10);
    internal const string ClientName = "AiTutorCollection";
    public async Task<Guid> RegisterAsync(HttpContext context, StudentInfo student, CancellationToken ct)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(OperationTimeout);
        ct = budget.Token;
        var id = Guid.NewGuid();
        try
        {
            using var request = Request(context, HttpMethod.Post, "api/mistakes/conversation-collections");
            request.Content = JsonContent.Create(new { operationId = id, studentId = student.Id, grade = student.Grade, actorId = Actor(context), ownerId = AiTutorStudentContext.Owner(student) });
            using var client = clients.CreateClient(ClientName);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            var data = await DataAsync(response, ct);
            if (!response.IsSuccessStatusCode || data.GetProperty("operationId").GetGuid() != id) throw new InvalidDataException("Collection registration failed.");
            return id;
        }
        catch (Exception error) when (error is HttpRequestException or IOException || error is OperationCanceledException && !ct.IsCancellationRequested)
        {
            // A lost response never changes the operation identity; read the original receipt.
            ct.ThrowIfCancellationRequested(); await StatusAsync(context, student.Id, id, ct); return id;
        }
    }
    public async Task<object> StatusAsync(HttpContext context, string studentId, Guid id, CancellationToken ct)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(OperationTimeout);
        ct = budget.Token;
        using var request = Request(context, HttpMethod.Get, $"api/mistakes/conversation-collections/{id:D}?studentId={Uri.EscapeDataString(studentId)}&actorId={Uri.EscapeDataString(Actor(context))}");
        using var client = clients.CreateClient(ClientName);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        var data = await DataAsync(response, ct);
        if (!response.IsSuccessStatusCode || data.GetProperty("operationId").GetGuid() != id || !string.Equals(data.GetProperty("studentId").GetString(), studentId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Collection is not available in this student scope.");
        var status = data.GetProperty("status").GetString();
        if (status is not ("pending" or "running" or "completed" or "failed" or "stopped")) throw new InvalidDataException("Invalid collection status.");
        var collected = 0; var updated = 0;
        if (data.TryGetProperty("result", out var result) && result.ValueKind != JsonValueKind.Null)
        {
            if (!result.GetProperty("collected").TryGetInt32(out collected) || !result.GetProperty("updated").TryGetInt32(out updated) || collected is < 0 or > 10 || updated is < 0 or > 10) throw new InvalidDataException("Invalid collection result.");
        }
        return new { status, collected, updated };
    }
    public async Task StopAsync(HttpContext context, string studentId, CancellationToken ct)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(OperationTimeout);
        ct = budget.Token;
        using var request = Request(context, HttpMethod.Post, "api/mistakes/conversation-collections/stop");
        request.Content = JsonContent.Create(new { studentId, actorId = Actor(context) });
        using var client = clients.CreateClient(ClientName); using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        var data = await DataAsync(response, ct);
        if (!response.IsSuccessStatusCode || !data.TryGetProperty("stopped", out var stopped) || stopped.ValueKind != JsonValueKind.True) throw new InvalidDataException("Collection stop was not acknowledged.");
    }
    public async Task<object> SaveAnalysisAsync(HttpContext context, string studentId, Guid id, JsonElement input, CancellationToken ct)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(OperationTimeout);
        ct = budget.Token;
        var hash = AiTutorJson.String(input, "evidenceHash"); var model = AiTutorJson.String(input, "model"); var content = AiTutorJson.String(input, "content");
        if (hash is not { Length: 64 } || !hash.All(char.IsAsciiHexDigit) || model is not { Length: > 0 and <= 32 } || content is null || AiTutorJson.CodePoints(content) is < 1 or > 8000
            || !input.TryGetProperty("version", out var version) || !version.TryGetInt32(out var number) || number != 1) throw new ArgumentException("Invalid analysis.");
        using var request = Request(context, HttpMethod.Post, $"api/mistakes/{id:D}/conversation-analysis");
        request.Content = JsonContent.Create(new { studentId, actorId = Actor(context), evidenceHash = hash, version = 1, model, content });
        using var client = clients.CreateClient(ClientName); using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.Conflict) throw new AiTutorCollectionException(409, "EVIDENCE_CHANGED");
        var data = await DataAsync(response, ct);
        if (!response.IsSuccessStatusCode || !data.TryGetProperty("saved", out var saved) || saved.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw new InvalidDataException("Invalid analysis receipt.");
        return new { saved = saved.GetBoolean(), evidenceHash = hash };
    }
    internal static string Actor(HttpContext context)
        => StudentAuthorizationService.GetAccountId(context.User) is { Length: > 0 and <= 128 } actor && !actor.Any(char.IsControl)
            ? actor : throw new UnauthorizedAccessException();

    private static HttpRequestMessage Request(HttpContext context, HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Accept.ParseAdd("application/json"); return request;
    }
    private static async Task<JsonElement> DataAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
            throw new AiTutorCollectionException(response.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden ? 404 : 502,
                response.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden ? "QUESTION_OPERATION_NOT_FOUND" : "QUESTION_COLLECTION_UNAVAILABLE");
        if (!AiTutorJson.IsJson(response.Content.Headers.ContentType?.ToString(), response.Content.Headers.ContentEncoding)) throw new InvalidDataException("Invalid collection response.");
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var bytes = await AiTutorJson.ReadAsync(stream, response.Content.Headers.ContentLength, ct, 32 * 1024) ?? throw new InvalidDataException("Collection response too large.");
        using var json = AiTutorJson.Parse(bytes);
        if (!json.RootElement.TryGetProperty("success", out var success) || success.ValueKind != JsonValueKind.True || !json.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Collection request rejected.");
        return data.Clone();
    }
}

internal sealed class AiTutorCollectionException(int statusCode, string code) : Exception(code)
{
    internal int StatusCode { get; } = statusCode;
    internal string Code { get; } = code;
}
