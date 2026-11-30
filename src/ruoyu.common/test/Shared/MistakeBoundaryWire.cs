using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace Ruoyu.Study.PortalBoundary.Tests;

public sealed class MistakeBoundaryWire : HttpMessageHandler
{
    public const string Canary = "synthetic-provider-message-cookie-signed-url-canary";
    private string fault = "success"; private int failAt = int.MaxValue; private int calls; private int unsafeCalls;
    public Uri? DeleteEndpoint { get; init; }
    public int Calls => calls; public int UnsafeCalls => unsafeCalls;
    public TaskCompletionSource Entered { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Canceled { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public void Reset(string value, int at)
    {
        fault = value; failAt = at; calls = 0; unsafeCalls = 0;
        Entered = new(TaskCreationOptions.RunContinuationsAsynchronously); Canceled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var count = Interlocked.Increment(ref calls);
        if (request.Method != HttpMethod.Get) Interlocked.Increment(ref unsafeCalls);
        if (fault == "concurrent" && request.RequestUri!.Query.Contains("bad")) throw new HttpRequestException(Canary);
        if (DeleteEndpoint != null && request.Method == HttpMethod.Delete)
        {
            using var actual = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(3) };
            using var copy = new HttpRequestMessage(HttpMethod.Delete, DeleteEndpoint);
            if (request.Content != null) copy.Content = new ByteArrayContent(await request.Content.ReadAsByteArrayAsync(ct));
            return await actual.SendAsync(copy, ct);
        }
        HttpResponseMessage response;
        if (count == failAt)
        {
            if (fault == "transport") throw new HttpRequestException("https://provider.fixture.invalid/unknown?signature=" + Canary, new Exception("Bearer " + Canary + "; Cookie=" + Canary));
            if (fault == "timeout") throw new OperationCanceledException(Canary);
            if (fault == "cancel-send")
            {
                Entered.TrySetResult();
                try { await Task.Delay(Timeout.InfiniteTimeSpan, ct); }
                finally { if (ct.IsCancellationRequested) Canceled.TrySetResult(); }
            }
            response = fault switch
            {
                "schema" => Json(200, "{}"), "media" => Json(200, "{}", "text/plain"), "empty" => Json(200, ""),
                "problem" => Json(400, "{\"title\":\"" + Canary + "\"}"),
                "400" => Json(400, "{\"success\":false,\"message\":\"" + Canary + "\"}"),
                "409" => Json(409, "{\"success\":false,\"errorKind\":\"" + Canary + "\"}"),
                "cancel-read" => new(HttpStatusCode.OK) { Content = new BoundaryBlockedContent(Entered, Canceled) },
                _ => Json(int.Parse(fault), Canary)
            };
        }
        else
        {
            var key = request.RequestUri!.AbsolutePath switch
            {
                "/api/mistakes" => "page",
                "/api/mistakes/reanalyze/jobs" or "/api/mistakes/reanalyze/active" => "jobs",
                "/api/mistakes/presigned-url" => "presigned", var path when path.EndsWith("/reanalyze") => "reanalyze",
                _ => request.Method == HttpMethod.Delete ? "delete" : "item"
            };
            var fixture = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures/mistake-http-v1-consumer.json")))![key]!.DeepClone().AsObject();
            if (key == "presigned") fixture["url"] = fault == "empty-presign" ? "" : "https://oss.example.invalid/safe";
            if (key == "delete") fixture["success"] = fault != "false";
            if (key == "item" && fault == "confirmed") fixture["reviewStatus"] = 2;
            response = Json(200, new JsonObject { ["success"] = true, ["data"] = fixture }.ToJsonString());
        }
        response.RequestMessage = request; return response;
    }
    private static HttpResponseMessage Json(int status, string text, string media = "application/json") => new((HttpStatusCode)status) { Content = new StringContent(text, Encoding.UTF8, media) };
}
