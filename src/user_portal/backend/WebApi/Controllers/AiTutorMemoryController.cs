using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/ai-tutor/tutoring/memories")]
public sealed class AiTutorMemoryController(AiTutorMemoryClient client) : ControllerBase
{
    [HttpGet]
    public Task<IActionResult> ListAsync() => client.ExecuteAsync(HttpContext);

    [HttpPut("{id:guid}")]
    public Task<IActionResult> CorrectAsync(Guid id) => client.ExecuteAsync(HttpContext, id);

    [HttpDelete("{id:guid}")]
    public Task<IActionResult> DeleteAsync(Guid id) => client.ExecuteAsync(HttpContext, id);
}
