using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.WebApi.Controller.Base;
using Qz.Infra.WebApi.Dto;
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
            var result = TaskService.Grading(dbEngine, request.TaskId, request.ItemId, request.IsCorrect, request.Comments);
            return result.Item1 ? Ok(true) : StatusCode(StatusCodes.Status409Conflict, result.Item2);
        }));
    }

    [HttpPost("New")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> New([FromBody] NewTaskDto request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, (_, stuEntity, studentDbEngine) =>
        {
            var subject = request.Subject;
            var grade = stuEntity.Grade;

            var taskInfo = request.Questions.Select(p => new KeyValuePair<string, string>(p, null)).ToList();

            var taskId = TaskService.New(studentDbEngine,
                taskInfo, subject, grade);
            return Ok(taskId);
        }));
    }

    [HttpPost("Delete")]
    public async Task<ActionResult<bool>> Delete([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine => TaskService.Delete(dbEngine, request.Value)));
    }
}