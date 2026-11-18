using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController, Authorize, Route("api/ai-tutor/tutoring")]
public sealed class AiTutorQuestionController(AiTutorQuestionHistoryClient history, AiTutorCollectionClient collection, StudentAuthorizationService students, AiTutorOptions options) : ControllerBase
{
    [HttpGet("conversations/{id:guid}/assets/{assetId:guid}")]
    public Task<IActionResult> AssetAsync(Guid id, Guid assetId) => history.ReadAsync(HttpContext, id, assetId);
    [HttpGet("conversations/{id:guid}/questions")]
    public Task<IActionResult> QuestionsAsync(Guid id) => history.ReadAsync(HttpContext, id);
    [HttpGet("question-operations/{id:guid}")]
    public async Task<IActionResult> CollectionAsync(Guid id, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        if (!options.CollectMistakes) return NotFound();
        var student = await students.ResolveAsync(User, AiTutorStudentContext.RequestedId(HttpContext), ct);
        if (student == null) return StudentAuthorizationService.StudentForbidden();
        try { return Ok(await collection.StatusAsync(HttpContext, student.Id, id, ct)); }
        catch (AiTutorCollectionException ex) { return StatusCode(ex.StatusCode, new { code = ex.Code }); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return StatusCode(504, new { code = "QUESTION_COLLECTION_TIMEOUT" }); }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException or System.Text.Json.JsonException) { return StatusCode(502); }
    }
}
