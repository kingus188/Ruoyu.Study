using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi.Dto;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity;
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
        var mistakeEntity = new MistakeEntity
        {
            Subject = request.SubjectId,
            Date = request.Date,
            Source = ImageConvertor.ReadFromBase64(request.ImageData)
        };

        var dbEngine = Database.GetStudentDb(studentId);
        MistakeService.Add(dbEngine, mistakeEntity);
        return Ok();
    }

    [HttpPost("Query")]
    public List<MistakeDto> Query([FromBody] QueryMistakeDto request, [FromQuery] string studentId)
    {
        var where = new WhereConditions();
        where.Add(MistakeTable.Subject, request.SubjectId);
        where.Add(MistakeTable.Date, request.Before, WhereOperator.LessThan);
        var orderBy = new OrderByCondition(MistakeTable.Date, true);
        var pageParam = new PageParam
        {
            PageNumber = 1,
            PageSize = request.TackCount
        };

        var dbEngine = Database.GetStudentDb(studentId);

        var ret = dbEngine.PageSelect<MistakeEntity>(where, orderBy, pageParam, out var _, out var _);
        return ret.Select(p => new MistakeDto
        {
            Id = p.Id,
            SubjectId = p.Subject,
            Date = p.Date,
            ImageData = Convert.ToBase64String(p.Source)
        }).ToList();
    }

    [HttpPost("Commit")]
    public IActionResult Delete([FromBody] StringPayload request, [FromQuery] string studentId)
    {
        var dbEngine = Database.GetStudentDb(studentId);
        dbEngine.Delete<MistakeEntity>(request.Value);
        return Ok();
    }
}

public class AddMistakeDto
{
    public int SubjectId { get; set; }

    public string ImageData { get; set; }

    public DateTime Date { get; set; }
}

public class MistakeDto : AddMistakeDto
{
    public string Id { get; set; }
}

public class QueryMistakeDto
{
    public int SubjectId { get; set; }

    public DateTime Before { get; set; }

    public int TackCount { get; set; } = 5;
}