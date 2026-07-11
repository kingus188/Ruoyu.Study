using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Ruoyu.Study.PortalAuthBff.Shared.Http;

/// <summary>
/// Transparent proxy that forwards requests to the Homework service (5009).
/// BFF controllers call this to relay method/path/query/body verbatim while
/// JwtForwardingHandler propagates the caller's Authorization header upstream.
/// </summary>
public sealed class HomeworkProxyService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<HomeworkProxyService> _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HomeworkProxyService(
        IHttpClientFactory httpClientFactory,
        ILogger<HomeworkProxyService> logger,
        IHttpContextAccessor httpContextAccessor)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// Forward the current request to homework service at the given relative path
    /// (everything after /api/). Query string and body are relayed verbatim.
    /// JwtForwardingHandler on the HttpClient adds the Authorization header.
    /// </summary>
    public async Task<ProxyResult> ForwardAsync(
        string method,
        string relativePath,
        CancellationToken cancellationToken)
    {
        var httpContext = _httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException("HttpContext is null");

        var client = _httpClientFactory.CreateClient("HomeworkService");

        // Upstream URI: relativePath already includes everything after /api/
        var queryString = httpContext.Request.QueryString.Value ?? string.Empty;
        var requestUrl = $"api/{relativePath}{queryString}";

        using var upstream = new HttpRequestMessage(new HttpMethod(method), requestUrl);

        // Forward request body for POST/PUT
        if (HttpMethods.IsPost(httpContext.Request.Method)
            || HttpMethods.IsPut(httpContext.Request.Method))
        {
            httpContext.Request.EnableBuffering();
            httpContext.Request.Body.Position = 0;
            using var reader = new StreamReader(
                httpContext.Request.Body,
                Encoding.UTF8,
                leaveOpen: true);
            var body = await reader.ReadToEndAsync(cancellationToken);
            if (!string.IsNullOrEmpty(body))
            {
                upstream.Content = new StringContent(body, Encoding.UTF8);
                if (httpContext.Request.ContentType != null)
                {
                    upstream.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(
                        httpContext.Request.ContentType);
                }
            }
        }

        // JwtForwardingHandler (registered on the HttpClient) adds Authorization header.

        HttpResponseMessage upstreamResponse;
        try
        {
            upstreamResponse = await client.SendAsync(upstream, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Homework service unreachable: {Method} {Url}", method, requestUrl);
            return new ProxyResult(StatusCodes.Status502BadGateway, [], "application/json");
        }

        var responseContent = await upstreamResponse.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = upstreamResponse.Content.Headers.ContentType?.MediaType ?? "application/json";
        return new ProxyResult((int)upstreamResponse.StatusCode, responseContent, contentType);
    }
}

/// <summary>
/// Raw upstream response data. Controllers convert to IActionResult via
/// <see cref="ProxyResultExtensions.ToActionResult"/>.
/// </summary>
public sealed record ProxyResult(int StatusCode, byte[] Content, string ContentType);

public static class ProxyResultExtensions
{
    public static IActionResult ToActionResult(this ProxyResult result)
        => new ProxyFileResult(result);
}

/// <summary>
/// IActionResult that writes raw upstream bytes with the upstream status code
/// and content type, preserving the original JSON body without re-serialization.
/// </summary>
internal sealed class ProxyFileResult : IActionResult
{
    private readonly ProxyResult _result;

    public ProxyFileResult(ProxyResult result) => _result = result;

    public async Task ExecuteResultAsync(ActionContext context)
    {
        var response = context.HttpContext.Response;
        response.StatusCode = _result.StatusCode;
        response.ContentType = _result.ContentType;
        await response.Body.WriteAsync(_result.Content, context.HttpContext.RequestAborted);
    }
}
