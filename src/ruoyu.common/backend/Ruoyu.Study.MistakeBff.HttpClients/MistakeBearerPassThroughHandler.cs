using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>
/// Forwards the Authorization Bearer header of the portal's current inbound
/// request to Mistake (IKJEIC caller token pass-through). Only a Bearer header
/// present on the live upstream request is forwarded verbatim; calls without
/// an HTTP context or without a Bearer header send no Authorization header at
/// all. The token is never cached, rewritten or logged.
/// </summary>
public sealed class MistakeBearerPassThroughHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public MistakeBearerPassThroughHandler(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var authorization = _httpContextAccessor.HttpContext?.Request.Headers.Authorization;
        var value = authorization.ToString();
        if (!string.IsNullOrEmpty(value) &&
            value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, value);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
