using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.WebApi.Controller.Base;
using Qz.Infra.WebApi.Dto;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Controller.Base;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Controller.StudentTask;

[ApiController]
[Route("Task/Teacher")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Teachers)]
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
            byte[] gradingImage = null;
            if (!string.IsNullOrEmpty(request.GradingImageData))
            {
                gradingImage = ImageTool.FromBase64(request.GradingImageData);
            }
            
            var result = TaskService.Grading(dbEngine, request.TaskId, request.ItemId, request.IsCorrect, request.Comments, gradingImage);
            return result.Item1 ? Ok(true) : StatusCode(StatusCodes.Status409Conflict, result.Item2);
        }));
    }

    [HttpPost("Delete")]
    public async Task<ActionResult<bool>> Delete([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine => TaskService.Delete(dbEngine, request.Value)));
    }
}