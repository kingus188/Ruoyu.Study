using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi.Controller.Base;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class LibraryController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<QuestionDto>> Get([FromQuery] int grade, [FromQuery] int subject, [FromQuery] string id)
    {
        if(grade < 1 || subject < 1 || string.IsNullOrEmpty(id))
        {
            return BadRequest();
        }

        return await this.RunTypeAsync(() =>
        {
            var dbEngine = QuestionLibraryDb.GetQuestionDb(subject, grade);
            return dbEngine.SelectById<QuestionEntity>(id).ToDto();
        });
    }
}