using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace TeacherWebApi.Services;

/// <summary>
/// 透明代理服务：将 BFF 请求转发到 homework 服务（5009）。
/// 不透传用户 JWT（BFF 是唯一鉴权边界）；body/query 原样转发。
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
    /// 转发请求到 homework 服务。query string 从当前 HttpContext 读取并附加。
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
    /// 从当前请求读取 raw body 并作为 HttpContent 返回（POST/PUT 转发用）。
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
    /// 将 upstream HttpResponseMessage 转为 IActionResult（原样转发 body + status code）。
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
