using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Default <see cref="IIdentityTokenExchange"/> implementation. Uses the named
/// "IdentityService" HttpClient and an absolute URL built from
/// <see cref="IdentitySmsSettings.Authority"/>. Shares the same
/// <see cref="IdentitySmsSettings"/> (Authority/AppId/AppSecret) configuration as
/// <see cref="IdentitySmsService"/>.
/// </summary>
public sealed class IdentityTokenExchange : IIdentityTokenExchange
{
    private const string HttpClientName = "IdentityService";
    private const string TokenPath = "/api/auth/token";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<IdentitySmsSettings> _options;
    private readonly ILogger<IdentityTokenExchange> _logger;

    public IdentityTokenExchange(
        IHttpClientFactory httpClientFactory,
        IOptions<IdentitySmsSettings> options,
        ILogger<IdentityTokenExchange> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _logger = logger;
    }

    public async Task<IdentityTokenResponse> ExchangeAsync(IdentityTokenRequest request, CancellationToken ct = default)
    {
        var settings = _options.Value;
        var url = $"{settings.Authority.TrimEnd('/')}{TokenPath}";

        object body;
        if (!string.IsNullOrEmpty(request.SmsCode))
        {
            body = new { grantType = "sms", phone = request.Phone, code = request.SmsCode };
        }
        else if (!string.IsNullOrEmpty(request.RefreshToken))
        {
            body = new { grantType = "refresh_token", refreshToken = request.RefreshToken };
        }
        else
        {
            throw new ArgumentException(
                "IdentityTokenRequest must carry either SmsCode or RefreshToken.");
        }

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
        httpRequest.Headers.Add("X-Admin-AppId", settings.AppId);
        httpRequest.Headers.Add("X-Admin-AppSecret", settings.AppSecret);
        httpRequest.Content = JsonContent.Create(body);
        httpRequest.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        var httpResponse = await client.SendAsync(httpRequest, ct);
        if (!httpResponse.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Identity token exchange HTTP failure: {StatusCode}, Phone: {Phone}",
                httpResponse.StatusCode, request.Phone);
            throw new HttpRequestException(
                $"Identity token endpoint returned {httpResponse.StatusCode}");
        }

        var response = await httpResponse.Content.ReadFromJsonAsync<IdentityTokenResponse>(cancellationToken: ct);
        if (response is null)
        {
            _logger.LogError("Identity token exchange returned empty body, Phone: {Phone}", request.Phone);
            throw new HttpRequestException("Identity token endpoint returned an empty response.");
        }

        return response;
    }
}
