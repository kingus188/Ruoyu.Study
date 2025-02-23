using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.Contract.Dto;
using Ruoyu.App.Service.Controller;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Assistants)]
public class KnowledgeController : SelfStudentControllerBase
{
    /// <summary>
    /// 检查知识点是否已经存在
    /// </summary>
    /// <param name="request"></param>
    /// <returns></returns>
    /// <exception cref="NotImplementedException"></exception>
    public async Task<IActionResult> Exist([FromBody] StringPayload request)
    {
        throw new NotImplementedException();
    }

    public async Task<IActionResult> Add([FromBody] AddKnowledgeDto request)
    {
        // 禁止添加重名知识点
        throw new NotImplementedException();
    }

    public async Task<IActionResult> Update([FromBody] KnowledgeDto request)
    {
        // 已关联错题的知识点，不能修改
        throw new NotImplementedException();
    }

    public async Task<IActionResult> Delete([FromBody] StringPayload request)
    {
        // 已关联错题的知识点，不能删除
        throw new NotImplementedException();
    }

    public async Task<IActionResult> Parent([FromBody] StringPayload request)
    {
        throw new NotImplementedException();
    }

    public async Task<IActionResult> Children([FromBody] StringPayload request)
    {
        throw new NotImplementedException();
    }
}