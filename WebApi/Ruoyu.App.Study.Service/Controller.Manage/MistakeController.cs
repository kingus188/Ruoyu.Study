using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;

namespace Ruoyu.App.Study.Service.Controller.Manage;

[ApiController]
[Route("System/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = DefaultApiRoles.Administrator)]
public class MistakeController : ControllerBase
{
    [HttpPost("QueryUnSync")]
    public List<MistakeDto> QueryUnSync([FromBody] QueryMistakeDto request, [FromQuery] string studentId)
    {
        var where = new WhereConditions();
        where.Add(MistakeTable.SyncToLib, false);
        where.AddIsNull(MistakeTable.Comments);

        // 管理员接口不限制查询学生是否属于当前用户
        return Controller.MistakeController.QueryMistake(request, studentId, where);
    }

    [HttpPost("SetSyncFlag")]
    public IActionResult SetSyncFlag([FromBody] SetSyncFlagDto request, [FromQuery] string studentId)
    {
        var where = new WhereConditions();
        where.Add(MistakeTable.Id, request.MistakeId);
        var input = new InputValues();
        input.Add(MistakeTable.SyncToLib, request.IsSyncToLib);
        if (request.IsSyncToLib)
        {
            input.AddNull(MistakeTable.Comments);
        }
        else if (string.IsNullOrEmpty(request.Comments))
        {
            input.Add(MistakeTable.Comments, "图片内容不正确");
        }
        else
        {
            input.Add(MistakeTable.Comments, request.Comments);
        }

        var dbEngine = Database.GetStudentDb(studentId);
        dbEngine.Update(MistakeTable.TableName, input, where);
        return Ok();
    }
}

public class SetSyncFlagDto
{
    public string MistakeId { get; set; }

    public bool IsSyncToLib { get; set; }

    public string Comments { get; set; }
}