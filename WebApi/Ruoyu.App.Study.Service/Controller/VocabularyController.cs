using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Database.Model;
using Qz.Infra.WebApi.Controller.Base;
using Qz.Infra.WebApi.Dto;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.Domain.Study;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
//[Authorize(Roles = RuoyuRoles.Assistants)]
public class VocabularyController : ControllerBase
{
    [HttpPost("Add")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add([FromBody] VocabularyDto request)
    {
        if (request == null || string.IsNullOrEmpty(request.Word))
            return BadRequest("Invalid vocabulary data");

        return await this.RunAsync(() =>
        {
            var success = VocabularyService.Add(request.ToEntity(), out var isDuplicate);
            if (isDuplicate)
                return Conflict("Vocabulary already exists");

            return success ? Ok(true) : StatusCode(500, "Failed to add vocabulary");
        });
    }

    [HttpPost("Delete")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete([FromBody] StringPayload request)
    {
        if (request == null || string.IsNullOrEmpty(request.Value))
            return BadRequest("Invalid ID");

        return await this.RunAsync(() =>
        {
            var success = VocabularyService.Delete(request.Value);
            if (!success)
                return Conflict("Vocabulary is referenced in books and cannot be deleted");

            return Ok(true);
        });
    }

    [HttpPost("Update")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update([FromBody] VocabularyDto request)
    {
        if (request == null || string.IsNullOrEmpty(request.Id))
            return BadRequest("Invalid vocabulary data");

        return await this.RunAsync(() =>
        {
            var success = VocabularyService.Update(request.ToEntity());
            if (!success)
                return Conflict("Update failed (duplicate word or no changes)");

            return Ok(true);
        });
    }

    [HttpGet("Get")]
    public async Task<ActionResult<VocabularyDto>> Get([FromQuery] string id)
    {
        if (string.IsNullOrEmpty(id))
            return BadRequest("Invalid ID");

        return await this.RunTypeAsync(() => VocabularyService.Get(id)?.ToDto());
    }

    [HttpGet("Search")]
    public async Task<ActionResult<PageResult<VocabularyDto>>> Search(
        [FromQuery] string keyword,
        [FromQuery] int page = 1,
        [FromQuery] int size = 20)
    {
        if (string.IsNullOrEmpty(keyword))
            return BadRequest("Keyword required");

        return await this.RunTypeAsync(() =>
        {
            var result = VocabularyService.Search(
                keyword,
                out var totalPages,
                out var totalCount,
                page,
                size
            );

            return new PageResult<VocabularyDto>
            {
                Items = result.Select(p => p.ToDto()).ToList(),
                TotalPage = totalPages,
                TotalCount = totalCount
            };
        });
    }
}