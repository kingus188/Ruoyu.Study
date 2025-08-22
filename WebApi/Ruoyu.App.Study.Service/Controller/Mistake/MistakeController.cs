using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Qz.Infra.GrpcBase.Client;
using Qz.Infra.WebApi.Controller.Base;
using Qz.Infra.WebApi.Dto;
using Ruoyu.App.Service.Controller.Base;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Common;
using Ruoyu.App.Study.Service.Controller.Base;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using ImageService = Qz.GrpcImage.Contract.Protos.ImageService.ImageServiceClient;

namespace Ruoyu.App.Study.Service.Controller.Mistake;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public partial class MistakeController(IGrpcClientFactory grpcFactory) : ControllerBase
{
    private readonly ImageService _imageService
        = grpcFactory.Get<ImageService>(ServiceEnv.GrpcNames.Image);

    [HttpPost("Commit")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Commit([FromBody] AddMistakeDto request, [FromQuery] string stu) 
    {
        if(string.IsNullOrEmpty(request.ImageData)
            || string.IsNullOrWhiteSpace(request.ImageData))
        {
            return BadRequest("无图片信息");
        }

        return await this.RunAsync(this.IfMyStudent(stu, stuEntity =>
        {
            var mistakeEntity = request.ToEntityForAdd(stuEntity);
            var dbEngine = StudentDb.Get(stu);
            try
            {
                MistakeService.Add(dbEngine, mistakeEntity);
            }
            catch(InvalidOperationException)
            {
                return BadRequest("提交了重复图片");
            }
            return Ok(true);
        }));
    }

    [HttpPost("Delete")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var success = MistakeService.Delete(dbEngine, request.Value);
            return success ? Ok(true) : StatusCode(StatusCodes.Status409Conflict, "已归档错题不允许删除");
        }));
    }

    [HttpPost("Update")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update([FromBody] MistakeDto request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var success = MistakeService.Update(dbEngine, request.ToEntityForUpdate());
            return success ? Ok(true) : StatusCode(StatusCodes.Status409Conflict, "已归档错题不允许修改");
        }));
    }

    [HttpPost("Query")]
    [ProducesResponseType(typeof(List<MistakeDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Query([FromBody] QueryMistakeDto request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, () =>
        {
            var dbEngine = StudentDb.GetIfExist(stu);

            if(dbEngine == null)
            {
                return Ok(null);
            }

            var where = new WhereConditions()
                .Add(MistakeTable.Subject, request.SubjectId)
                .Add(MistakeTable.Date, request.Before, WhereOperator.LessThan);
            if(request.Archived)
            {
                where.IsNotNull(MistakeTable.LibId);
            }
            else
            {
                where.IsNull(MistakeTable.LibId);
            }

            var orderBy = new OrderByCondition(MistakeTable.Date, true);
            var pageParam = new PageParam
            {
                PageNumber = 1,
                PageSize = request.TackCount
            };

            var ret = dbEngine.PageSelect<MistakeEntity>(where, orderBy, pageParam, out var _, out var _);
            return Ok(ret.Select(p => p.ToDto(image => ThumbnailImage.Compress05M360(image, _imageService))).ToList());
        }));
    }

    [HttpGet("Detail")]
    [ProducesResponseType(typeof(MistakeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Detail([FromQuery] string mistakeId, [FromQuery] string stu,
        [FromQuery] bool compress = true)
    {
        return await this.RunAsync(this.IfMyStudent(stu, () =>
        {
            var dbEngine = StudentDb.GetIfExist(stu);

            var where = new WhereConditions();
            where.Add(MistakeTable.Id, mistakeId);
            var mistake = dbEngine?.Select<MistakeEntity>(where, null)?.FirstOrDefault();

            var mistakeDto = mistake?.ToDto(compress 
                ? image => ThumbnailImage.Compress2M1280(image, _imageService) 
                : image => image);
            return mistakeDto == null ? NotFound() : Ok(mistakeDto);
        }));
    }
}