using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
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
        ArgumentNullException.ThrowIfNull(request);
        var body = CreateBody(request);
        var settings = _options.Value;
        var url = $"{settings.Authority.TrimEnd('/')}{TokenPath}";

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
        httpRequest.Headers.Add("X-Admin-AppId", settings.AppId);
        httpRequest.Headers.Add("X-Admin-AppSecret", settings.AppSecret);
        httpRequest.Content = JsonContent.Create(body);
        httpRequest.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var httpResponse = await SendAsync(client, httpRequest, ct);
        if (!httpResponse.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Identity token exchange HTTP failure: {StatusCode}",
                httpResponse.StatusCode);
            throw new HttpRequestException(
                $"Identity token endpoint returned {httpResponse.StatusCode}");
        }

        IdentityTokenResponse? response;
        try
        {
            response = await httpResponse.Content.ReadFromJsonAsync<IdentityTokenResponse>(cancellationToken: ct);
        }
        catch (JsonException)
        {
            // Do not attach the parser exception: upstream response data may contain secrets.
            _logger.LogError("Identity token exchange returned invalid JSON.");
            throw new HttpRequestException("Identity token endpoint returned an invalid response.");
        }
        if (response is null)
        {
            _logger.LogError("Identity token exchange returned an empty body.");
            throw new HttpRequestException("Identity token endpoint returned an empty response.");
        }

        return response;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            return await client.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError("Identity token exchange HTTP transport failure.");
            throw new HttpRequestException("Identity token endpoint request failed.", inner: null, ex.StatusCode);
        }
    }

    private static object CreateBody(IdentityTokenRequest request)
    {
        static bool Present(string? value) => !string.IsNullOrWhiteSpace(value);
        static bool Absent(string? value) => string.IsNullOrEmpty(value);

        return request.Grant switch
        {
            IdentityTokenGrant.Password when Present(request.Username) && Present(request.Password)
                && Absent(request.Phone) && Absent(request.SmsCode) && Absent(request.RefreshToken) =>
                new { grantType = "password", username = request.Username, password = request.Password },
            IdentityTokenGrant.Sms when Present(request.Phone) && Present(request.SmsCode)
                && Absent(request.Username) && Absent(request.Password) && Absent(request.RefreshToken) =>
                new { grantType = "sms", phone = request.Phone, code = request.SmsCode },
            IdentityTokenGrant.RefreshToken when Present(request.RefreshToken)
                && Absent(request.Phone) && Absent(request.SmsCode) && Absent(request.Username) && Absent(request.Password) =>
                new { grantType = "refresh_token", refreshToken = request.RefreshToken },
            _ => throw new ArgumentException("Token request must contain only the credentials required by its grant.", nameof(request))
        };
    }
}
