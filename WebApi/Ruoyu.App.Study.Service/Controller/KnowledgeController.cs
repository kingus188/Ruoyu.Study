using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.Contract.Dto;
using Qz.Infra.Database;
using Ruoyu.App.Service.Controller;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Assistants)]
public class KnowledgeController : SelfStudentControllerBase
{
    //public async Task<IActionResult> Add([FromBody] AddKnowledgeDto request)
    //{
    //    // 禁止添加重名知识点
    //    throw new NotImplementedException();
    //}

    //public async Task<IActionResult> Update([FromBody] KnowledgeDto request)
    //{
    //    // 已关联错题的知识点，不能修改
    //    throw new NotImplementedException();
    //}

    //public async Task<IActionResult> Delete([FromBody] StringPayload request)
    //{
    //    // 已关联错题的知识点，不能删除
    //    throw new NotImplementedException();
    //}

    [HttpGet("{id}")]
    public async Task<ActionResult<KnowledgeDto>> GetById(string id)
    {
        return await Task.Run(() => Ok(DbContainer.Get().Select<KnowledgeEntity>(id)));
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<KnowledgeDto>>> GetByNameLike([FromQuery] string name)
    {
        return await Task.Run(() => Ok(KnowledgeService.GetLike(name)));
    }

    [HttpGet("Sub/{id}")]
    public async Task<IActionResult> Children([FromBody] StringPayload request)
    {
        throw new NotImplementedException();
    }
}