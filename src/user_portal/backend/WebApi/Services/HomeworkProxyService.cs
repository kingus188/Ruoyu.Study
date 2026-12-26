using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;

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

    public IActionResult WorksheetFile(string path) => HomeworkFileResult.Worksheet(_httpClientFactory, path);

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
