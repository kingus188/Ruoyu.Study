using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi.Dto;
using Qz.Infra.Database.Dto;
using Ruoyu.App.Service.Controller;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Tools;
using System.Collections.Generic;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class TaskController : NormalUserControllerBase
{
    [HttpGet("Unfinished")]
    [ProducesResponseType(typeof(List<TaskDto>), 200)]
    public async Task<IActionResult> GetUnfinished(string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var result = new List<TaskDto>();
            var dbEngine = StudentDb.Get(stu);
            var dic = TaskService.Unfinished(dbEngine);
            foreach(var group in dic)
            {
                result.Add(new TaskDto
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

    [HttpPost("Print")]
    [ProducesResponseType(typeof(PageResultDto<string>), 200)]
    public async Task<IActionResult> GetPrintDetail([FromBody] QueryTaskDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var pageParam = request.GetPageParam();
            var dbEngine = StudentDb.Get(stu);
            return dbEngine.Executor.Transaction(tran =>
            {
                var data = TaskService.GetPrintImage(dbEngine, tran,
                    QuestionLibraryDb.GetQuestionDb,
                    request.Id, pageParam, out var totalPage, out var totalCount);
                return Ok(new PageResultDto<string>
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

public class QueryTaskDto : PageQueryDto
{
    public string Id { get; set; }
}