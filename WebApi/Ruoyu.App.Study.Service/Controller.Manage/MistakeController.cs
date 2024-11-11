using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi;
using Qz.Infra.Auth.WebApi.Dto;
using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Dto;
using Qz.Infra.Database.Input;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;

namespace Ruoyu.App.Study.Service.Controller.Manage;

[ApiController]
[Route("System/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = DefaultApiRoles.Administrator)]
public class MistakeController : ControllerBase
{
    [HttpPost("QueryUnSync")]
    public async Task<PageResultDto<ReviewMistakeEntity>> QueryUnSync([FromBody] PageQueryDto request)
    {
        return await Task.Run(() =>
        {
            var orderBy = new OrderByCondition(ReviewMistakeTable.Id);
            var dbEngine = DbContainer.Get<RuoyuStudyDbEngine>();
            var ret = dbEngine.PageSelect<ReviewMistakeEntity>(null, orderBy, request.GetPageParam(), 
                out var totalPages, out var totalCount);

            return new PageResultDto<ReviewMistakeEntity>
            {
                Items = ret,
                PageNumber = request.PageNumber,
                TotalCount = totalCount,
                TotalPage = totalPages,
            };
        });
    }

    [HttpGet("MistakeDetail")]
    public async Task<MistakeDto> MistakeDetail(string stuId, string mistakeId)
    {
        return await Task.Run(() =>
        {
            var where = new WhereConditions();
            where.Add(MistakeTable.Id, mistakeId);
            var dbEngine = Database.GetStudentDb(stuId);
            var ret = dbEngine.Select<MistakeEntity>(where, null);
            return ret.FirstOrDefault()?.ToDto();
        });
    }

    [HttpPost("SetSyncFlag")]
    public IActionResult SetSyncFlag([FromBody] SetSyncFlagDto request, [FromQuery] string studentId)
    {
        var where = new WhereConditions();
        where.Add(MistakeTable.Id, request.MistakeId);
        var input = new InputValues();
        input.Add(MistakeTable.ReadyToLib, request.Pass);
        if (request.Pass)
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

    public bool Pass { get; set; }

    public string Comments { get; set; }
}