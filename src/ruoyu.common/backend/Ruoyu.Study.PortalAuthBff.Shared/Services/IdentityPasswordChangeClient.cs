using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public sealed class IdentityPasswordChangeClient(
    IHttpClientFactory httpClientFactory,
    IOptions<IdentitySmsSettings> options,
    ILogger<IdentityPasswordChangeClient> logger) : IIdentityPasswordChangeClient
{
    public const string HttpClientName = "IdentityPasswordChange";

    public async Task<IdentityPasswordChangeResult> ChangeAsync(
        PasswordChangeRequest request, string bearerToken, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using var client = httpClientFactory.CreateClient(HttpClientName);
            using var message = new HttpRequestMessage(HttpMethod.Post,
                $"{options.Value.Authority.TrimEnd('/')}/api/profile/password");
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
            message.Content = JsonContent.Create(new
            {
                currentPassword = request.CurrentPassword,
                newPassword = request.NewPassword
            });

            // Keep the client deadline across headers and body without reading irrelevant error bodies.
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(client.Timeout);
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            cancellationToken.ThrowIfCancellationRequested();
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return IdentityPasswordChangeResult.SessionExpired;
            if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.BadRequest))
                return Unavailable();

            var bytes = await response.Content.ReadAsByteArrayAsync(deadline.Token);
            using var json = JsonDocument.Parse(bytes);
            cancellationToken.ThrowIfCancellationRequested();
            deadline.Token.ThrowIfCancellationRequested();
            var body = json.RootElement;
            if (body.ValueKind != JsonValueKind.Object)
                return Unavailable();
            if (response.StatusCode == HttpStatusCode.OK)
                return body.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True
                    ? IdentityPasswordChangeResult.Changed : Unavailable();

            if (body.TryGetProperty("message", out var error) && error.ValueKind == JsonValueKind.String)
            {
                var text = error.GetString();
                if (string.Equals(text, "Wrong current password.", StringComparison.Ordinal))
                    return IdentityPasswordChangeResult.CurrentPasswordIncorrect;
                if (text?.StartsWith("Password must", StringComparison.Ordinal) == true)
                    return IdentityPasswordChangeResult.NewPasswordWeak;
            }
            return Unavailable();
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            // The caller's cancellation always wins, including a simultaneous transport failure.
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            return Unavailable();
        }
    }

    private IdentityPasswordChangeResult Unavailable()
    {
        // Never attach exceptions, credentials or an untrusted downstream response.
        logger.LogWarning("Identity password change is unavailable.");
        return IdentityPasswordChangeResult.Unavailable;
    }
}
