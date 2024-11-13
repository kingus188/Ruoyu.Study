using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi.Dto;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class MistakeController : ControllerBase
{
    [HttpPost("Commit")]
    public IActionResult Commit([FromBody] AddMistakeDto request, [FromQuery] string studentId) 
    {
        // TODO: 需要考虑当前用户是否关联这个学生
        var mistakeEntity = request.ToEntity();
        var dbEngine = StudentDb.GetOrCreate(studentId);
        MistakeService.Add(dbEngine, mistakeEntity);
        return Ok();
    }

    [HttpPost("Query")]
    public List<MistakeDto> Query([FromBody] QueryMistakeDto request, [FromQuery] string studentId)
    {
        return QueryMistake(request, studentId);
    }

    [HttpPost("Delete")]
    public IActionResult Delete([FromBody] StringPayload request, [FromQuery] string studentId)
    {
        var dbEngine = StudentDb.GetOrCreate(studentId);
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

        var dbEngine = StudentDb.GetOrCreate(studentId);

        var ret = dbEngine.PageSelect<MistakeEntity>(where, orderBy, pageParam, out var _, out var _);
        return ret.Select(p => p.ToDto()).ToList();
    }
}

public class AddMistakeDto
{
    public int SubjectId { get; set; }

    public string ImageData { get; set; }

    public DateTime Date { get; set; }

    internal MistakeEntity ToEntity()
    {
        return new MistakeEntity
        {
            Subject =SubjectId,
            Date = Date,
            Source = ImageConvertor.ReadFromBase64(ImageData)
        };
    }
}

public class MistakeDto : AddMistakeDto
{
    public string Id { get; set; }

    public string Comments { get; set; }
}

public static class MistakeExt
{
    public static MistakeDto ToDto(this MistakeEntity entity)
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

public class QueryMistakeDto
{
    public int SubjectId { get; set; }

    public DateTime Before { get; set; }

    public int TackCount { get; set; } = 5;
}