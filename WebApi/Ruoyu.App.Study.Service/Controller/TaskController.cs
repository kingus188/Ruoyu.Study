using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Dto;
using Qz.Infra.Database.Model;
using Qz.Infra.WebApi.Controller.Base;
using Qz.Infra.WebApi.Dto;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Controller.Base;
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
public class TaskController : ControllerBase
{
    [HttpPost("Commit")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> Commit([FromBody] TaskCommitDto request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var image = ImageTool.FromBase64(request.ResultImg);
            try
            {
                var success = TaskService.Commit(dbEngine, request.TaskId, request.ItemId, image, request.ResultTxt);
                return success ? Ok(true) : StatusCode(StatusCodes.Status409Conflict, false);
            }
            catch (FileNotFoundException)
            {
                return StatusCode(StatusCodes.Status404NotFound);
            }
            catch (InvalidOperationException)
            {
                return StatusCode(StatusCodes.Status409Conflict, false);
            }
        }));
    }

    [HttpPost("Delete")]
    public async Task<ActionResult<bool>> Delete([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine => TaskService.Delete(dbEngine, request.Value)));
    }

    [HttpGet("Unfinished")]
    [ProducesResponseType(typeof(List<TaskInfoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnfinished([FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var tasks = TaskService.GetUnfinished(dbEngine);
            return Ok(tasks.Values.Select(p => p.ToDto()).ToList());
        }));
    }

    [HttpGet("Unfinished/Full")]
    [ProducesResponseType(typeof(List<TaskFullInfoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnfinishedFull([FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var tasks = TaskService.GetUnfinished(dbEngine);
            return Ok(tasks.Values.Select(p => p.ToFullDto()).ToList());
        }));
    }

    [HttpGet("Detail")]
    [ProducesResponseType(typeof(List<TaskItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Detail([FromQuery] string id, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var where = new WhereConditions();
            where.Add(TaskTable.TaskId, id);
            var items = dbEngine.Select<TaskEntity>(where, null);
            return Ok(items.Select(p => p.ToDto(ThumbnailImage.Compress1M720)).ToList());
        }));
    }

    [HttpPost("Print")]
    [ProducesResponseType(typeof(PageResult<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPrintDetail([FromBody] TaskQueryImageDto request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var pageParam = new PageQueryDto { PageNumber = request.PageNumber, PageSize = request.PageSize}.GetPageParam();
            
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
        }));
    }

    [HttpGet("Print/Mistake")]
    [ProducesResponseType(typeof(string[]), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMistakePrintDetail([FromQuery] string taskId, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var data = TaskService.GetPrintImage(dbEngine, taskId);
            return Ok(data.Select( p => ImageTool.ToBase64(ThumbnailImage.Compress1M720(p))).ToArray());
        }));
    }
}