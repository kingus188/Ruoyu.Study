using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.Contract.Dto;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Ruoyu.App.Service.Controller;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System.Data;
using System.Net;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class MistakeController : NormalUserControllerBase
{
    [HttpPost("Commit")]
    [ProducesResponseType(typeof(bool), 200)]
    public async Task<IActionResult> Commit([FromBody] AddMistakeDto request, [FromQuery] string stu) 
    {
        if(string.IsNullOrEmpty(request.ImageData)
            || string.IsNullOrWhiteSpace(request.ImageData))
        {
            return BadRequest("无图片信息");
        }

        return await DoIfMyStudent(stu, stuEntity =>
        {
            var mistakeEntity = request.ToEntityForAdd(stuEntity);
            var dbEngine = StudentDb.Get(stu);
            try
            {
                MistakeService.Add(dbEngine, mistakeEntity);
            }
            catch(InvalidOperationException)
            {
                return BadRequest("提交了重复图片");
            }
            return Ok(true);
        });
    }

    [HttpPost("Query")]
    [ProducesResponseType(typeof(List<MistakeDto>), 200)]
    public async Task<IActionResult> Query([FromBody] QueryMistakeDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.GetIfExist(stu);
            if(dbEngine == null)
            {
                return Ok(null);
            }

            var where = new WhereConditions();
            where.Add(MistakeTable.Subject, request.SubjectId);
            where.Add(MistakeTable.Date, request.Before, WhereOperator.LessThan);
            if(request.Archived)
            {
                where.AddIsNotNull(MistakeTable.LibId);
            }
            var orderBy = new OrderByCondition(MistakeTable.Date, true);
            var pageParam = new PageParam
            {
                PageNumber = 1,
                PageSize = request.TackCount
            };

            var ret = dbEngine.PageSelect<MistakeEntity>(where, orderBy, pageParam, out var _, out var _);
            return Ok(ret.Select(p => p.ToDto(true)).ToList());
        });
    }

    [HttpGet("Detail")]
    [ProducesResponseType(typeof(MistakeDto), 200)]
    public async Task<IActionResult> Detail(string stu, string mistakeId)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var mistake = GetDetail(stu, mistakeId);
            return mistake == null ? NotFound() : Ok(mistake);
        });
    }

    [HttpPost("Delete")]
    [ProducesResponseType(typeof(bool), 200)]
    [ProducesResponseType(typeof(string), 409)]
    public async Task<IActionResult> Delete([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var success = MistakeService.Delete(dbEngine, request.Value);
            return success ? Ok(true) : StatusCode((int)HttpStatusCode.Conflict, "已归档错题不允许删除");
        });
    }

    [HttpPost("Update")]
    [ProducesResponseType(typeof(bool), 200)]
    [ProducesResponseType(typeof(string), 409)]
    public async Task<IActionResult> Update([FromBody] MistakeDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var success = MistakeService.Update(dbEngine, request.ToEntityForUpdate());
            return success ? Ok(true) : StatusCode((int)HttpStatusCode.Conflict, "已归档错题不允许修改");
        });
    }

    [HttpPost("Img/TurnLeft")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> TurnLeft([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var imageStr = MistakeService.RotateImage(dbEngine, request.Value, false);
            return string.IsNullOrEmpty(imageStr)
                ? StatusCode((int)HttpStatusCode.NotFound)
                : Ok(imageStr);
        });
    }

    [HttpPost("Img/TurnRight")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> TurnRight([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var imageStr = MistakeService.RotateImage(dbEngine, request.Value, true);
            return string.IsNullOrEmpty(imageStr)
                ? StatusCode((int)HttpStatusCode.NotFound)
                : Ok(imageStr);
        });
    }

    [HttpPost("Img/Logs")]
    [ProducesResponseType(typeof(List<MistakeProcessLogDto>), 200)]
    public async Task<IActionResult> ProcessLogs([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var where = new WhereConditions();
            where.Add(MistakeProcessLogTable.MistakeId, request.Value);
            var orderBy = new OrderByCondition(MistakeProcessLogTable.Date);
            var dbEngine = StudentDb.Get(stu);
            var logs = dbEngine.Select<MistakeProcessLogEntity>(where, orderBy)
                .Select(p => p.ToDto(true)).ToList();
            return Ok(logs);
        });
    }

    [HttpPost("Img/Logs/Detail")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> ProcessLogDetail([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var where = new WhereConditions();
            where.Add(MistakeProcessLogTable.Id, request.Value);
            var dbEngine = StudentDb.Get(stu);
            var log = dbEngine.Select<MistakeProcessLogEntity>(where, null).FirstOrDefault();

            if(log == null)
            {
                return NotFound();
            }

            return Ok(log.ToDto(false));
        });
    }

    [HttpPost("Img/Enhance")]
    [ProducesResponseType(typeof(MistakeProcessLogDto), 200)]
    public async Task<IActionResult> Enhance([FromBody] ProcessImageRequestDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var log = MistakeService.EnhanceImage(dbEngine, request.MistakeId, request.ProcessLogId);
            return log == null ? StatusCode((int)HttpStatusCode.NotFound) : Ok(log.ToDto(false));
        });
    }

    [HttpPost("Img/Erase")]
    [ProducesResponseType(typeof(MistakeProcessLogDto), 200)]
    public async Task<IActionResult> Erase([FromBody] ProcessImageRequestDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var log = MistakeService.EraseHandWrite(dbEngine, request.MistakeId, request.ProcessLogId);
            return log == null ? StatusCode((int)HttpStatusCode.NotFound) : Ok(log.ToDto(false));
        });
    }

    [HttpPost("Img/Accept")]
    [ProducesResponseType(typeof(bool), 200)]
    public async Task<IActionResult> Accept([FromBody] ProcessImageRequestDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var ret = MistakeService.AcceptImage(dbEngine, request.MistakeId, request.ProcessLogId, QuestionLibraryDb.GetQuestionDb);
            return ret ? Ok(true) : StatusCode((int)HttpStatusCode.NotFound);
        });
    }

    [HttpPost("Img/Decline")]
    [ProducesResponseType(typeof(bool), 200)]
    public async Task<IActionResult> Decline([FromBody] ProcessImageRequestDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var ret = MistakeService.DeclineImage(dbEngine, request.MistakeId, request.ProcessLogId);
            return ret ? Ok(true) : StatusCode((int)HttpStatusCode.NotFound);
        });
    }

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

    internal static MistakeDto GetDetail(string stu, string mistakeId)
    {
        var where = new WhereConditions();
        where.Add(MistakeTable.Id, mistakeId);
        var dbEngine = StudentDb.GetIfExist(stu);
        var mistake = dbEngine?.Select<MistakeEntity>(where, null)?.FirstOrDefault();
        return mistake?.ToDto(false);
    }
}