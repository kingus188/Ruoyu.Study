using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Dto;
using Qz.Infra.Database.Model;
using Ruoyu.App.Service.Controller;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class TaskController : SelfStudentControllerBase
{
    [HttpGet("Unfinished")]
    [ProducesResponseType(typeof(List<TaskInfoDto>), 200)]
    public async Task<IActionResult> GetUnfinished(string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var result = new List<TaskInfoDto>();
            var dbEngine = StudentDb.Get(stu);
            var dic = TaskService.GetUnfinished(dbEngine);
            foreach(var group in dic)
            {
                result.Add(new TaskInfoDto
                {
                    TaskId = group.Key,
                    AssignedDate = group.Value[0].AssignedDate,
                    Subject = group.Value[0].Subject,
                    Grade = group.Value[0].Grade,
                    ItemCount = group.Value.Count,
                });
            }
            return Ok(result);
        });
    }

    [HttpGet("Detail")]
    [ProducesResponseType(typeof(List<TaskItemDto>), 200)]
    public async Task<IActionResult> Detail([FromQuery] string id, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var where = new WhereConditions();
            where.Add(TaskTable.TaskId, id);
            var dbEngine = StudentDb.Get(stu);
            var items = dbEngine.Select<TaskEntity>(where, null);
            return Ok(items.Select(p => p.ToDto()).ToList());
        });
    }

    [HttpPost("Commit")]
    [ProducesResponseType(typeof(bool), 200)]
    [ProducesResponseType(typeof(string), 500)]
    public async Task<IActionResult> Commit([FromBody] TaskCommitDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var image = ImageTool.FromBase64(request.ResultImg);
            var ret = TaskService.Commit(dbEngine, request.TaskId, request.ItemId, image, request.ResultTxt);
            return ret ? StatusCode(StatusCodes.Status500InternalServerError) : Ok(true);
        });
    }

    [HttpPost("Print")]
    [ProducesResponseType(typeof(PageResult<string>), 200)]
    public async Task<IActionResult> GetPrintDetail([FromBody] TaskQueryImageDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var pageParam = new PageQueryDto { PageNumber = request.PageNumber, PageSize = request.PageSize}.GetPageParam();
            var dbEngine = StudentDb.Get(stu);
            return dbEngine.Executor.Transaction(tran =>
            {
                var data = TaskService.GetPrintImage(dbEngine, tran,
                    QuestionLibraryDb.GetQuestionDb,
                    request.Id, pageParam, out var totalPage, out var totalCount);

                return Ok(new PageResult<string>
                {
                    Items = data.Select(ImageTool.ToBase64).ToList(),
                    PageNumber = request.PageNumber,
                    TotalPage = totalPage,
                    TotalCount = totalCount
                });
            });
        });
    }
}