using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Default <see cref="IIdentitySmsService"/> implementation. Uses
/// <see cref="IHttpClientFactory"/> (named client "IdentitySmsActions") to avoid socket
/// exhaustion and <c>HttpRequestMessage</c> with an absolute URL built from
/// <see cref="IdentitySmsSettings.Authority"/> (the teacher/assistant pattern,
/// adopted for user_portal in P1).
/// </summary>
public sealed class IdentitySmsService : IIdentitySmsService
{
    private const string HttpClientName = IdentitySmsActionsServiceCollectionExtensions.HttpClientName;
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
        ct.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            var settings = _options.Value;
            var url = $"{settings.Authority.TrimEnd('/')}{SmsCodePath}";
            using var client = _httpClientFactory.CreateClient(HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("X-Admin-AppId", settings.AppId);
            request.Headers.Add("X-Admin-AppSecret", settings.AppSecret);
            request.Content = JsonContent.Create(new { phone, clientType });
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            ct.ThrowIfCancellationRequested();
            deadline.Token.ThrowIfCancellationRequested();
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Identity sms-code HTTP failure.");
                return new IdentitySmsResult(false, "验证码发送失败");
            }

            using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: deadline.Token);
            if (document is null)
                throw new JsonException();
            ct.ThrowIfCancellationRequested();
            deadline.Token.ThrowIfCancellationRequested();
            var body = document.RootElement.Deserialize<IdentitySmsCodeResponse>(JsonSerializerOptions.Web);
            var reason = IdentitySmsDisabledResponse.Recognize(response.StatusCode, document.RootElement);
            if (body is not null)
                body.Reason = reason;
            ct.ThrowIfCancellationRequested();
            if (body?.Success == true)
                return new IdentitySmsResult(true);

            _logger.LogWarning("Identity sms-code business failure.");
            return new IdentitySmsResult(false, "验证码发送失败", body?.Reason);
        }
        catch (Exception)
        {
            // Incoming cancellation wins even if a transport/parser failure races it.
            ct.ThrowIfCancellationRequested();
            _logger.LogError("Identity sms-code operation failed.");
            return new IdentitySmsResult(false, "验证码发送失败");
        }
    }
}
