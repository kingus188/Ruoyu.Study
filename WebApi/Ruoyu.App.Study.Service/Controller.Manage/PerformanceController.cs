using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi;
using Ruoyu.App.Service.Controller;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Model;
using Ruoyu.Infrastructure.Study.Database.Extension;

namespace Ruoyu.App.Study.Service.Controller.Manage;

[ApiController]
[Route("System/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = DefaultApiRoles.Administrator)]
public class PerformanceController : ControllerBase
{
    [HttpGet]
    [Route("Subject")]
    public static string[] GetSubjectList()
    {
        return Enum.GetNames(typeof(Subject));
    }

    [HttpPost]
    [Route("Add")]
    public string Add([FromBody] AddPerformanceDto request)
    {
        return this.StrResultCall(() =>
        {
            var entity = request.ToEntity();
            entity.Id = PerformanceService.GenerateId();
            ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId)
                .Insert(request.ToEntity());
        });
    }

    [HttpPost]
    [Route("Delete")]
    public string Delete([FromBody] DeletePerformanceDto request)
    {
        return this.StrResultCall(() =>
        {
            ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId)
                .DeletePerformance(request.PerformanceId);
        });
    }

    [HttpPost]
    [Route("Update")]
    public string Update([FromBody] UpdatePerformanceDto request)
    {
        return this.StrResultCall(() =>
        {
            ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId)
                .Update(request.ToEntity());
        });
    }

    [HttpPost]
    [Route("Query")]
    public List<AddPerformanceDto> Query([FromBody] QueryPerformanceDto request)
    {
        var engine = ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId);
        return engine.GetPerformances(request.Begin, request.End).Select(p => p.ToDto()).ToList();
    }
}