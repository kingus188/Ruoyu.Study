using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Default <see cref="IIdentityTokenExchange"/> implementation. Uses the named
/// "IdentitySmsActions" HttpClient and an absolute URL built from
/// <see cref="IdentitySmsSettings.Authority"/>. Shares the same
/// <see cref="IdentitySmsSettings"/> (Authority/AppId/AppSecret) configuration as
/// <see cref="IdentitySmsService"/>.
/// </summary>
public sealed class IdentityTokenExchange : IIdentityTokenExchange
{
    private const string HttpClientName = IdentitySmsActionsServiceCollectionExtensions.HttpClientName;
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
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(request);
        var body = CreateBody(request);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            var settings = _options.Value;
            var url = $"{settings.Authority.TrimEnd('/')}{TokenPath}";
            using var client = _httpClientFactory.CreateClient(HttpClientName);
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
            httpRequest.Headers.Add("X-Admin-AppId", settings.AppId);
            httpRequest.Headers.Add("X-Admin-AppSecret", settings.AppSecret);
            httpRequest.Content = JsonContent.Create(body);
            httpRequest.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            using var httpResponse = await client.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            ct.ThrowIfCancellationRequested();
            deadline.Token.ThrowIfCancellationRequested();
            if (!httpResponse.IsSuccessStatusCode)
            {
                _logger.LogError("Identity token exchange HTTP failure.");
                throw new HttpRequestException("Identity token endpoint returned an HTTP failure.");
            }

            using var document = await httpResponse.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: deadline.Token);
            if (document is null)
                throw new JsonException();
            ct.ThrowIfCancellationRequested();
            deadline.Token.ThrowIfCancellationRequested();
            var response = document.RootElement.Deserialize<IdentityTokenResponse>(JsonSerializerOptions.Web);
            if (response is null)
                throw new JsonException();
            var reason = request.Grant == IdentityTokenGrant.Sms
                ? IdentitySmsDisabledResponse.Recognize(httpResponse.StatusCode, document.RootElement) : null;
            ct.ThrowIfCancellationRequested();
            string? ticket = null;
            if (request.BrowserChallenge != null && response.Success &&
                document.RootElement.TryGetProperty("browserSessionTicket", out var value) &&
                value.ValueKind == JsonValueKind.String)
                ticket = value.GetString();
            return response with { Reason = reason, BrowserSessionTicket = ticket };
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            ct.ThrowIfCancellationRequested();
            // Never retain upstream exception text or parser/body data.
            _logger.LogError("Identity token exchange operation failed.");
            throw new HttpRequestException(ex is HttpRequestException http ? http.HttpRequestError : HttpRequestError.Unknown,
                "Identity token endpoint request failed.");
        }
    }

    private static object CreateBody(IdentityTokenRequest request)
    {
        static bool Present(string? value) => !string.IsNullOrWhiteSpace(value);
        static bool Absent(string? value) => string.IsNullOrEmpty(value);

        object body = request.Grant switch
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
        if (string.IsNullOrEmpty(request.BrowserChallenge) || request.Grant == IdentityTokenGrant.RefreshToken) return body;
        var json = System.Text.Json.JsonSerializer.SerializeToNode(body)!.AsObject();
        json["createBrowserSession"] = true;
        json["browserChallenge"] = request.BrowserChallenge;
        return json;
    }
}
