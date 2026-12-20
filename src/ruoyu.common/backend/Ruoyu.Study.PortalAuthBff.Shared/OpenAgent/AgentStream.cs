using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;

/// <summary>Only browser-safe fields and visible text may leave the BFF.</summary>
public static class AgentStream
{
    public static object? Project(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => value.EnumerateArray().Select(Project).ToArray(),
        JsonValueKind.Object => value.EnumerateObject()
            .Where(p => p.Name is "conversationId" or "title" or "lastMessageAt" or "messages"
                or "role" or "content" or "fileIds" or "fileId" or "fileName" or "message" or "status")
            .ToDictionary(p => p.Name, p => p.Name == "messages"
                ? p.Value.EnumerateArray().Where(m => m.GetProperty("role").GetString() is "user" or "assistant")
                    .Select(Project).ToArray() : Project(p.Value)),
        _ => value.Clone()
    };

    public static async Task CopyAsync(Stream source, HttpResponse response, Func<Task<bool>> stillAllowed, CancellationToken ct)
    {
        using var reader = new StreamReader(source);
        string kind = "";
        var check = DateTimeOffset.UtcNow.AddSeconds(15);
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (DateTimeOffset.UtcNow >= check)
            {
                if (!await stillAllowed()) { response.HttpContext.Abort(); return; }
                check = DateTimeOffset.UtcNow.AddSeconds(15);
            }
            if (line.StartsWith("event:", StringComparison.Ordinal)) kind = line[6..].Trim();
            if (!line.StartsWith("data:", StringComparison.Ordinal)
                || kind is not ("conversation" or "content" or "done" or "error")) continue;
            using var data = JsonDocument.Parse(line[5..]);
            string json = kind == "error" ? "{}" : JsonSerializer.Serialize(Project(data.RootElement));
            await response.WriteAsync($"event: {kind}\ndata: {json}\n\n", ct);
            await response.Body.FlushAsync(ct);
            kind = "";
        }
    }
}
