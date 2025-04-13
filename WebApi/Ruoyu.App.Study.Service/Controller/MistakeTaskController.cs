using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database;
using System.Data;

namespace Ruoyu.App.Study.Service.Controller;

partial class MistakeController
{
    [HttpPost("Redo/auto")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> Redo([FromBody] CreateRedoMistakeTaskDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var taskId = TaskService.AddNew(dbEngine,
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

    [HttpPost("Redo/manual")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> Redo([FromBody] List<string> mistakes, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var taskId = TaskService.AddNew(dbEngine,
                (StudentDbEngine engine, IDbTransaction tran, out int subject, out int grade)
                    => MistakeService.GetLibraryIdByMistake(engine, tran, mistakes, out subject, out grade));
            return Ok(taskId);
        });
    }
}