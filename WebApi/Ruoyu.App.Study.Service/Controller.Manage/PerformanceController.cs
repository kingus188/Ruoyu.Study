using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.UserDb;
using Qz.Infra.Auth.WebApi;
using Qz.Infra.Database;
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
        return "11111";
        //return this.StrResultCall(() =>
        //{
        //    DbContainer.Get<UserDbEngine>().AddPerformance(request.ToEntity());
        //});
    }

    [HttpGet]
    [Route("Get")]
    public List<PerformanceDto> Get(string stuId)
    {
        return new List<PerformanceDto>();
        //var engine = DbContainer.Get<UserDbEngine>();
        //return engine.GetPerformances(stuId).Select(p => p.ToDto()).ToList();
    }

    //[HttpPost]
    //[Route("Delete")]
    //public string Delete([FromBody] DeletePerformanceDto request)
    //{
    //    return this.StrResultCall(() =>
    //    {
    //        DbContainer.Get<UserDbEngine>().de
    //    });
    //}
}