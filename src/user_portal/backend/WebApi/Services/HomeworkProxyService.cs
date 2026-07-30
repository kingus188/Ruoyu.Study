using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Services;

/// <summary>
/// Forwards BFF requests to Homework without forwarding the user JWT.
/// </summary>
public sealed class HomeworkProxyService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HomeworkProxyService(
        IHttpClientFactory httpClientFactory,
        IHttpContextAccessor httpContextAccessor)
    {
        _httpClientFactory = httpClientFactory;
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// Forwards a request and appends the query string from the current HttpContext.
    /// </summary>
    public async Task<HttpResponseMessage> ForwardAsync(
        string method,
        string path,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient("HomeworkService");
        var queryString = _httpContextAccessor.HttpContext?.Request.QueryString.Value ?? string.Empty;
        var request = new HttpRequestMessage(new HttpMethod(method), $"{path}{queryString}");
        if (content != null)
            request.Content = content;
        return await client.SendAsync(request, cancellationToken);
    }

    /// <summary>
    /// Forwards a request using an explicit path and query after studentId verification.
    /// </summary>
    public async Task<HttpResponseMessage> ForwardWithPathAsync(
        string method,
        string path,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient("HomeworkService");
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (content != null)
            request.Content = content;
        return await client.SendAsync(request, cancellationToken);
    }

    /// <summary>
    /// Reads the raw request body as HttpContent for POST and PUT forwarding.
    /// </summary>
    public async Task<HttpContent?> ReadBodyAsContentAsync(CancellationToken cancellationToken)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext == null)
            return null;

        if (!HttpMethods.IsPost(httpContext.Request.Method)
            && !HttpMethods.IsPut(httpContext.Request.Method))
            return null;

        httpContext.Request.EnableBuffering();
        httpContext.Request.Body.Position = 0;
        using var reader = new StreamReader(httpContext.Request.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync(cancellationToken);

        if (string.IsNullOrEmpty(body))
            return null;

        var content = new StringContent(body, Encoding.UTF8);
        if (httpContext.Request.ContentType != null)
        {
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(httpContext.Request.ContentType);
        }
        return content;
    }

    /// <summary>
    /// Converts an upstream response to an IActionResult while preserving body and status.
    /// </summary>
    public static async Task<IActionResult> ToActionResultAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return new ContentResult
        {
            Content = body,
            ContentType = "application/json",
            StatusCode = (int)response.StatusCode,
        };
    }
}
