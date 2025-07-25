using Google.Protobuf.WellKnownTypes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Database.Model;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.App.Study.Service.Controller.Vocabulary;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = Ruoyu.App.Service.Roles.RuoyuRoles.Assistants)]
public class VocabularyBookController(IGrpcClientFactory grpcFactory) : ControllerBase
{
    private readonly VocabularyBookGrpcService.VocabularyBookGrpcServiceClient _bookClient
        = grpcFactory.Get<VocabularyBookGrpcService.VocabularyBookGrpcServiceClient>(VocabularyController.GrpcServiceName);
    private readonly VocabularyBookEntryGrpcService.VocabularyBookEntryGrpcServiceClient _entryClient
        = grpcFactory.Get<VocabularyBookEntryGrpcService.VocabularyBookEntryGrpcServiceClient>(VocabularyController.GrpcServiceName);

    #region 基础增改查

    [HttpPost("Add")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add([FromBody] VocabularyBookDto request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.BookName))
            return BadRequest("Invalid book data");

        var response = await _bookClient.AddAsync(request);
        if (response == null)
            return StatusCode(StatusCodes.Status500InternalServerError);

        return response.Success
            ? Ok(true)
            : StatusCode(StatusCodes.Status409Conflict, response.ErrorMessage);
    }

    [HttpPost("Update")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update([FromBody] VocabularyBookDto request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Id))
            return BadRequest("Invalid book data");

        var response = await _bookClient.UpdateAsync(request);
        return response.Success ? Ok(true) : BadRequest(response.ErrorMessage);
    }

    [HttpGet("Get")]
    [ProducesResponseType(typeof(VocabularyBookDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return BadRequest("Invalid ID");

        var response = await _bookClient.GetAsync(new IdRequest { Id = id });
        return response != null ? Ok(response) : NotFound();
    }

    #endregion

    #region 搜索与筛选

    [HttpGet("Search")]
    [ProducesResponseType(typeof(PageResult<VocabularyBookDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(
        [FromQuery] string keyword,
        [FromQuery] int page = 1,
        [FromQuery] int size = 20)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return BadRequest("Keyword required");

        var response = await _bookClient.SearchAsync(new SearchBookRequest
        {
            Keyword = keyword,
            Page = page,
            Size = size
        });

        return Ok(new PageResult<VocabularyBookDto>
        {
            Items = response.Items.ToList(),
            TotalPage = response.TotalPage,
            TotalCount = response.TotalCount
        });
    }

    [HttpGet("ByCategory")]
    [ProducesResponseType(typeof(List<VocabularyBookDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ByCategory(
        [FromQuery] string category,
        [FromQuery] string grade = null)
    {
        if (string.IsNullOrWhiteSpace(category))
            return BadRequest("category required");

        var request = new GetByCategoryRequest { Category = category };
        if (!string.IsNullOrWhiteSpace(grade))
            request.Grade = grade;

        var response = await _bookClient.GetByCategoryAsync(request);
        return Ok(response.Books.ToList());
    }

    [HttpGet("All")]
    [ProducesResponseType(typeof(List<VocabularyBookDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> All()
    {
        var response = await _bookClient.GetAllAsync(new Empty());
        return Ok(response.Books.ToList());
    }

    #endregion

    #region 字典接口

    [HttpGet("AllCategories")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AllCategories() =>
        Ok((await _bookClient.GetAllCategoriesAsync(new Empty())).Items.ToList());

    [HttpGet("AllEducationLevels")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AllEducationLevels() =>
        Ok((await _bookClient.GetAllEducationLevelsAsync(new Empty())).Items.ToList());

    [HttpGet("AllGrades")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AllGrades() =>
        Ok((await _bookClient.GetAllGradesAsync(new Empty())).Items.ToList());

    [HttpGet("GradesByEducationLevel")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GradesByEducationLevel([FromQuery] string educationLevel) =>
        Ok((await _bookClient.GetGradesByEducationLevelAsync(new StringRequest { Value = educationLevel })).Items.ToList());

    #endregion

    #region 单词条目管理

    [HttpPost("AddWord")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> AddWord([FromBody] BookEntryDto request)
    {
        if (string.IsNullOrWhiteSpace(request.BookId) || string.IsNullOrWhiteSpace(request.WordId))
            return BadRequest("Invalid entry data");

        var response = await _entryClient.AddWordAsync(request);
        return response.Success ? Ok(true) : Conflict(response.ErrorMessage);
    }

    [HttpPost("RemoveWord")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> RemoveWord([FromBody] BookEntryDto request)
    {
        if (string.IsNullOrWhiteSpace(request.BookId) || string.IsNullOrWhiteSpace(request.WordId))
            return BadRequest("Invalid entry data");

        var response = await _entryClient.RemoveWordAsync(request);
        return response.Success ? Ok(true) : Conflict(response.ErrorMessage);
    }

    [HttpPost("UpdateWordSort")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateWordSort([FromBody] BookEntryDto request)
    {
        if (string.IsNullOrWhiteSpace(request.BookId) || string.IsNullOrWhiteSpace(request.WordId))
            return BadRequest("Invalid entry data");

        var response = await _entryClient.UpdateWordSortAsync(request);
        return response.Success ? Ok(true) : Conflict(response.ErrorMessage);
    }

    [HttpGet("{bookId}/Words")]
    [ProducesResponseType(typeof(List<VocabularyDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWords(string bookId)
    {
        var response = await _entryClient.GetWordsAsync(new IdRequest { Id = bookId });
        return Ok(response.Words.ToList());
    }

    [HttpGet("{wordId}/Books")]
    [ProducesResponseType(typeof(List<VocabularyBookDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBooks(string wordId)
    {
        var response = await _entryClient.GetBooksAsync(new IdRequest { Id = wordId });
        return Ok(response.Books.ToList());
    }

    #endregion
}