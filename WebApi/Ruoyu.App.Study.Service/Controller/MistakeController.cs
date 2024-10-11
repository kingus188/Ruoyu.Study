using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class MistakeController : ControllerBase
{
    [HttpPost("Commit")]
    public IActionResult Commit([FromBody] MistakeDto request, [FromQuery] string studentId) 
    {
        var mistakeEntity = new MistakeEntity
        {
            Subject = request.SubjectId,
            Date = request.Date,
            Source = ImageConvertor.ReadFromBase64(request.ImageData)
        };

        var dbEngine = ServiceEnv.GetRuoyuStudyDbEngine(studentId);
        MistakeService.Add(dbEngine, mistakeEntity);
        return Ok();
    }
}

public class MistakeDto
{
    public int SubjectId { get; set; }

    public string ImageData { get; set; }

    public DateTime Date { get; set; }
}