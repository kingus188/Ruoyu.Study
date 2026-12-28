using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Ruoyu.Study.MistakeBff.HttpClients;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace WebApi.Mcp;

// Only typed tool methods select actions. Bind the verified grant to a fresh request so
// portal reads can reuse their ownership checks and projections without client headers.
internal sealed class PortalQuery(IHttpContextAccessor accessor, IOptions<JsonOptions> json)
{
    private const int MaxFileBytes = 16 * 1024 * 1024;
    private HttpContext Context => accessor.HttpContext ?? throw new McpException("Missing request.");
    private McpGrants.Grant Grant => Context.Features.Get<McpGrants.Grant>() ?? throw new McpException("Access denied.");
    internal StudentInfo Learner => Context.Features.Get<StudentInfo>() ?? throw new McpException("Access denied.");
    internal string StudentId => Grant.StudentId;
    internal Guid Student => Guid.TryParse(StudentId, out var id) && id != Guid.Empty
        ? id : throw new McpException("This query requires a valid learner ID.");

    internal Task<CallToolResult> ReadWithBodyAsync<T>(CancellationToken ct, object body, Func<T, Task<IActionResult>> read)
        where T : ControllerBase => ReadAsync<T>(ct, async controller =>
    {
        using var stream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(body));
        controller.Request.Method = HttpMethods.Post;
        controller.Request.ContentLength = stream.Length;
        controller.Request.ContentType = "application/json";
        controller.Request.Body = stream;
        return await read(controller);
    });

    internal async Task<CallToolResult> ReadAsync<T>(CancellationToken ct, Func<T, Task<IActionResult>> read,
        params (string Name, object? Value)[] filters) where T : ControllerBase
    {
        var http = new DefaultHttpContext
        {
            RequestServices = Context.RequestServices,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", Grant.Owner)], "MCP")),
            RequestAborted = ct
        };
        http.Request.Method = HttpMethods.Get;
        var query = QueryString.Create("studentId", StudentId);
        foreach (var (name, value) in filters)
        {
            if (value == null) continue;
            var text = value is DateOnly day ? day.ToString("O", CultureInfo.InvariantCulture)
                : Convert.ToString(value, CultureInfo.InvariantCulture)!;
            query = query.Add(name, text);
        }
        http.Request.QueryString = query;
        var controller = ActivatorUtilities.CreateInstance<T>(http.RequestServices);
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        try
        {
            var result = await read(controller);
            if (result is HomeworkFileResult download)
                return await DownloadAsync(controller.ControllerContext, download, ct);
            ct.ThrowIfCancellationRequested();
            var status = (result as IStatusCodeActionResult)?.StatusCode ?? http.Response.StatusCode;
            if (status is < 200 or >= 300 || result is ForbidResult)
                throw new McpException(status == 400 ? "Invalid query parameters." : "Record unavailable or access denied.");
            return result switch
            {
                ObjectResult obj => Json(obj.Value),
                JsonResult obj => Json(obj.Value),
                ContentResult { Content: { } content } => Json(JsonNode.Parse(content)),
                FileContentResult file => File(file),
                _ => throw new McpException("The query returned no data.")
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException)
        {
            throw new McpException("The query service is unavailable.");
        }
    }

    internal CallToolResult Json(object? value)
    {
        var data = value as JsonNode ?? JsonSerializer.SerializeToNode(value, json.Value.JsonSerializerOptions);
        if (data is null || data is JsonObject obj && obj["success"]?.GetValueKind() == JsonValueKind.False)
            throw new McpException("The query failed.");

        var images = new List<ContentBlock>();
        if (data is JsonObject root)
        {
            VerifyStudent(root);
            if (root["data"] is JsonObject payload) VerifyStudent(payload);
            // Tutor messages and paper previews carry data URLs. Keep those bytes out of the text context.
            ExtractImage(root, images);
            if (root["messages"] is JsonArray messages)
                foreach (var message in messages.OfType<JsonObject>()) ExtractImage(message, images);
            var execution = root["execution"] as JsonObject ?? root;
            if (execution["input"] is JsonObject input) ExtractImage(input, images);
            if (execution["inputs"] is JsonArray inputs)
                foreach (var item in inputs.OfType<JsonObject>()) ExtractImage(item, images);
        }
        return new CallToolResult { Content = [new TextContentBlock { Text = data.ToJsonString() }, .. images] };
    }

    private void VerifyStudent(JsonObject record)
    {
        if (record.TryGetPropertyValue("studentId", out var owner) &&
            (owner?.GetValueKind() != JsonValueKind.String ||
                !string.Equals(owner.ToString(), StudentId, StringComparison.OrdinalIgnoreCase)))
            throw new McpException("Unexpected learner in query result.");
    }

    private static void ExtractImage(JsonObject item, List<ContentBlock> images)
    {
        if (item["image"] is not JsonValue image || !image.TryGetValue<string>(out var url)
            || !url.StartsWith("data:image/", StringComparison.Ordinal)) return;
        var marker = url.IndexOf(";base64,", StringComparison.Ordinal);
        if (marker < 0 || url[5..marker] is not ("image/jpeg" or "image/png" or "image/webp"))
            throw new McpException("Invalid image format.");
        try
        {
            var bytes = Convert.FromBase64String(url[(marker + 8)..]);
            images.Add(ImageContentBlock.FromBytes(bytes, url[5..marker]));
            item["image"] = new JsonObject { ["contentIndex"] = images.Count };
        }
        catch (FormatException) { throw new McpException("Invalid image data."); }
    }

    // Worksheet and practice downloads only fetch the file when MVC executes the result.
    private async Task<CallToolResult> DownloadAsync(ControllerContext context, HomeworkFileResult download, CancellationToken ct)
    {
        await using var buffer = new FileBufferingWriteStream(MaxFileBytes, MaxFileBytes);
        var response = context.HttpContext.Response;
        response.Body = buffer;
        await download.ExecuteResultAsync(context);
        if (response.StatusCode != 200 || response.ContentType == null ||
            response.ContentLength is { } length && length != buffer.Length)
            throw new McpException("Record unavailable or access denied.");
        using var data = new MemoryStream((int)buffer.Length);
        await buffer.DrainBufferAsync(data, ct);
        return File(new FileContentResult(data.GetBuffer(), response.ContentType));
    }

    private CallToolResult File(FileContentResult file)
    {
        var bytes = file.FileContents;
        if (bytes.Length > MaxFileBytes) throw new McpException("The file is too large.");
        if (file.ContentType == "application/json") return Json(JsonNode.Parse(bytes));
        ContentBlock block = file.ContentType switch
        {
            "image/jpeg" or "image/png" or "image/webp" => ImageContentBlock.FromBytes(bytes, file.ContentType),
            "application/pdf" or "application/octet-stream" when bytes.AsSpan().StartsWith("%PDF-"u8)
                => new EmbeddedResourceBlock
                {
                    Resource = BlobResourceContents.FromBytes(bytes, $"urn:uuid:{Guid.NewGuid():D}", "application/pdf")
                },
            _ => throw new McpException("Unsupported file type.")
        };
        return new CallToolResult { Content = [block] };
    }
}
