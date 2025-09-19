using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.TokenBearer.ClaimExt;
using Qz.Infra.Auth.WebApi.Controller.Base;
using Qz.Infra.Database;
using Qz.Infra.Database.Model;
using Qz.Infra.WebApi.Controller.Base;
using Qz.Infra.WebApi.Dto;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.Domain.Study.QuestionBank;
using System.Net;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Teachers)]
public class KnowledgeController : ControllerBase
{
    [HttpPost("Add")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Assistants)]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add([FromBody] AddKnowledgeDto request)
    {
        if (request == null || string.IsNullOrEmpty(request.Name))
        {
            return BadRequest();
        }

        return await this.RunAsync(this.WithMyUserId(userId =>
        {
            var success = KnowledgeService.Add(request.ToEntity(), userId, out var isDuplicate);
            if (isDuplicate)
            {
                return StatusCode(StatusCodes.Status409Conflict, "知识点已存在");
            }
            if (!success)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, "添加失败");
            }
            return Ok(true);
        }));
    }

    [HttpPost("Delete")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Assistants)]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete([FromBody] StringPayload request)
    {
        if (request == null
            || string.IsNullOrEmpty(request.Value)
            || !Guid.TryParse(request.Value, out var guid)
            || guid == Guid.Empty)
        {
            return BadRequest();
        }

        return await this.RunAsync(() =>
        {
            var success = KnowledgeService.Delete(request.Value, out var isReferenced);
            if (isReferenced)
            {
                return Conflict("已关联知识点不允许删除");
            }
            if (!success)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, "删除失败");
            }
            return Ok(true);
        });
    }

    [HttpPost("Update")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.Assistants)]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update([FromBody] KnowledgeDto request)
    {
        if (request == null
            || string.IsNullOrEmpty(request.Id)
            || !Guid.TryParse(request.Id, out var guid)
            || guid == Guid.Empty)
        {
            return BadRequest();
        }

        var userId = User.GetUserId();
        return await this.RunAsync(() =>
        {
            var success = KnowledgeService.Update(request.ToEntity(), userId, out var isReferenced);
            if (isReferenced)
            {
                return Conflict("已关联知识点不允许修改");
            }
            if (!success)
            {
                return StatusCode((int)HttpStatusCode.InternalServerError, "修改失败");
            }
            return Ok(true);
        });
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<KnowledgeDto>> GetById(string id)
    {
        if (string.IsNullOrEmpty(id)
            || !Guid.TryParse(id, out var guid)
            || guid == Guid.Empty)
        {
            return BadRequest();
        }

        return await this.RunTypeAsync(() =>
        {
            var entity = KnowledgeService.Get(DbContainer.Get(), id);
            return entity.ToDto();
        });
    }

    [HttpGet]
    public async Task<ActionResult<List<KnowledgeDto>>> GetByNameLike([FromQuery] string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return BadRequest();
        }

        return await this.RunTypeAsync(() =>
        {
            var entities = KnowledgeService.GetLike(name);
            return entities.Select(p => p.ToDto()).ToList();
        });
    }

    [HttpGet("Sub/{id}")]
    public async Task<ActionResult<List<KnowledgeDto>>> Children(string id)
    {
        if (string.IsNullOrEmpty(id)
            || !Guid.TryParse(id, out var guid)
            || guid == Guid.Empty)
        {
            return BadRequest();
        }

        return await this.RunTypeAsync(() =>
        {
            var entities = KnowledgeService.GetChildren(id);
            return entities.Select(p => p.ToDto()).ToList();
        });
    }

    [HttpGet("All")]
    public async Task<ActionResult<PageResult<KnowledgeDto>>> All(int pageNum, int pageSize)
    {
        if(pageNum < 1 || pageSize < 10)
        {
            return BadRequest();
        }

        return await this.RunTypeAsync(() =>
        {
            var entities = KnowledgeService.GetAll(pageNum, pageSize, out var totalPages, out var totalCount);
            return new PageResult<KnowledgeDto>
            {
                Items = entities.Select(p => p.ToDto()).ToList(),
                PageNumber = pageNum,
                TotalPage = totalPages,
                TotalCount = totalCount
            };
        });
    }

    [HttpGet("Filter")]
    public async Task<ActionResult<PageResult<KnowledgeDto>>> GetByGradeAndSubject(
        [FromQuery] string grade, 
        [FromQuery] string subject, 
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10)
    {
        if (!int.TryParse(grade, out var gradeId) || !int.TryParse(subject, out var subjectId))
        {
            return BadRequest("Grade and subject must be valid integers");
        }
        
        var validationResult = ValidationHelper.ValidateGradeAndSubject(gradeId, subjectId);
        if (validationResult != null) return validationResult;

        if (pageNum < 1 || pageSize < 1)
        {
            return BadRequest("Page number and size must be greater than 0");
        }

        return await this.RunTypeAsync(() =>
        {
            var entities = KnowledgeService.GetByGradeAndSubject(grade, subject, pageNum, pageSize, out var totalPages, out var totalCount);
            return new PageResult<KnowledgeDto>
            {
                Items = entities.Select(p => p.ToDto()).ToList(),
                PageNumber = pageNum,
                TotalPage = totalPages,
                TotalCount = totalCount
            };
        });
    }
}