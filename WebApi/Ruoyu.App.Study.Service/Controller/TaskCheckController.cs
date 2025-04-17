using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Controller.Base;
using Ruoyu.Domain.Study;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("Task/Check")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Assistants)]
public class TaskCheckController : RuoyuStudyStudentController
{
    [HttpPost("Grading")]
    [ProducesResponseType(typeof(bool), 200)]
    [ProducesResponseType(typeof(string), 500)]
    public async Task<IActionResult> Grading([FromBody] TaskGradingDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, dbEngine =>
        {
            try
            {
                var success = TaskService.Grading(dbEngine, request.TaskId, request.ItemId, request.IsCorrect, request.Comments);
                return success ? Ok(success) : StatusCode(StatusCodes.Status409Conflict, false);
            }
            catch(FileNotFoundException)
            {
                return StatusCode(StatusCodes.Status404NotFound);
            }
            catch(InvalidOperationException)
            {
                return StatusCode(StatusCodes.Status409Conflict, false);
            }
        });
    }
}