using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Service.Roles;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class StudyTaskController : ControllerBase
{
    [HttpGet("task")]
    public IActionResult GetTask()
    {
        return NoContent();
    }

    [HttpGet("answer")]
    public IActionResult GetAnswer()
    {
        return NoContent();
    }
}