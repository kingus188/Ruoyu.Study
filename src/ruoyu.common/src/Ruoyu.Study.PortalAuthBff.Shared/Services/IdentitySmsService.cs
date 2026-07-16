using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Default <see cref="IIdentitySmsService"/> implementation. Uses
/// <see cref="IHttpClientFactory"/> (named client "IdentityService") to avoid socket
/// exhaustion and <c>HttpRequestMessage</c> with an absolute URL built from
/// <see cref="IdentitySmsSettings.Authority"/> (the teacher/assistant pattern,
/// adopted for user_portal in P1).
/// </summary>
public sealed class IdentitySmsService : IIdentitySmsService
{
    private const string HttpClientName = "IdentityService";
    private const string SmsCodePath = "/api/auth/sms-code";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<IdentitySmsSettings> _options;
    private readonly ILogger<IdentitySmsService> _logger;

    public IdentitySmsService(
        IHttpClientFactory httpClientFactory,
        IOptions<IdentitySmsSettings> options,
        ILogger<IdentitySmsService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _logger = logger;
    }

    public async Task<IdentitySmsResult> SendAsync(string phone, string clientType, CancellationToken ct = default)
    {
        var settings = _options.Value;
        var url = $"{settings.Authority.TrimEnd('/')}{SmsCodePath}";

        try
        {
            using var client = _httpClientFactory.CreateClient(HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("X-Admin-AppId", settings.AppId);
            request.Headers.Add("X-Admin-AppSecret", settings.AppSecret);
            request.Content = JsonContent.Create(new { phone, clientType });
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError(
                    "Identity sms-code call failed: {StatusCode}, Phone: {Phone}",
                    response.StatusCode, phone);
                return new IdentitySmsResult(false, "验证码发送失败");
            }

            var body = await response.Content.ReadFromJsonAsync<IdentitySmsCodeResponse>(cancellationToken: ct);
            if (body is not null && body.Success)
            {
                return new IdentitySmsResult(true);
            }

            _logger.LogWarning(
                "Identity sms-code returned failure, Phone: {Phone}, Message: {Message}",
                phone, body?.Message);
            return new IdentitySmsResult(false, "验证码发送失败");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Identity sms-code call failed, Phone: {Phone}", phone);
            return new IdentitySmsResult(false, "验证码发送失败");
        }
    }
}
