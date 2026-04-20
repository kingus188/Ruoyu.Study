using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.Extensions.Logging;
using QuantumZhou.Identity.Database;

namespace QuantumZhou.Identity.Domain;

public interface ICallbackService
{
    Task<List<Claim>> FetchExternalClaimsAsync(string callbackUrl, string userId);
}

public class CallbackService : ICallbackService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<CallbackService> _logger;
    private const int TimeoutSeconds = IdentityConstants.CallbackTimeoutSeconds;

    public CallbackService(IHttpClientFactory httpClientFactory, ILogger<CallbackService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<List<Claim>> FetchExternalClaimsAsync(string callbackUrl, string userId)
    {
        try
        {
            using var client = _httpClientFactory.CreateClient("Callback");
            client.Timeout = TimeSpan.FromSeconds(TimeoutSeconds);

            var requestBody = new { user_id = userId };
            var response = await client.PostAsJsonAsync(callbackUrl, requestBody);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("回调请求失败: {Url}, StatusCode: {StatusCode}", callbackUrl, response.StatusCode);
                return new List<Claim>();
            }

            var result = await response.Content.ReadFromJsonAsync<CallbackResponse>();
            if (result == null)
            {
                return new List<Claim>();
            }

            var claims = new List<Claim>();

            if (result.Roles != null)
            {
                foreach (var role in result.Roles)
                {
                    claims.Add(new Claim(ClaimTypes.Role, role));
                }
            }

            if (result.Permissions != null)
            {
                foreach (var permission in result.Permissions)
                {
                    claims.Add(new Claim(IdentityConstants.ClaimPermission, permission));
                }
            }

            if (result.CustomClaims != null)
            {
                foreach (var kvp in result.CustomClaims)
                {
                    claims.Add(new Claim(kvp.Key, kvp.Value));
                }
            }

            _logger.LogInformation("成功从 {Url} 获取 {Count} 个扩展 Claims", callbackUrl, claims.Count);
            return claims;
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("回调请求超时: {Url}", callbackUrl);
            return new List<Claim>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "回调请求异常: {Url}", callbackUrl);
            return new List<Claim>();
        }
    }
}

public record CallbackResponse
{
    public List<string>? Roles { get; set; }
    public List<string>? Permissions { get; set; }
    public Dictionary<string, string>? CustomClaims { get; set; }
}