using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.Contract.Dto;
using Qz.Infra.Database.Condition;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Controller;

partial class MistakeController
{
    [HttpPost("Img/TurnLeft")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> TurnLeft([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await MyStudentDbAsync(stu, dbEngine =>
        {
            var image = MistakeService.RotateImage(dbEngine, request.Value, false);
            return image == null
                ? StatusCode(StatusCodes.Status404NotFound, "Not found")
                : Ok(ImageTool.ToBase64(ThumbnailImage.Compress2M1280(image)));
        });
    }

    [HttpPost("Img/TurnRight")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public async Task<IActionResult> TurnRight([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await MyStudentDbAsync(stu, dbEngine =>
        {
            var image = MistakeService.RotateImage(dbEngine, request.Value, true);
            return image == null
                ? StatusCode(StatusCodes.Status404NotFound)
                : Ok(ImageTool.ToBase64(ThumbnailImage.Compress2M1280(image)));
        });
    }

    [HttpPost("Img/Enhance")]
    [ProducesResponseType(typeof(MistakeProcessLogDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Enhance([FromBody] MistakeImgLogDto request, [FromQuery] string stu)
    {
        return await MyStudentDbAsync(stu, dbEngine =>
        {
            var log = MistakeService.EnhanceImage(dbEngine, request.MistakeId, request.ProcessLogId);
            return log == null ? StatusCode(StatusCodes.Status404NotFound) : Ok(log.ToDto());
        });
    }

    [HttpPost("Img/Erase")]
    [ProducesResponseType(typeof(MistakeProcessLogDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Erase([FromBody] MistakeImgLogDto request, [FromQuery] string stu)
    {
        return await MyStudentDbAsync(stu, dbEngine =>
        {
            var log = MistakeService.EraseHandWrite(dbEngine, request.MistakeId, request.ProcessLogId);
            return log == null ? StatusCode(StatusCodes.Status404NotFound) : Ok(log.ToDto());
        });
    }

    [HttpPost("Img/Upload")]
    [ProducesResponseType(typeof(MistakeProcessLogDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Upload([FromBody] MistakeImgUploadDto request, [FromQuery] string stu)
    {
        return await MyStudentDbAsync(stu, dbEngine =>
        {
            var log = MistakeService.UploadImageLog(dbEngine, request.MistakeId, request.ImageData);
            return log == null ? StatusCode(StatusCodes.Status404NotFound) : Ok(log.ToDto());
        });
    }

    [HttpPost("Img/Logs")]
    [ProducesResponseType(typeof(List<MistakeProcessLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ProcessLogs([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await MyStudentDbAsync(stu, dbEngine =>
        {
            var where = new WhereConditions();
            where.Add(MistakeProcessLogTable.MistakeId, request.Value);
            var orderBy = new OrderByCondition(MistakeProcessLogTable.Date);
            var logs = dbEngine.Select<MistakeProcessLogEntity>(where, orderBy)
                .Select(p => p.ToListDto()).ToList();
            return Ok(logs);
        });
    }

    [HttpPost("Img/Logs/Detail")]
    [ProducesResponseType(typeof(MistakeProcessLogDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ProcessLogDetail([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await MyStudentDbAsync(stu, dbEngine =>
        {   
            var where = new WhereConditions();
            where.Add(MistakeProcessLogTable.Id, request.Value);
            var log = dbEngine.Select<MistakeProcessLogEntity>(where, null).FirstOrDefault();

            if (log == null)
            {
                return NotFound();
            }

            return Ok(log.ToDto());
        });
    }

    [HttpPost("Img/Accept")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> Accept([FromBody] MistakeImgLogDto request, [FromQuery] string stu)
    {
        return await UserStudentDbAsync(stu, (userId, dbEngine) =>
        {
            var ret = MistakeService.AcceptImage(dbEngine, userId, stu, request.MistakeId, request.ProcessLogId);
            return ret ? Ok(true) : StatusCode(StatusCodes.Status404NotFound);
        });
    }

    [HttpPost("Img/Decline")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> Decline([FromBody] MistakeImgLogDto request, [FromQuery] string stu)
    {
        return await MyStudentDbAsync(stu, dbEngine =>
        {
            var ret = MistakeService.DeclineImage(dbEngine, request.MistakeId, request.ProcessLogId);
            return ret ? Ok(true) : StatusCode(StatusCodes.Status404NotFound);
        });
    }
}