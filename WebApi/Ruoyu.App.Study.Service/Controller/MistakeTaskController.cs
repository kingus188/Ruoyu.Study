using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.WebApi.Controller.Base;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Controller.Base;
using Ruoyu.Domain.Study;

namespace Ruoyu.App.Study.Service.Controller;

partial class MistakeController
{
    [HttpPost("Redo/Auto")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> Redo([FromBody] CreateRedoMistakeTaskDto request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var taskInfo = MistakeService.GetTaskInfoByFrequency(dbEngine,
                request.SubjectId, request.Grade);

            var taskId = TaskService.New(dbEngine,
                taskInfo, request.SubjectId, request.Grade);
            return Ok(taskId);
        }));
    }

    [HttpPost("Redo/Manual")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> Redo([FromBody] List<string> mistakes, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var taskInfo = MistakeService.GetTaskInfoByMistake(dbEngine, 
                mistakes, out var subject, out var grade);

            var taskId = TaskService.New(dbEngine,
                taskInfo, subject, grade);
            return Ok(taskId);
        }));
    }
}