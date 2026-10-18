using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/ai-tutor/problems")]
public sealed class AiTutorController(AiTutorClient client) : ControllerBase
{
    // No body binding: authorization completes before the bounded application reader runs.
    [HttpPost("recognize")]
    public Task<IActionResult> RecognizeAsync() => client.ExecuteAsync(Request, false);

    [HttpPost("solve")]
    public Task<IActionResult> SolveAsync() => client.ExecuteAsync(Request, true);
}
