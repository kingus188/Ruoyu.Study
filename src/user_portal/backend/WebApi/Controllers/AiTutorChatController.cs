using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/ai-tutor/tutoring")]
public sealed class AiTutorChatController(AiTutorChatClient client, AiTutorStateClient state) : ControllerBase
{
    // Authorization finishes before the operation reads any request bytes.
    [HttpPost("chat"), RequestSizeLimit(AiTutorJson.ChatBytes)]
    public Task<IActionResult> ChatAsync() => client.ExecuteAsync(HttpContext);

    [HttpGet("conversations")]
    public Task<IActionResult> ConversationsAsync() => state.ExecuteAsync(HttpContext, "conversations");

    [HttpDelete("conversations")]
    public Task<IActionResult> ClearConversationsAsync() => state.ClearConversationsAsync(HttpContext);

    [HttpDelete("conversations/{id:guid}")]
    public Task<IActionResult> DeleteConversationAsync(Guid id) => state.DeleteConversationAsync(HttpContext, id);

    [HttpGet("conversations/{id:guid}")]
    public Task<IActionResult> ConversationAsync(Guid id) => state.ExecuteAsync(HttpContext, "conversations", id);

    [HttpGet("executions/{id:guid}")]
    public Task<IActionResult> ExecutionAsync(Guid id) => state.ExecuteAsync(HttpContext, "executions", id);

    [HttpGet("executions/{id:guid}/events")]
    public Task<IActionResult> EventsAsync(Guid id) => client.ExecuteAsync(HttpContext, watchExecution: id);

    [HttpPost("executions/{id:guid}/stop")]
    public Task<IActionResult> StopAsync(Guid id) => state.ExecuteAsync(HttpContext, "executions", id, stop: true);

    [HttpPost("executions/{id:guid}/resume")]
    public Task<IActionResult> ResumeAsync(Guid id) => client.ExecuteAsync(HttpContext, id);
}
