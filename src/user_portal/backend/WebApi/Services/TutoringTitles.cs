using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;

namespace WebApi.Services;

/// <summary>Bounded best-effort naming after Studia has committed the answer.</summary>
public sealed class TutoringTitles(IHttpClientFactory clients, TutoringRoute route, AiTutorOptions options,
    ILogger<TutoringTitles> log) : BackgroundService
{
    private sealed record Evidence(string[] Captions, int ImageCount, string Answer,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Model);
    private sealed record Job(string? Account, Guid Student, Guid Conversation, Guid Execution, Evidence Input,
        DateTimeOffset Deadline);
    private readonly Channel<Job> queue = Channel.CreateBounded<Job>(64);

    internal void Schedule(string? account, Guid student, Guid conversation, Guid execution,
        JsonElement messages, string answer, string? model)
    {
        // Never retain the admission JSON, image data, or HTTP context in the worker.
        var captions = new List<string>();
        var images = 0;
        foreach (var message in messages.EnumerateArray())
        {
            if (AiTutorJson.String(message, "role") != "user") return;
            var caption = AiTutorJson.String(message, "content")?.Trim();
            if (!string.IsNullOrEmpty(caption)) captions.Add(caption);
            if (message.TryGetProperty("image", out var image) && image.ValueKind == JsonValueKind.String) images++;
        }
        if (!queue.Writer.TryWrite(new(account, student, conversation, execution,
            new(captions.ToArray(), images, answer, model), DateTimeOffset.UtcNow.AddSeconds(155))))
            log.LogWarning("Tutoring title queue full. Keeping the provisional title.");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(ProcessAsync(stoppingToken), ProcessAsync(stoppingToken));

    private async Task ProcessAsync(CancellationToken ct)
    {
        await foreach (var job in queue.Reader.ReadAllAsync(ct))
        {
            string? title = null;
            try
            {
                var remaining = job.Deadline - DateTimeOffset.UtcNow;
                if (remaining > TimeSpan.Zero && options.BaseAddress != null)
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(remaining);
                    title = await GenerateAsync(job.Input, timeout.Token);
                }
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                log.LogWarning("Tutoring title generation failed. Keeping the provisional title.");
            }
            if (ct.IsCancellationRequested) return;
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                using var archive = clients.CreateClient(TutoringRoute.Client);
                using var update = route.Request(job.Account, HttpMethod.Put,
                    $"conversations/{job.Conversation:D}/title", job.Student);
                update.Content = JsonContent.Create(new { executionId = job.Execution, title });
                using var response = await archive.SendAsync(update, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                if (response.StatusCode != HttpStatusCode.NoContent)
                    log.LogWarning("Studia declined the tutoring title update ({Status}).", response.StatusCode);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                log.LogWarning("Tutoring title update unavailable. Keeping the saved title.");
            }
        }
    }

    private async Task<string?> GenerateAsync(Evidence input, CancellationToken ct)
    {
        using var client = clients.CreateClient(AiTutorClient.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.BaseAddress!, "api/v1/tutoring/title"));
        request.Content = JsonContent.Create(input);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        var body = response.Content;
        if (!AiTutorJson.IsJson(body.Headers.ContentType?.ToString(), body.Headers.ContentEncoding)) return null;
        await using var stream = await body.ReadAsStreamAsync(ct);
        var bytes = await AiTutorJson.ReadAsync(stream, body.Headers.ContentLength, ct, 4096);
        if (bytes == null) return null;
        using var json = AiTutorJson.Parse(bytes);
        var title = AiTutorJson.String(json.RootElement, "title")?.Trim();
        return string.IsNullOrEmpty(title) || title.Any(char.IsControl) || title.EnumerateRunes().Count() > 80 ? null : title;
    }
}
