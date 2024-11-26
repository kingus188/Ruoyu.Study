using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi;
using Qz.Infra.Auth.WebApi.Dto;
using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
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
            var dbEngine = DbContainer.Get<MainDbEngine>();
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
            var dbEngine = StudentDb.Get(stuId);
            var ret = dbEngine?.Select<MistakeEntity>(where, null);
            return ret?.FirstOrDefault()?.ToDto();
        });
    }

    [HttpPost("SetSyncFlag")]
    public async Task<IActionResult> SetSyncFlag([FromBody] SetSyncFlagDto request, [FromQuery] string studentId)
    {
        return await Task.Run(() =>
        {
            var mainDb = DbContainer.Get<MainDbEngine>();
            var studentDb = StudentDb.Get(studentId, true);
            MistakeService.SetReviewResult(mainDb, studentDb, request, studentId);
            return Ok();
        });
    }
}