using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.GrpcBase.Client;
using Qz.Infra.WebApi.Controller.Base;
using Qz.Infra.WebApi.Dto;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Common;
using Ruoyu.App.Study.Service.Controller.Base;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using ImageService = Qz.GrpcImage.Contract.Protos.ImageService.ImageServiceClient;

namespace Ruoyu.App.Study.Service.Controller.StudentTask;

[ApiController]
[Route("Task/Cache")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class TaskCacheController(IGrpcClientFactory grpcFactory) : ControllerBase
{
    private readonly ImageService _imageService
        = grpcFactory.Get<ImageService>(ServiceEnv.GrpcNames.Image);

    [HttpGet]
    [ProducesResponseType(typeof(List<TaskUploadCacheDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var entities = dbEngine.Select<TaskUploadCacheEntity>(null, null);
            return Ok(entities?.Select(p => p.ToDto(image => ThumbnailImage.Compress1M720(image, _imageService))));
        }));
    }

    //[HttpPost("Upload")]
    //[ProducesResponseType(typeof(List<TaskUploadCacheDto>), StatusCodes.Status200OK)]
    //public async Task<IActionResult> Upload([FromBody] StringPayload request, [FromQuery] string stu)
    //{
    //    throw new NotImplementedException();
    //}

    [HttpGet("Detail")]
    [ProducesResponseType(typeof(TaskUploadCacheDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Detail(string id, string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var entity = dbEngine.SelectById<TaskUploadCacheEntity>(id);
            return Ok(entity?.ToDto());
        }));
    }

    [HttpPost("Delete")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> Delete([FromBody] StringPayload request, string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            dbEngine.Delete<TaskUploadCacheEntity>(request.Value);
            return Ok(true);
        }));
    }

    [HttpPost("Commit")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Commit([FromBody] List<TaskUploadCacheInfoDto> request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var infoList = request.Select(p => p.ToInfo()).ToList();
            return dbEngine.Executor.Transaction(tran =>
            {
                var entities = TaskService.CheckUploadCache(dbEngine, tran, infoList);
                if (entities == null || entities.Count < 1)
                {
                    return StatusCode(StatusCodes.Status409Conflict, "存在未识别的数据");
                }
                TaskService.CommitUploadCache(dbEngine, tran, entities);
                return Ok(true);
            });
        }));
    }
}