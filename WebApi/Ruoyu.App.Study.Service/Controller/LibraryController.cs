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
public class LibraryController : ControllerBase
{
    //[HttpPost("Commit")]
    //[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Assistants)]
    //public async Task<IActionResult> Commit([FromBody] AddQuestionDto request, [FromQuery] int grade, [FromQuery] int subject)
    //{
    //    if (grade < 1 || subject < 1)
    //    {
    //        return BadRequest();
    //    }

    //    return await this.RunBoolAsync(() =>
    //    {
    //        var dbEngine = QuestionLibraryDb.GetQuestionDb(subject, grade);
    //    });
    //}

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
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