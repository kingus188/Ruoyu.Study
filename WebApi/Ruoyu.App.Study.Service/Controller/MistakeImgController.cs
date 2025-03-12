using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.Contract.Dto;
using Qz.Infra.Database.Condition;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System.Net;

namespace Ruoyu.App.Study.Service.Controller;

partial class MistakeController
{
    [HttpPost("Img/TurnLeft")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> TurnLeft([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var imageStr = MistakeService.RotateImage(dbEngine, request.Value, false);
            return string.IsNullOrEmpty(imageStr)
                ? StatusCode((int)HttpStatusCode.NotFound)
                : Ok(imageStr);
        });
    }

    [HttpPost("Img/TurnRight")]
    [ProducesResponseType(typeof(string), 200)]
    public async Task<IActionResult> TurnRight([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var imageStr = MistakeService.RotateImage(dbEngine, request.Value, true);
            return string.IsNullOrEmpty(imageStr)
                ? StatusCode((int)HttpStatusCode.NotFound)
                : Ok(imageStr);
        });
    }

    [HttpPost("Img/Enhance")]
    [ProducesResponseType(typeof(MistakeProcessLogDto), 200)]
    public async Task<IActionResult> Enhance([FromBody] MistakeImgLogDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var log = MistakeService.EnhanceImage(dbEngine, request.MistakeId, request.ProcessLogId);
            return log == null ? StatusCode((int)HttpStatusCode.NotFound) : Ok(log.ToDto(false));
        });
    }

    [HttpPost("Img/Erase")]
    [ProducesResponseType(typeof(MistakeProcessLogDto), 200)]
    public async Task<IActionResult> Erase([FromBody] MistakeImgLogDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var log = MistakeService.EraseHandWrite(dbEngine, request.MistakeId, request.ProcessLogId);
            return log == null ? StatusCode((int)HttpStatusCode.NotFound) : Ok(log.ToDto(false));
        });
    }

    [HttpPost("Img/Upload")]
    [ProducesResponseType(typeof(MistakeProcessLogDto), 200)]
    public async Task<IActionResult> Upload([FromBody] MistakeImgUploadDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var log = MistakeService.UploadImageLog(dbEngine, request.MistakeId, request.ImageData);
            return log == null ? StatusCode((int)HttpStatusCode.NotFound) : Ok(log.ToDto(false));
        });
    }

    [HttpPost("Img/Logs")]
    [ProducesResponseType(typeof(List<MistakeProcessLogDto>), 200)]
    public async Task<IActionResult> ProcessLogs([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var where = new WhereConditions();
            where.Add(MistakeProcessLogTable.MistakeId, request.Value);
            var orderBy = new OrderByCondition(MistakeProcessLogTable.Date);
            var dbEngine = StudentDb.Get(stu);
            var logs = dbEngine.Select<MistakeProcessLogEntity>(where, orderBy)
                .Select(p => p.ToDto(true)).ToList();
            return Ok(logs);
        });
    }

    [HttpPost("Img/Logs/Detail")]
    [ProducesResponseType(typeof(MistakeProcessLogDto), 200)]
    public async Task<IActionResult> ProcessLogDetail([FromBody] StringPayload request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var where = new WhereConditions();
            where.Add(MistakeProcessLogTable.Id, request.Value);
            var dbEngine = StudentDb.Get(stu);
            var log = dbEngine.Select<MistakeProcessLogEntity>(where, null).FirstOrDefault();

            if (log == null)
            {
                return NotFound();
            }

            return Ok(log.ToDto(false));
        });
    }

    [HttpPost("Img/Accept")]
    [ProducesResponseType(typeof(bool), 200)]
    public async Task<IActionResult> Accept([FromBody] MistakeImgLogDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var ret = MistakeService.AcceptImage(dbEngine, request.MistakeId, request.ProcessLogId, QuestionLibraryDb.GetQuestionDb);
            return ret ? Ok(true) : StatusCode((int)HttpStatusCode.NotFound);
        });
    }

    [HttpPost("Img/Decline")]
    [ProducesResponseType(typeof(bool), 200)]
    public async Task<IActionResult> Decline([FromBody] MistakeImgLogDto request, [FromQuery] string stu)
    {
        return await DoIfMyStudent(stu, _ =>
        {
            var dbEngine = StudentDb.Get(stu);
            var ret = MistakeService.DeclineImage(dbEngine, request.MistakeId, request.ProcessLogId);
            return ret ? Ok(true) : StatusCode((int)HttpStatusCode.NotFound);
        });
    }
}