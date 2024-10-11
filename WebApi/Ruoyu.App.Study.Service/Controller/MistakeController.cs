using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Service.Roles;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class MistakeController : ControllerBase
{
    [HttpPost("Commit")]
    public IActionResult Commit([FromBody] MistakeDto request, [FromQuery] string studentId) 
    {
        return Ok();
    }
}

public class MistakeDto
{
    public string SubjectId { get; set; }

    public string ImageData { get; set; }

    public DateTime Date { get; set; }
}