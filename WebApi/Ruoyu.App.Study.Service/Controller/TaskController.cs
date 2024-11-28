using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi.Dto;
using Qz.Infra.Database.Dto;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class TaskController : AllUserControllerBase
{
    [HttpGet("Unfinished")]
    [ProducesResponseType(typeof(List<TaskDto>), 200)]
    public async Task<IActionResult> GetUnfinished(string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var result = new List<TaskDto>();
            var dbEngine = StudentDb.Get(stu, true);
            var dic = StudyTaskService.Unfinished(dbEngine);
            foreach(var group in dic)
            {
                result.Add(new TaskDto
                {
                    Id = group.Key,
                    AssignedDate = group.Value[0].AssignedDate,
                    Count = group.Value.Count,
                });
            }
            return Ok(result);
        });
    }

    [HttpPost("Print")]
    [ProducesResponseType(typeof(PageResultDto<StringPayload>), 200)]
    public async Task<IActionResult> GetPrintDetail([FromBody] QueryTaskDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            return NoContent();
        });
    }
}

public class QueryTaskDto : PageQueryDto
{
    public string Id { get; set; }
}