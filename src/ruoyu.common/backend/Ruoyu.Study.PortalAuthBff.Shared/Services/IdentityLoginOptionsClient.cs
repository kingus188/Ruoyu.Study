using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public sealed class IdentityLoginOptionsClient(
    IHttpClientFactory httpClientFactory,
    IOptions<IdentitySmsSettings> options,
    ILogger<IdentityLoginOptionsClient> logger,
    TimeProvider? timeProvider = null) : IIdentityLoginOptionsClient
{
    public const string HttpClientName = "IdentityLoginOptions";
    public const int MaximumResponseBytes = 4096;
    public static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(10);

    public async Task<IdentityLoginOptions?> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var timer = new CancellationTokenSource(OperationTimeout, timeProvider ?? TimeProvider.System);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timer.Token);
        try
        {
            var settings = options.Value;
            if (string.IsNullOrWhiteSpace(settings.AppId) || string.IsNullOrWhiteSpace(settings.AppSecret)
                || !Uri.TryCreate(settings.Authority?.TrimEnd('/') + "/api/gateway/auth-capabilities", UriKind.Absolute, out var uri)
                || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo)
                || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                return Unavailable(cancellationToken);

            using var client = httpClientFactory.CreateClient(HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            if (uri.Scheme == "https") request.Headers.Add("X-Browser-Session", "1");
            request.Headers.Add("X-Admin-AppId", settings.AppId);
            request.Headers.Add("X-Admin-AppSecret", settings.AppSecret);
            deadline.Token.ThrowIfCancellationRequested();
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            CheckCancellation();
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaximumResponseBytes)
                return Unavailable(cancellationToken);

            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            CheckCancellation();
            var bytes = new byte[MaximumResponseBytes + 1];
            var count = 0;
            while (true)
            {
                var read = await stream.ReadAsync(bytes.AsMemory(count), deadline.Token);
                CheckCancellation();
                count += read;
                if (count > MaximumResponseBytes)
                    return Unavailable(cancellationToken);
                if (read == 0) break;
            }

            using var json = JsonDocument.Parse(bytes.AsMemory(0, count));
            CheckCancellation();
            var body = json.RootElement;
            if (body.ValueKind != JsonValueKind.Object)
                return Unavailable(cancellationToken);
            bool? password = null, sms = null;
            foreach (var property in body.EnumerateObject())
            {
                if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    return Unavailable(cancellationToken);
                if (property.NameEquals("passwordEnabled") && password is null)
                    password = property.Value.GetBoolean();
                else if (property.NameEquals("smsLoginEnabled") && sms is null)
                    sms = property.Value.GetBoolean();
                else
                    return Unavailable(cancellationToken);
            }
            CheckCancellation();
            return password.HasValue && sms.HasValue
                ? new IdentityLoginOptions(password.Value, sms.Value)
                {
                    BrowserSessionSupported = uri.Scheme == "https" &&
                        response.Headers.TryGetValues("X-Browser-Session", out var values) && values.SequenceEqual(["1"])
                } : Unavailable(cancellationToken);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException
            or OperationCanceledException or ArgumentException or FormatException or InvalidOperationException)
        {
            return Unavailable(cancellationToken);
        }

        void CheckCancellation()
        {
            // Incoming cancellation takes precedence over a simultaneous deadline or provider failure.
            cancellationToken.ThrowIfCancellationRequested();
            deadline.Token.ThrowIfCancellationRequested();
        }
    }

    private IdentityLoginOptions? Unavailable(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Do not attach exception objects, URIs, credentials or untrusted provider data.
        logger.LogWarning("Identity login options are unavailable.");
        return null;
    }
}
