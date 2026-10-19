using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/ai-tutor/tutoring")]
public sealed class AiTutorChatController(AiTutorChatClient client) : ControllerBase
{
    // Authorization finishes before the operation reads any request bytes.
    [HttpPost("chat")]
    public Task<IActionResult> ChatAsync() => client.ExecuteAsync(HttpContext);
}
