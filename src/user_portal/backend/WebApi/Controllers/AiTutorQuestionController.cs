using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController, Authorize, Route("api/ai-tutor/tutoring")]
public sealed class AiTutorQuestionController(AiTutorQuestionHistoryClient history) : ControllerBase
{
    [HttpGet("conversations/{id:guid}/assets/{assetId:guid}")]
    public Task<IActionResult> AssetAsync(Guid id, Guid assetId) => history.ReadAsync(HttpContext, id, assetId);
    [HttpGet("conversations/{id:guid}/questions")]
    public Task<IActionResult> QuestionsAsync(Guid id) => history.ReadAsync(HttpContext, id);
}
