using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi.Controller.Base;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Model;
using Qz.Infra.Database.Params;
using Qz.Infra.GrpcBase.Client;
using Qz.Infra.WebApi.Controller.Base;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Common;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study.QuestionBank;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using Ruoyu.Infrastructure.Study.Database.Tables.Question;
using ImageService = Qz.GrpcImage.Contract.Protos.ImageService.ImageServiceClient;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
public class LibraryController(IGrpcClientFactory grpcFactory) : ControllerBase
{
    private readonly ImageService _imageService
        = grpcFactory.Get<ImageService>(ServiceEnv.GrpcNames.Image);

    [HttpPost("Commit")]
    [Authorize(Roles = RuoyuRoles.Assistants)]
    public async Task<ActionResult<QuestionDto>> Commit([FromBody] AddQuestionDto request, [FromQuery] int grade, [FromQuery] int subject)
    {
        if (grade < 1 
            || subject < 1 
            || request == null 
            || string.IsNullOrEmpty(request.Picture) && string.IsNullOrEmpty(request.Content))
        {
            return BadRequest();
        }

        return await this.RunTypeAsync(this.WithMyUserId(userId =>
        {
            var entity = new QuestionService(subject, grade).Add(userId, request.ToEntity());
            return entity.ToDto(image => ThumbnailImage.Compress2M1280(image, _imageService));
        }));
    }

    [HttpPost("Query")]
    [Authorize(Roles = RuoyuRoles.Assistants)]
    public async Task<ActionResult<PageResult<QuestionDto>>> Query([FromBody] QueryQuestionDto request, [FromQuery] int grade, [FromQuery] int subject)
    {
        if (grade < 1 
            || subject < 1 
            || request == null 
            || request.PageNumber < 1 
            || request.PageSize < 1 || request.PageSize > 30)
        {
            return BadRequest();
        }

        return await this.RunTypeAsync(() =>
        {
            var orderBy = new OrderByCondition(QuestionTable.CreatedAt, true);
            var pageParam = new PageParam
            {
                PageSize = request.PageSize,
                PageNumber = request.PageNumber,
            };
            var dbEngine = QuestionLibraryDb.GetQuestionDb(subject, grade);
            var result = dbEngine.PageSelect<QuestionEntity>(null, orderBy, pageParam, out var totalPages, out var totalCount);
            return new PageResult<QuestionDto>
            {
                Items = result.Select(p => p.ToDto(image => ThumbnailImage.Compress05M360(image, _imageService))).ToList(),
                PageNumber = request.PageNumber,
                TotalPage = totalPages,
                TotalCount = totalCount
            };
        });
    }

    [HttpGet]
    [Authorize(Roles = RuoyuRoles.AllUser)]
    public async Task<ActionResult<QuestionDto>> Get([FromQuery] int grade, [FromQuery] int subject, [FromQuery] string id)
    {
        if(grade < 1 || subject < 1 || string.IsNullOrEmpty(id))
        {
            return BadRequest();
        }

        return await this.RunTypeAsync(() =>
        {
            var dbEngine = QuestionLibraryDb.GetQuestionDb(subject, grade);
            return dbEngine.SelectById<QuestionEntity>(id).ToDto(image => ThumbnailImage.Compress2M1280(image, _imageService));
        });
    }
}