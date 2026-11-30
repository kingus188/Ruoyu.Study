using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using WebApi.Services;

namespace WebApi.Controllers;

public sealed partial class AiTutorLearningController
{
    private enum Permission { Learning, ReadOriginal, Attach, Submit }

    [AllowAnonymous, HttpPost("/api/ai-tutor/learning/originals/attach")]
    public Task<IActionResult> AttachOriginalAsync([FromServices] StudentSharedOriginals originals) => OriginalAsync(originals, Permission.Attach);

    [AllowAnonymous, HttpPost("/api/ai-tutor/learning/originals/read")]
    public Task<IActionResult> ReadOriginalAsync([FromServices] StudentSharedOriginals originals) => OriginalAsync(originals, Permission.ReadOriginal);

    private Task<IActionResult> OriginalAsync(StudentSharedOriginals originals, Permission permission) => WithLeaseAsync(async (lease, studentId, ct) =>
    {
        if (!AiTutorJson.IsJson(Request.ContentType, Request.Headers.ContentEncoding.Select(value => value ?? ""))) return StatusCode(415);
        var attaching = permission == Permission.Attach;
        var bytes = await AiTutorJson.ReadAsync(Request.Body, Request.ContentLength, ct, attaching ? 6_100_000 : 1024);
        if (bytes is null) return StatusCode(413);
        using var json = AiTutorJson.Parse(bytes);
        var root = json.RootElement;
        if (!OriginalPair(root, attaching ? "image" : "imageId", out var conversation)) return BadRequest();
        if (!lease.Matches(conversation)) return StatusCode(403);
        if (attaching)
        {
            if (AiTutorJson.String(root, "image") is not { } image) return BadRequest();
            var decoded = AiTutorMistakeWriter.Decode(image);
            return Ok(new { imageId = await originals.AttachAsync(studentId, conversation, decoded.Bytes, decoded.Mime, ct) });
        }
        if (!Id(root, "imageId", out var imageId)) return BadRequest();
        var read = await originals.ReadAsync(studentId, conversation, imageId, ct);
        if (read.Bytes.Length == 0) throw new InvalidDataException("Missing shared original.");
        return Ok(new { image = $"data:{read.Mime};base64,{Convert.ToBase64String(read.Bytes)}" });
    }, permission);

    private static bool OriginalPair(JsonElement root, string field, out Guid conversation)
    {
        conversation = default;
        return root.ValueKind == JsonValueKind.Object && root.EnumerateObject().Count() == 2 && root.TryGetProperty(field, out _)
            && Id(root, "conversationId", out conversation);
    }

    private static bool Id(JsonElement root, string field, out Guid id) => Guid.TryParseExact(AiTutorJson.String(root, field), "D", out id) && id != Guid.Empty;
}
