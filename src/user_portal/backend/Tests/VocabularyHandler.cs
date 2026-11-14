using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace WebApi.Tests;

public sealed class VocabularyHandler : HttpMessageHandler
{
    public sealed record Captured(string Path, JsonObject? Body, bool HasCredentials);
    public List<Captured> Requests { get; } = new();
    public Dictionary<string, JsonNode?> RoutedData { get; } = new();
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public JsonObject? Plan { get; set; }
    public JsonNode? Data { get; set; }
    public int Status { get; set; } = 200;
    public string Code { get; set; } = "VOCAB_PLAN_VERSION_CONFLICT";
    public string? Failure { get; set; }
    public Func<HttpRequestMessage, CancellationToken, Task>? BeforeReply { get; set; }
    /// <summary>Raw multipart bodies (photo import), in order; they are not JSON.</summary>
    public List<string> Multipart { get; } = new();
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        JsonObject? body = null;
        if (request.Content?.Headers.ContentType?.MediaType == "multipart/form-data")
            Multipart.Add(await request.Content.ReadAsStringAsync(ct));
        else if (request.Content != null)
            body = JsonNode.Parse(await request.Content.ReadAsStringAsync(ct)) as JsonObject;
        Requests.Add(new(request.RequestUri!.PathAndQuery, body, request.Headers.Authorization != null
            || request.Headers.Any(header => header.Key.Contains("Secret", StringComparison.OrdinalIgnoreCase))));
        if (BeforeReply is { } wait) await wait(request, ct);
        if (Failure == "cancel")
        {
            Entered.TrySetResult();
            try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) { Cancelled.TrySetResult(); throw; }
        }
        if (Failure == "network") throw new HttpRequestException("private");
        if (Failure == "timeout") throw new TaskCanceledException("private");
        if (Failure == "malformed") return new(HttpStatusCode.OK) { Content = new StringContent("private malformed") };
        JsonNode? data = Data?.DeepClone() ?? (request.RequestUri.AbsolutePath.EndsWith("batch-get") ?
            new JsonObject { ["plans"] = Plan == null ? new JsonArray() : new JsonArray(Plan.DeepClone()) } :
            request.RequestUri.AbsolutePath.EndsWith("/plan") ? new JsonObject { ["active"] = Plan?.DeepClone(), ["latestFinished"] = null } :
            request.RequestUri.AbsolutePath.EndsWith("/units") ? new JsonObject { ["units"] = new JsonArray() } :
            new JsonObject { ["books"] = new JsonArray() });
        foreach (var pair in RoutedData) if (request.RequestUri.AbsolutePath.EndsWith(pair.Key)) data = pair.Value?.DeepClone();
        var result = Status == 200 ? new JsonObject { ["success"] = true, ["data"] = data } :
            new JsonObject { ["success"] = false, ["code"] = Code, ["message"] = "private upstream body" };
        return new((HttpStatusCode)Status) { Content = new StringContent(result.ToJsonString(), Encoding.UTF8, "application/json") };
    }
}
