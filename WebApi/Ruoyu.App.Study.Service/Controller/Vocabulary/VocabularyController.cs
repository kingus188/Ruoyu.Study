using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Database.Model;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.App.Study.Service.Controller.Vocabulary;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = App.Service.Roles.RuoyuRoles.AllUser)]
public class VocabularyController(IGrpcClientFactory grpcFactory) : ControllerBase
{
    internal const string GrpcServiceName = "vocabulary";
    private readonly VocabularyGrpcService.VocabularyGrpcServiceClient _client
        = grpcFactory.Get<VocabularyGrpcService.VocabularyGrpcServiceClient>(GrpcServiceName);

    /// <summary>获取单个词汇</summary>
    [HttpGet("Detail")]
    [ProducesResponseType(typeof(PageResult<VocabularyDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromQuery] string wordId,
        [FromQuery] string bookId)
    {
        if (string.IsNullOrWhiteSpace(wordId) || string.IsNullOrWhiteSpace(bookId))
            return BadRequest("wordId and bookId are required");

        try
        {
            var dto = await _client.GetAsync(new GetDetailRequest { WordId = wordId, BookId = bookId });
            return Ok(dto);
        }
        catch (RpcException ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, ex.Status.Detail);
        }
    }

    /// <summary>关键词分页搜索</summary>
    [HttpGet("Search")]
    [ProducesResponseType(typeof(PageResult<VocabularyDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(
        [FromQuery] string keyword,
        [FromQuery] int page = 1,
        [FromQuery] int size = 20)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return BadRequest("Keyword is required");

        try
        {
            var res = await _client.SearchAsync(new SearchRequest
            {
                Keyword = keyword,
                Page = page,
                Size = size
            });

            return Ok(new PageResult<VocabularyDto>
            {
                Items = res.Items.ToList(),
                TotalPage = res.TotalPage,
                TotalCount = res.TotalCount
            });
        }
        catch (RpcException ex)
        {
            return BadRequest(ex.Status.Detail);
        }
    }

    [HttpPost("AddOrUpdate")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = App.Service.Roles.RuoyuRoles.Assistants)]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    public async Task<IActionResult> AddOrUpdate([FromBody] AddOrUpdateRequest request)
    {
        if (request.Word == null || request.Meaning == null)
            return BadRequest("Word and Meaning are required");

        try
        {
            var response = await _client.AddOrUpdateAsync(request);
            return response.Success ? Ok(true) : Conflict(response.ErrorMessage);
        }
        catch (RpcException ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, ex.Status.Detail);
        }
    }
}