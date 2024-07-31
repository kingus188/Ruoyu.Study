using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi;
using Qz.Infra.Auth.WebApi.Controller.Base;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Extension;
using Ruoyu.Infrastructure.Study.Model;

namespace Ruoyu.App.Study.Service.Controller.Manage;

[ApiController]
[Route("System/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = DefaultApiRoles.Administrator)]
public class PerformanceController : ControllerBase
{
    [HttpGet]
    [Route("Subject")]
    public string[] GetSubjectList()
    {
        return Enum.GetNames(typeof(EnumSubject));
    }

    [HttpPost]
    [Route("Add")]
    public string Add([FromBody] AddPerformanceDto request)
    {
        return this.StringResponse(() =>
        {
            var entity = request.ToEntity();
            entity.Id = PerformanceService.GenerateId();
            ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId)
                .Insert(entity);
        });
    }

    [HttpPost]
    [Route("Delete")]
    public string Delete([FromBody] DeletePerformanceDto request)
    {
        return this.StringResponse(() =>
        {
            ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId)
                .DeletePerformance(request.PerformanceId);
        });
    }

    [HttpPost]
    [Route("Update")]
    public string Update([FromBody] UpdatePerformanceDto request)
    {
        return this.StringResponse(() =>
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
        return engine.GetPerformances(request.Begin, request.End, (EnumSubject)request.Subject)
            .Select(p => p.ToDto()).ToList();
    }
}