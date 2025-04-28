using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Study.Dto;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database;
using System.Data;

namespace Ruoyu.App.Study.Service.Controller;

partial class MistakeController
{
    [HttpPost("Redo/Auto")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> Redo([FromBody] CreateRedoMistakeTaskDto request, [FromQuery] string stu)
    {
        return await MyStudentDbAsync(stu, dbEngine =>
        {
            var taskId = TaskService.New(dbEngine,
                (StudentDbEngine engine, IDbTransaction tran, out int subject, out int grade)
                    =>
                {
                    subject = request.SubjectId;
                    grade = request.Grade;
                    return MistakeService.GetLibraryIdList(engine, tran,
                        request.SubjectId, request.Grade, request.TackCount);
                });
            return Ok(taskId);
        });
    }

    [HttpPost("Redo/Manual")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> Redo([FromBody] List<string> mistakes, [FromQuery] string stu)
    {
        return await MyStudentDbAsync(stu, dbEngine =>
        {
            var taskId = TaskService.New(dbEngine,
                (StudentDbEngine engine, IDbTransaction tran, out int subject, out int grade)
                    => MistakeService.GetLibraryIdByMistake(engine, tran, mistakes, out subject, out grade));
            return Ok(taskId);
        });
    }
}