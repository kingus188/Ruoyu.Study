using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Database.Condition;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class MistakeController : ControllerBase
{
    [HttpPost("Commit")]
    public IActionResult Commit([FromBody] MistakeDto request, [FromQuery] string studentId) 
    {
        var mistakeEntity = new MistakeEntity
        {
            Subject = request.SubjectId,
            Date = request.Date,
            Source = ImageConvertor.ReadFromBase64(request.ImageData)
        };

        var dbEngine = ServiceEnv.GetRuoyuStudyDbEngine(studentId);
        MistakeService.Add(dbEngine, mistakeEntity);
        return Ok();
    }

    [HttpPost("Query")]
    public List<MistakeEntity> Query([FromBody] QueryMistakeDto request)
    {
        var where = new WhereConditions();
        where.Add(MistakeTable.Subject, request.SubjectId);
        where.Add(MistakeTable.Date, request.Before, WhereOperator.LessThan);
        var orderBy = new OrderByCondition(MistakeTable.Date, true);

        var dbEngine = ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId);

        var data = dbEngine.Select<MistakeEntity>(where, orderBy);
        return data.Take(request.TackCount).ToList();
    }
}

public class MistakeDto
{
    public int SubjectId { get; set; }

    public string ImageData { get; set; }

    public DateTime Date { get; set; }
}

public class QueryMistakeDto
{
    public string StudentId { get; set; }

    public int SubjectId { get; set; }

    public DateTime Before { get; set; }

    public int TackCount { get; set; } = 5;
}