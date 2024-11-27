using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Service.Roles;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class TaskController : AllUserControllerBase
{
    [HttpGet("taskList")]
    public IActionResult GetTaskList(string studentId)
    {
        return NoContent();
    }

    [HttpGet("taskDetail")]
    public IActionResult GetTaskDetail(string taskId, string studentId)
    {
        return NoContent();
    }

    [HttpGet("answer")]
    public IActionResult GetAnswer(string taskId, string studentId)
    {
        return NoContent();
    }
}