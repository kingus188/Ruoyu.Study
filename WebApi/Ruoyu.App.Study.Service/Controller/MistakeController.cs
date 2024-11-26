using Microsoft.AspNetCore.Mvc;
using Org.BouncyCastle.Asn1.Ocsp;
using Qz.Infra.Auth.TokenBearer.ClaimExt;
using Qz.Infra.Auth.WebApi.Dto;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System.Net;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class MistakeController : ControllerBase
{
    [HttpPost("Commit")]
    public async Task<IActionResult> Commit([FromBody] AddMistakeDto request, [FromQuery] string studentId) 
    {
        return await DoIfMyStudent(studentId, stuEntity =>
        {
            var mistakeEntity = request.ToEntityForAdd(stuEntity);
            var dbEngine = StudentDb.Get(studentId, true);
            MistakeService.Add(dbEngine, mistakeEntity);
            return Ok();
        });
    }

    [HttpPost("Query")]
    [ProducesResponseType(typeof(List<MistakeDto>), 200)]
    public async Task<IActionResult> Query([FromBody] QueryMistakeDto request, [FromQuery] string studentId)
    {
        return await DoIfMyStudent(studentId, _ =>
        {
            var mistakes = QueryMistake(request, studentId);
            return Ok(mistakes);
        });
    }

    [HttpPost("Delete")]
    [ProducesResponseType(typeof(bool), 200)]
    [ProducesResponseType(typeof(string), 409)]
    public async Task<IActionResult> Delete([FromBody] StringPayload request, [FromQuery] string studentId)
    {
        return await DoIfMyStudent(studentId, _ =>
        {
            var dbEngine = StudentDb.Get(studentId, true);
            var success = MistakeService.Delete(dbEngine, request.Value);
            return success ? Ok(true) : StatusCode((int)HttpStatusCode.Conflict, "已归档错题不允许删除");
        });
    }

    [HttpPost("Update")]
    [ProducesResponseType(typeof(bool), 200)]
    [ProducesResponseType(typeof(string), 409)]
    public async Task<IActionResult> Update([FromBody] MistakeDto request, [FromQuery] string studentId)
    {
        return await DoIfMyStudent(studentId, _ =>
        {
            var dbEngine = StudentDb.Get(studentId, true);
            var success = MistakeService.Update(dbEngine, request.ToEntityForUpdate());
            return success ? Ok(true) : StatusCode((int)HttpStatusCode.Conflict, "已归档错题不允许修改");
        });
    }

    [HttpPost("Redo/auto")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> Redo([FromBody] RedoMistakeDto request, [FromQuery] string studentId)
    {
        return await DoIfMyStudent(studentId, _ =>
        {
            var dbEngine = StudentDb.Get(studentId, true);
            var redoTaskId = MistakeService.GenerateRedoTask(dbEngine, request.SubjectId, request.Grade, request.TackCount);
            return Ok(redoTaskId);
        });
    }

    [HttpPost("Redo/manual")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> Redo([FromBody] List<string> mistakes, [FromQuery] string studentId)
    {
        return await DoIfMyStudent(studentId, _ =>
        {
            var dbEngine = StudentDb.Get(studentId, true);
            var redoTaskId = MistakeService.GenerateRedoTask(dbEngine, mistakes);
            return Ok(redoTaskId);
        });
    }

    private async Task<IActionResult> DoIfMyStudent(string studentId, Func<StudentEntity, IActionResult> func)
    {
        var checkRet = await UserInfoService.ContainsStudentAsync(User.GetUserId(), studentId);
        if (!checkRet.Item1)
        {
            return Forbid();
        }

        try
        {
            return func(checkRet.Item2);
        }
        catch
        {
            return StatusCode(500);
        }
    }

    private static List<MistakeDto> QueryMistake(QueryMistakeDto request, string studentId, 
        WhereConditions where = null)
    {
        where ??= new WhereConditions();
        where.Add(MistakeTable.Subject, request.SubjectId);
        where.Add(MistakeTable.Date, request.Before, WhereOperator.LessThan);
        var orderBy = new OrderByCondition(MistakeTable.Date, true);
        var pageParam = new PageParam
        {
            PageNumber = 1,
            PageSize = request.TackCount
        };

        var dbEngine = StudentDb.Get(studentId, true);

        var ret = dbEngine.PageSelect<MistakeEntity>(where, orderBy, pageParam, out var _, out var _);
        return ret.Select(p => p.ToDto()).ToList();
    }
}