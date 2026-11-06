using System.Text.Json;

namespace WebApi.Services;

public sealed record ConsoleIdentityAccount(string UserId, string? Username, string? DisplayName, string? Phone, bool? IsActive = null);

/// <summary>
/// SignaCore account lookups for the console: search for linking and details for linked
/// accounts. It calls the Identity gateway with the Portal's own AppId and AppSecret, as
/// Teacher Portal's account search does (PD-004 covers that header protocol).
/// </summary>
public sealed class ConsoleIdentityDirectory(IHttpClientFactory clients, IConfiguration configuration, ILogger<ConsoleIdentityDirectory> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Searches by phone when the keyword is all digits, otherwise by username. Null when Identity is unavailable.</summary>
    public async Task<IReadOnlyList<ConsoleIdentityAccount>?> SearchAsync(string keyword, CancellationToken ct)
    {
        var field = keyword.All(char.IsAsciiDigit) ? "phone" : "username";
        var result = await SendAsync<SearchPage>(HttpMethod.Get,
            $"api/gateway/users/search?{field}={Uri.EscapeDataString(keyword)}&page=1&pageSize=20", null, ct);
        return result?.Items ?? (result is null ? null : []);
    }

    /// <summary>Details for the given accounts, in no particular order. Null when Identity is unavailable.</summary>
    public async Task<IReadOnlyList<ConsoleIdentityAccount>?> GetManyAsync(IReadOnlyList<string> userIds, CancellationToken ct)
    {
        if (userIds.Count == 0) return [];
        return await SendAsync<List<ConsoleIdentityAccount>>(HttpMethod.Post, "api/gateway/users/batch", userIds, ct);
    }

    private async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct) where T : class
    {
        var authority = configuration["IdentityService:Authority"];
        var appId = configuration["IdentityService:AppId"];
        var appSecret = configuration["IdentityService:AppSecret"];
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSecret)
            || !Uri.TryCreate(authority?.TrimEnd('/') + "/", UriKind.Absolute, out var baseAddress))
            return null;

        try
        {
            using var request = new HttpRequestMessage(method, new Uri(baseAddress, path));
            request.Headers.Add("X-Admin-AppId", appId);
            request.Headers.Add("X-Admin-AppSecret", appSecret);
            if (body is not null) request.Content = JsonContent.Create(body, options: Json);

            using var response = await clients.CreateClient("IdentityService").SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Console Identity gateway call failed: {StatusCode}", (int)response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<T>(Json, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning("Console Identity gateway call failed: {Error}", ex.GetType().Name);
            return null;
        }
    }

    private sealed record SearchPage(IReadOnlyList<ConsoleIdentityAccount>? Items);
}
