using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.PortalAuthBff.Shared.Http;

/// <summary>
/// DelegatingHandler that forwards the current request's JWT Bearer token
/// to the upstream service. Used by BFF HttpClient registrations to transparently
/// propagate caller identity without re-issuing tokens.
/// </summary>
public sealed class JwtForwardingHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public JwtForwardingHandler(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        var authHeader = httpContext?.Request.Headers.Authorization.FirstOrDefault();

        if (!string.IsNullOrEmpty(authHeader)
            && !request.Headers.Contains("Authorization"))
        {
            request.Headers.TryAddWithoutValidation("Authorization", authHeader);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
