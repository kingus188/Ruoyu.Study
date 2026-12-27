using Ruoyu.Study.PortalAuthBff.Shared.Services;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;

namespace WebApi.Services;

internal sealed record TeacherMembership(bool IsTeacher, bool StudentPortalEnabled)
{
    internal int[] Subjects { get; init; } = [];
    public static async Task<TeacherMembership?> ReadAsync(IHttpClientFactory clients, string userId, string? phone,
        string authorization, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(authorization)) return null;
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"api/auth/check-teacher?userId={Uri.EscapeDataString(userId)}&phone={Uri.EscapeDataString(phone ?? "")}");
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        return await SendAsync(clients, request, ct);
    }

    public static async Task<TeacherMembership?> ReadMcpAsync(IHttpClientFactory clients, string userId,
        string? phone, string? key, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var body = new McpMembershipRequest(userId, phone, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/mcp-membership")
            { Content = JsonContent.Create(body) };
        request.Headers.Add(McpMembershipRequest.Header, body.Sign(key));
        return await SendAsync(clients, request, ct);
    }

    private static async Task<TeacherMembership?> SendAsync(IHttpClientFactory clients, HttpRequestMessage request,
        CancellationToken ct)
    {
        using var client = clients.CreateClient("TeacherPortal");
        try
        {
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;
            var result = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty("isTeacher", out var value)) return null;
            if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return null;
            var enabled = result.TryGetProperty("studentPortalEnabled", out var grant) && grant.ValueKind == JsonValueKind.True;
            var subjects = value.GetBoolean() && result.TryGetProperty("subjects", out var list) &&
                list.ValueKind == JsonValueKind.Array && list.GetArrayLength() <= 9 &&
                list.EnumerateArray().All(s => s.ValueKind == JsonValueKind.Number && s.TryGetInt32(out var id) && id is >= 1 and <= 9)
                ? list.EnumerateArray().Select(s => s.GetInt32()).Distinct().Order().ToArray() : [];
            return new(value.GetBoolean(), value.GetBoolean() && enabled) { Subjects = subjects };
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or JsonException or OperationCanceledException)
        {
            return null;
        }
    }

    public static Task<TeacherMembership?> ReadCallerAsync(HttpContext context, IHttpClientFactory clients)
    {
        var user = context.User;
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub") ?? "";
        var phone = user.FindFirstValue("phone") ?? user.FindFirstValue("phone_number");
        return ReadAsync(clients, id, phone, context.Request.Headers.Authorization.ToString(), context.RequestAborted);
    }
}
