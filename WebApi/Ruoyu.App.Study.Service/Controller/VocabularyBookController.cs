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
[Authorize(Roles = RuoyuRoles.Assistants)]
public class VocabularyBookController : ControllerBase
{
    [HttpPost("Add")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add([FromBody] VocabularyBookDto request)
    {
        if (request == null || string.IsNullOrEmpty(request.BookName))
            return BadRequest("Invalid book data");

        return await this.RunAsync(() =>
        {
            var success = VocabularyBookService.Add(request.ToEntity(), out var isDuplicate);
            if (isDuplicate)
                return Conflict("Book name already exists");

            return success ? Ok(true) : StatusCode(500, "Failed to add book");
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
            var success = VocabularyBookService.Delete(request.Value);
            if (!success)
                return Conflict("Book contains entries and cannot be deleted");

            return Ok(true);
        });
    }

    [HttpPost("Update")]
    public async Task<ActionResult<bool>> Update([FromBody] VocabularyBookDto request)
    {
        if (request == null || string.IsNullOrEmpty(request.Id))
            return BadRequest("Invalid book data");

        return await this.RunAsync(() => VocabularyBookService.Update(request.ToEntity()));
    }

    [HttpGet("Get")]
    public async Task<ActionResult<VocabularyBookDto>> Get([FromQuery] string id)
    {
        if (string.IsNullOrEmpty(id))
            return BadRequest("Invalid ID");

        return await this.RunTypeAsync(() => VocabularyBookService.Get(id).ToDto());
    }

    [HttpGet("Search")]
    public async Task<ActionResult<PageResult<VocabularyBookDto>>> Search(
        [FromQuery] string keyword,
        [FromQuery] int page = 1,
        [FromQuery] int size = 20)
    {
        if (string.IsNullOrEmpty(keyword))
            return BadRequest("Keyword required");

        return await this.RunTypeAsync(() =>
        {
            var result = VocabularyBookService.Search(
                keyword,
                out var totalPages,
                out var totalCount,
                page,
                size
            );

            return new PageResult<VocabularyBookDto>
            {
                Items = result.Select(p => p.ToDto()).ToList(),
                TotalPage = totalPages,
                TotalCount = totalCount
            };
        });
    }

    [HttpGet("Categories")]
    public async Task<ActionResult<Dictionary<short, string>>> GetCategories()
    {
        return await this.RunTypeAsync(() =>
        {
            return new Dictionary<short, string>
            {
                {(short)BookCategory.PrimarySchool, "小学英语"},
                {(short)BookCategory.JuniorHigh, "初中英语"},
                {(short)BookCategory.SeniorHigh, "高中英语"},
                {(short)BookCategory.CET4, "大学四级"},
                {(short)BookCategory.CET6, "大学六级"},
                {(short)BookCategory.Professional, "专业英语"},
                {(short)BookCategory.Postgraduate, "研究生英语"},
                {(short)BookCategory.BusinessEnglish, "商务英语"},
                {(short)BookCategory.DailyConversation, "日常口语"},
                {(short)BookCategory.TravelEnglish, "旅行英语"},
                {(short)BookCategory.KidsEnglish, "儿童英语"},
            };
        }, false);
    }

    [HttpGet("GetByCategory")]
    public async Task<ActionResult<List<VocabularyBookDto>>> GetByCategory(
        [FromQuery] short category,
        [FromQuery] int? grade = null)
    {
        return await this.RunTypeAsync(() =>
            VocabularyBookService.GetByCategory(category, grade).Select(p => p.ToDto()).ToList());
    }

    [HttpPost("AddWord")]
    public async Task<ActionResult<bool>> AddWord([FromBody] VocabularyBookEntryDto request)
    {
        if (request == null ||
            string.IsNullOrEmpty(request.BookId) ||
            string.IsNullOrEmpty(request.WordId))
            return BadRequest("Invalid entry data");

        return await this.RunAsync(() => VocabularyBookEntryService.Add(
            request.BookId,
            request.WordId,
            request.Order
        ));
    }

    [HttpPost("RemoveWord")]
    public async Task<ActionResult<bool>> RemoveWord([FromBody] VocabularyBookEntryDto request)
    {
        if (request == null ||
            string.IsNullOrEmpty(request.BookId) ||
            string.IsNullOrEmpty(request.WordId))
            return BadRequest("Invalid entry data");

        return await this.RunAsync(() => VocabularyBookEntryService.Remove(
            request.BookId,
            request.WordId
        ));
    }

    [HttpPost("UpdateWordSort")]
    public async Task<ActionResult<bool>> UpdateWordSort([FromBody] VocabularyBookEntryDto request)
    {
        if (request == null ||
            string.IsNullOrEmpty(request.BookId) ||
            string.IsNullOrEmpty(request.WordId))
            return BadRequest("Invalid entry data");

        return await this.RunAsync(() => VocabularyBookEntryService.UpdateOrder(
            request.BookId,
            request.WordId,
            request.Order
        ));
    }

    [HttpGet("GetWords")]
    public async Task<ActionResult<List<VocabularyDto>>> GetWords([FromQuery] string bookId)
    {
        if (string.IsNullOrEmpty(bookId))
            return BadRequest("Invalid book ID");

        return await this.RunTypeAsync(() =>
            VocabularyBookEntryService.GetWords(bookId).Select(p => p.ToDto()).ToList());
    }

    [HttpGet("GetBooks")]
    public async Task<ActionResult<List<VocabularyBookDto>>> GetBooks([FromQuery] string wordId)
    {
        if (string.IsNullOrEmpty(wordId))
            return BadRequest("Invalid word ID");

        return await this.RunTypeAsync(() =>
            VocabularyBookEntryService.GetBooks(wordId).Select(p => p.ToDto()).ToList());
    }
}