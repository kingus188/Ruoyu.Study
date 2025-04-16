using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.Contract.Dto;
using Ruoyu.App.Service.Controller;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("Task/Cache")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class TaskCacheController : SelfStudentControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<TaskUploadCacheDto>), 200)]
    public async Task<IActionResult> GetAll(string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var entities = dbEngine.Select<TaskUploadCacheEntity>(null, null);
            return Ok(entities?.Select(p => p.ToDto()));
        });
    }

    [HttpPost("Upload")]
    [ProducesResponseType(typeof(List<TaskUploadCacheDto>), 200)]
    public async Task<IActionResult> Upload([FromBody] StringPayload request, [FromQuery] string stu)
    {
        throw new NotImplementedException();
    }

    [HttpGet("Detail")]
    [ProducesResponseType(typeof(TaskUploadCacheDto), 200)]
    public async Task<IActionResult> Detail(string id, string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var entity = dbEngine.SelectById<TaskUploadCacheEntity>(id);
            return Ok(entity?.ToDto(false));
        });
    }

    [HttpPost("Delete")]
    [ProducesResponseType(typeof(bool), 200)]
    public async Task<IActionResult> Delete([FromBody] StringPayload request, string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            dbEngine.Delete<TaskUploadCacheEntity>(request.Value);
            return Ok(true);
        });
    }

    [HttpPost("Commit")]
    [ProducesResponseType(typeof(bool), 200)]
    [ProducesResponseType(typeof(string), 500)]
    public async Task<IActionResult> Commit([FromBody] List<TaskUploadCacheInfoDto> request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var infoList = request.Select(p => p.ToInfo()).ToList();
            var dbEngine = StudentDb.Get(stu);
            return dbEngine.Executor.Transaction(tran =>
            {
                var entities = TaskService.CheckUploadCache(dbEngine, tran, infoList);
                if (entities == null || entities.Count < 1)
                {
                    return StatusCode(StatusCodes.Status500InternalServerError, "存在未识别的数据");
                }
                TaskService.CommitUploadCache(dbEngine, tran, entities);
                return Ok(true);
            });
        });
    }
}