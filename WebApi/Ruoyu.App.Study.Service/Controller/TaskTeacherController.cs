using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Service.Controller;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Tools;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("Task/Teacher")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Teachers)]
public class TaskTeacherController : SelfStudentControllerBase
{
    [HttpPost("Grading")]
    [ProducesResponseType(typeof(bool), 200)]
    [ProducesResponseType(typeof(string), 500)]
    public async Task<IActionResult> Grading([FromBody] TaskGradingDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var image = ImageTool.FromBase64(request.ResultImg);
            var ret = TaskService.Commit(dbEngine, request.TaskId, request.ItemId, image, request.ResultTxt);
            return ret.Item1 ? StatusCode(StatusCodes.Status500InternalServerError, ret.Item2) : Ok(true);
        });
    }
}