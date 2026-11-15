using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;

namespace TeacherWebApi.Services;

/// <summary>
/// Credential-free Student notebook calls (ADR-0027). Success data is passed through; known
/// notebook errors keep their codes with fixed Chinese messages, anything else is 503.
/// </summary>
public sealed class VocabularyNotebookProxyService(HttpClient client, IHttpClientFactory clients)
{
    /// <summary>The largest photo forwarded for photo import, matching Student's own bound.</summary>
    public const int MaxPhotoBytes = 20 * 1024 * 1024;

    /// <summary>The Student client for photo import, whose preview waits for StructaDoc and the model.</summary>
    public const string PhotoClientName = "VocabularyNotebookPhoto";

    public Task<IActionResult> SendAsync(HttpMethod method, string path, JsonObject? body, CancellationToken ct) =>
        SendAsync(client, method, path, body == null ? null : JsonContent.Create(body), ct);

    /// <summary>
    /// The one image of a photo import request: exactly one <c>file</c> part, JPEG or PNG by declared type, not empty and
    /// not above MaxPhotoBytes; otherwise null. Student checks the bytes' signature.
    /// </summary>
    public static async Task<(byte[] Content, string ContentType)?> ReadPhotoAsync(HttpRequest request, CancellationToken ct)
    {
        if (!request.HasFormContentType) return null;
        IFormCollection form;
        try { form = await request.ReadFormAsync(ct); }
        catch (Exception error) when (error is InvalidDataException or IOException or BadHttpRequestException) { return null; }
        if (form.Files.Count != 1 || form.Files[0].Name != "file") return null;
        var file = form.Files[0];
        var type = (file.ContentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        if (type is not ("image/jpeg" or "image/png") || file.Length is 0 or > MaxPhotoBytes) return null;
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return (buffer.ToArray(), type);
    }

    /// <summary>Forwards a photo import preview on the long-running client; answers like SendAsync.</summary>
    public Task<IActionResult> SendPhotoAsync(string path, (byte[] Content, string ContentType) photo, CancellationToken ct)
    {
        var file = new ByteArrayContent(photo.Content);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(photo.ContentType);
        var form = new MultipartFormDataContent { { file, "file", photo.ContentType == "image/png" ? "photo.png" : "photo.jpg" } };
        return SendAsync(clients.CreateClient(PhotoClientName), HttpMethod.Post, path, form, ct);
    }

    private static async Task<IActionResult> SendAsync(HttpClient client, HttpMethod method, string path, HttpContent? content, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, "api/vocabulary/" + path);
            if (content != null) request.Content = content;
            using var response = await client.SendAsync(request, ct);
            var data = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) as JsonObject;
            ct.ThrowIfCancellationRequested();
            var status = (int)response.StatusCode;
            if (status == 200 && data?["success"] is JsonValue success && success.TryGetValue<bool>(out var ok) && ok)
                return new OkObjectResult(new JsonObject { ["success"] = true, ["data"] = data["data"]?.DeepClone() });
            if (data?["code"] is JsonValue code && code.TryGetValue<string>(out var text))
            {
                var message = (status, text) switch
                {
                    (400, "VOCAB_NOTEBOOK_INVALID") => "单词或释义为空或过长",
                    (400, "VOCAB_FAMILY_INVALID") => "词族请求无效",
                    (403, "VOCAB_FAMILY_SOURCE_FORBIDDEN") => "这个词暂时不能用来拓展",
                    (404, "VOCAB_NOTEBOOK_ITEM_NOT_FOUND") => "生词本里没有这个词",
                    (404, "VOCAB_NOTEBOOK_MEANING_NOT_FOUND") => "这条释义已不在词库中，请重新搜索",
                    (404, "VOCAB_STUDENT_NOT_FOUND") => "学生不存在",
                    (409, "VOCAB_NOTEBOOK_ITEM_NOT_REJECTED") => "这个词已不需要重新提交，请刷新",
                    (503, "VOCAB_CATALOG_UNAVAILABLE") => "词库暂时不可用，请重试",
                    (400, "VOCAB_PHOTO_INVALID") => "请上传一张 20 MB 以内的 JPG 或 PNG 图片",
                    (503, "VOCAB_PHOTO_IMPORT_UNAVAILABLE") => "拍照导入暂时不可用，请稍后再试，或搜索单词加入",
                    _ => null,
                };
                if (message != null) return Error(status, text, message);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or JsonException or InvalidOperationException or ArgumentException) { }
        return Error(503, "VOCAB_SERVICE_UNAVAILABLE", "词汇服务暂时不可用，请重试");
    }

    public static IActionResult Error(int status, string code, string message) =>
        new ObjectResult(new { success = false, errorCode = code, message }) { StatusCode = status };
}
