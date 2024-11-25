using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.TokenBearer.ClaimExt;
using Qz.Infra.Auth.WebApi.Dto;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class MistakeController : ControllerBase
{
    [HttpPost("Commit")]
    public async Task<IActionResult> Commit([FromBody] AddMistakeDto request, [FromQuery] string studentId) 
    {
        // 需要考虑当前用户是否关联这个学生
        var checkRet = await UserInfoService.ContainsStudentAsync(User.GetUserId(), studentId);
        if (!checkRet.Item1)
        {
            return Forbid();
        }

        var success = await Task.Run(() =>
        {
            var mistakeEntity = request.ToEntity(checkRet.Item2);
            var dbEngine = StudentDb.Get(studentId, true);
            MistakeService.Add(dbEngine, mistakeEntity);
            return true;
        });

        return success ? Ok() : StatusCode(500);
    }

    [HttpPost("Query")]
    [ProducesResponseType(typeof(List<MistakeDto>), 200)]
    public async Task<IActionResult> Query([FromBody] QueryMistakeDto request, [FromQuery] string studentId)
    {
        var checkRet = await UserInfoService.ContainsStudentAsync(User.GetUserId(), studentId);
        if (!checkRet.Item1)
        {
            return Forbid();
        }
        return await Task.Run(() =>
        {
            var mistakes = QueryMistake(request, studentId);
            return Ok(mistakes);
        });
    }

    [HttpPost("Delete")]
    [ProducesResponseType(typeof(bool), 200)]
    public async Task<IActionResult> Delete([FromBody] StringPayload request, [FromQuery] string studentId)
    {
        var checkRet = await UserInfoService.ContainsStudentAsync(User.GetUserId(), studentId);
        if (!checkRet.Item1)
        {
            return Forbid();
        }
        var dbEngine = StudentDb.Get(studentId, true);
        var ret = MistakeService.Delete(dbEngine, request.Value);
        return Ok(ret);
    }

    [HttpPost("Update")]
    public IActionResult Update([FromBody] MistakeDto request, [FromQuery] string studentId)
    {
        // 只更新图片，学科，时间，已归档数据不允许更新
        return Ok();
    }

    internal static List<MistakeDto> QueryMistake(QueryMistakeDto request, string studentId, 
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

internal static class MistakeExt
{
    internal static MistakeEntity ToEntity(this AddMistakeDto dto, StudentEntity student)
    {
        var mistake = new MistakeEntity
        {
            Subject = dto.SubjectId,
            Grade = dto.Grade,
            Date = dto.Date,
            Source = ImageReader.FromBase64(dto.ImageData)
        };

        if(mistake.Grade <= 0)
        {
            mistake.Grade = student.Grade;
        }

        return mistake;
    }

    internal static MistakeDto ToDto(this MistakeEntity entity)
    {
        return new MistakeDto
        {
            Id = entity.Id,
            SubjectId = entity.Subject,
            Date = entity.Date,
            ImageData = Convert.ToBase64String(entity.Source),
            Comments = entity.Comments
        };
    }
}