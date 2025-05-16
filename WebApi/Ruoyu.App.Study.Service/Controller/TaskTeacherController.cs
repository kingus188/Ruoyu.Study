using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.WebApi.Controller.Base;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Controller.Base;
using Ruoyu.Domain.Study;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("Task/Teacher")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Assistants)]
public class TaskTeacherController : ControllerBase
{
    [HttpPost("Grading")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Grading([FromBody] TaskGradingDto request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            try
            {
                var success = TaskService.Grading(dbEngine, request.TaskId, request.ItemId, request.IsCorrect, request.Comments);
                return success ? Ok(true) : StatusCode(StatusCodes.Status409Conflict, false);
            }
            catch(FileNotFoundException)
            {
                return StatusCode(StatusCodes.Status404NotFound);
            }
        }));
    }

    [HttpPost("New")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> New([FromBody] NewTaskDto request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, (_, stuEntity, dbEngine) =>
        {
            var taskId = TaskService.New(dbEngine,
                request.Questions, request.Subject, stuEntity.Grade);
            return Ok(taskId);
        }));
    }
}