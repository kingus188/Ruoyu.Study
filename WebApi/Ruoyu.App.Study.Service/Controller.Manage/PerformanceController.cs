using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi;
using Ruoyu.App.Service.Controller;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.Infrastructure.Study.Database.Extension;

namespace Ruoyu.App.Study.Service.Controller.Manage;

[ApiController]
[Route("System/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = DefaultApiRoles.Administrator)]
public class PerformanceController : ControllerBase
{
    [HttpPost]
    [Route("Add")]
    public string Add([FromBody] PerformanceDto request)
    {
        return this.StrResultCall(() =>
        {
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
                .DeletePerformance(request.Date, request.QuestionId);
        });
    }

    [HttpPost]
    [Route("Update")]
    public string Update([FromBody] PerformanceDto request)
    {
        return this.StrResultCall(() =>
        {
            ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId)
                .Update(request.ToEntity());
        });
    }

    [HttpPost]
    [Route("Query")]
    public List<PerformanceDto> Query([FromBody] QueryPerformanceDto request)
    {
        var engine = ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId);
        return engine.GetPerformances(request.Begin, request.End).Select(p => p.ToDto()).ToList();
    }
}