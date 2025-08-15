using Google.Protobuf.WellKnownTypes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Database.Model;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using VocabularyBookGrpc = Ruoyu.Study.Vocabulary.Contract.Protos.VocabularyBookGrpcService.VocabularyBookGrpcServiceClient;

namespace Ruoyu.App.Study.Service.Controller.Vocabulary;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = App.Service.Roles.RuoyuRoles.AllUser)]
public class VocabularyBookController(IGrpcClientFactory grpcFactory) : ControllerBase
{
    private readonly VocabularyBookGrpc _client = grpcFactory.Get<VocabularyBookGrpc>(ServiceEnv.GrpcNames.Vocabulary);

    #region 基础增改查

    [HttpPost("Add")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = App.Service.Roles.RuoyuRoles.Assistants)]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add([FromBody] VocabularyBookDto request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.BookName))
            return BadRequest("Invalid book data");

        var response = await _client.AddAsync(request);
        if (response == null)
            return StatusCode(StatusCodes.Status500InternalServerError);

        return response.Success
            ? Ok(true)
            : StatusCode(StatusCodes.Status409Conflict, response.ErrorMessage);
    }

    [HttpPost("Update")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = App.Service.Roles.RuoyuRoles.Assistants)]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update([FromBody] VocabularyBookDto request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Id))
            return BadRequest("Invalid book data");

        var response = await _client.UpdateAsync(request);
        return response.Success ? Ok(true) : BadRequest(response.ErrorMessage);
    }

    [HttpGet("Get")]
    [ProducesResponseType(typeof(VocabularyBookDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return BadRequest("Invalid ID");

        var response = await _client.GetAsync(new IdRequest { Id = id });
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

        var response = await _client.SearchAsync(new SearchBookRequest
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

        var response = await _client.GetByCategoryAsync(request);
        return Ok(response.Books.ToList());
    }

    [HttpGet("All")]
    [ProducesResponseType(typeof(List<VocabularyBookDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> All()
    {
        var response = await _client.GetAllAsync(new Empty());
        return Ok(response.Books.ToList());
    }

    #endregion

    #region 字典接口

    [HttpGet("AllCategories")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AllCategories() =>
        Ok((await _client.GetAllCategoriesAsync(new Empty())).Items.ToList());

    [HttpGet("AllEducationLevels")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AllEducationLevels() =>
        Ok((await _client.GetAllEducationLevelsAsync(new Empty())).Items.ToList());

    [HttpGet("AllGrades")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AllGrades() =>
        Ok((await _client.GetAllGradesAsync(new Empty())).Items.ToList());

    [HttpGet("GradesByEducationLevel")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GradesByEducationLevel([FromQuery] string educationLevel) =>
        Ok((await _client.GetGradesByEducationLevelAsync(new StringRequest { Value = educationLevel })).Items.ToList());

    #endregion

    [HttpGet("{bookId}/Words")]
    public async Task<IActionResult> GetWords(string bookId)
        => Ok(await _client.GetBookWordsAsync(new IdRequest { Id = bookId }));
}