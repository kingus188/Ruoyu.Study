using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Database.Model;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.App.Study.Service.Controller.Vocabulary
{
    [ApiController]
    [Route("[controller]")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = Ruoyu.App.Service.Roles.RuoyuRoles.Assistants)]
    public class VocabularyController(IGrpcClientFactory grpcFactory) : ControllerBase
    {
        internal const string GrpcServiceName = "vocabulary";
        private readonly VocabularyGrpcService.VocabularyGrpcServiceClient _client
            = grpcFactory.Get<VocabularyGrpcService.VocabularyGrpcServiceClient>(GrpcServiceName);

        #region 基础操作

        /// <summary>添加词汇</summary>
        [HttpPost("Add")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Add([FromBody] VocabularyDto request)
        {
            if (string.IsNullOrWhiteSpace(request.Word))
                return BadRequest("Word is required");

            try
            {
                var response = await _client.AddAsync(request);
                return response.Success
                    ? Ok(true)
                    : Conflict(response.ErrorMessage);
            }
            catch (RpcException ex)
            {
                return Conflict(ex.Status.Detail);
            }
        }

        /// <summary>添加词汇多释义</summary>
        [HttpPost("AddMeaning")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> AddMeaning([FromBody] VocabularyMeaningDto request)
        {
            if (string.IsNullOrWhiteSpace(request.VocabularyId)
                || string.IsNullOrWhiteSpace(request.PartOfSpeech)
                || string.IsNullOrWhiteSpace(request.Meaning))
                return BadRequest("Invalid request");

            try
            {
                var response = await _client.AddMeaningAsync(request);
                return response.Success
                    ? Ok(true)
                    : Conflict(response.ErrorMessage);
            }
            catch (RpcException ex)
            {
                return Conflict(ex.Status.Detail);
            }
        }

        /// <summary>更新词汇</summary>
        [HttpPost("Update")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Update([FromBody] VocabularyDto request)
        {
            if (string.IsNullOrWhiteSpace(request.Id))
                return BadRequest("ID is required");

            if (string.IsNullOrWhiteSpace(request.Word))
                return BadRequest("Word is required");

            try
            {
                var response = await _client.UpdateAsync(request);
                return response.Success
                    ? Ok(true)
                    : Conflict(response.ErrorMessage);
            }
            catch (RpcException ex)
            {
                return Conflict(ex.Status.Detail);
            }
        }

        /// <summary>更新词汇</summary>
        [HttpPost("UpdateMeaning")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdateMeaning([FromBody] VocabularyMeaningDto request)
        {
            if (string.IsNullOrWhiteSpace(request.Id))
                return BadRequest("ID is required");

            try
            {
                var response = await _client.UpdateMeaningAsync(request);
                return response.Success
                    ? Ok(true)
                    : Conflict(response.ErrorMessage);
            }
            catch (RpcException ex)
            {
                return Conflict(ex.Status.Detail);
            }
        }

        /// <summary>获取单个词汇</summary>
        [HttpGet("{id}")]
        [ProducesResponseType(typeof(VocabularyDto), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest("ID is required");

            try
            {
                var dto = await _client.GetAsync(new IdRequest { Id = id });
                return dto != null ? Ok(dto) : NotFound();
            }
            catch (RpcException ex)
            {
                return NotFound(ex.Status.Detail);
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

        #endregion
    }
}