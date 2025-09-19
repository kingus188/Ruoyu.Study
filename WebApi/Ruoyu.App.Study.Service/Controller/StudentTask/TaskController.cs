using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Model;
using Qz.Infra.GrpcBase.Client;
using Qz.Infra.WebApi.Controller.Base;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Common;
using Ruoyu.App.Study.Service.Controller.Base;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Tools;
using ImageService = Qz.GrpcImage.Contract.Protos.ImageService.ImageServiceClient;
using QrCodeService = Ruoyu.QrGenerator.Contract.Protos.QrService.QrServiceClient;

namespace Ruoyu.App.Study.Service.Controller.StudentTask;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class TaskController(IGrpcClientFactory grpcFactory) : ControllerBase
{
    private readonly QrCodeService _qrService
        = grpcFactory.Get<QrCodeService>(ServiceEnv.GrpcNames.QrCodeGenerator);

    private readonly ImageService _imageService
        = grpcFactory.Get<ImageService>(ServiceEnv.GrpcNames.Image);

    [HttpPost("New")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> New([FromBody] NewTaskDto request, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, (_, stuEntity, studentDbEngine) =>
        {
            var subject = request.Subject;
            var grade = stuEntity.Grade;

            var validationResult = ValidationHelper.ValidateGradeAndSubject(grade, subject);
            if (validationResult != null) return validationResult;

            var taskInfo = request.Questions.Select(p => new KeyValuePair<string, string>(p, null)).ToList();

            var taskId = TaskService.New(studentDbEngine,
                taskInfo, subject, grade);
            return Ok(taskId);
        }));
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
            var items = dbEngine.Select<TaskItemEntity>(where, null);
            return Ok(items.Select(p => p.ToDto(image => ThumbnailImage.Compress1M720(image, _imageService))).ToList());
        }));
    }

    [HttpGet("Print")]
    [ProducesResponseType(typeof(PageResult<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPrintDetail([FromQuery] string id, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            return dbEngine.Executor.Transaction(tran =>
            {
                var data = TaskService.GetPrintImage(_qrService, _imageService, 
                    dbEngine, tran,
                    QuestionLibraryDb.GetQuestionDb, id);

                return Ok(data);
            });
        }));
    }

    [HttpGet("Print/Mistake")]
    [ProducesResponseType(typeof(string[]), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMistakePrintDetail([FromQuery] string id, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, dbEngine =>
        {
            var data = TaskService.GetPrintImage(dbEngine, id);
            var images = data.Select(image => ThumbnailImage.Compress1M720(image, _imageService));
            return Ok(images.Select(ImageTool.ToBase64).ToArray());
        }));
    }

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
}