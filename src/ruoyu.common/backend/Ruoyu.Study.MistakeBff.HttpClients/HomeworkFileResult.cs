using Microsoft.AspNetCore.Mvc;

namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>Fetch only after authorization. Keep the upstream response alive until MVC finishes copying it.</summary>
public sealed class HomeworkFileResult : IActionResult
{
    private enum Source { Worksheet, Practice, Annotation }

    private readonly Source _source;
    private readonly Func<HttpRequestMessage> _request;
    private readonly string _media;
    private readonly IHttpClientFactory? _clients;
    private readonly HttpClient? _student;

    private HomeworkFileResult(Source source, Func<HttpRequestMessage> request, string media,
        IHttpClientFactory? clients = null, HttpClient? student = null)
    {
        _source = source;
        _request = request;
        _media = media;
        _clients = clients;
        _student = student;
    }

    public static IActionResult Worksheet(IHttpClientFactory clients, string path) =>
        new HomeworkFileResult(Source.Worksheet, () => new(HttpMethod.Get, path), "application/pdf", clients);

    internal static IActionResult Practice(IHttpClientFactory clients, Func<HttpRequestMessage> request, string media) =>
        new HomeworkFileResult(Source.Practice, request, media, clients);

    internal static IActionResult Annotation(HttpClient student, string path) =>
        new HomeworkFileResult(Source.Annotation, () => new(HttpMethod.Get, path), "image/jpeg", student: student);

    public async Task ExecuteResultAsync(ActionContext context)
    {
        var response = context.HttpContext.Response;
        var aborted = context.HttpContext.RequestAborted;
        response.Headers.CacheControl = "private, no-store";
        using var owned = _clients?.CreateClient(_source == Source.Practice ? "Repractice" : "HomeworkService");
        var client = owned ?? _student!;
        using var request = _request();
        // ResponseHeadersRead ends HttpClient's timeout at the headers. Bound the body as well.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        deadline.CancelAfter(client.Timeout);
        try
        {
            using var result = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            var media = result.Content.Headers.ContentType?.MediaType;
            if (!result.IsSuccessStatusCode)
            {
                var status = (int)result.StatusCode;
                response.StatusCode = _source switch
                {
                    Source.Annotation => 404,
                    Source.Practice when status >= 500 => 502,
                    _ => status
                };
                if (_source == Source.Practice && status < 500 && media == "application/json")
                {
                    response.ContentType = media;
                    await result.Content.CopyToAsync(response.Body, deadline.Token);
                }
                return;
            }
            if (media != _media)
            {
                response.StatusCode = 502;
                return;
            }
            response.ContentType = _media;
            response.ContentLength = result.Content.Headers.ContentLength;
            await result.Content.CopyToAsync(response.Body, deadline.Token);
        }
        catch (Exception error) when (error is HttpRequestException or IOException or OperationCanceledException
            && !aborted.IsCancellationRequested)
        {
            if (response.HasStarted)
            {
                context.HttpContext.Abort();
                return;
            }
            response.ContentLength = null;
            response.ContentType = null;
            response.StatusCode = error is OperationCanceledException ? 504 : _source == Source.Annotation ? 404 : 502;
        }
    }
}
