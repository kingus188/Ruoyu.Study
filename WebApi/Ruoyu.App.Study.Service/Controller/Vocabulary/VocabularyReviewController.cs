using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.GrpcBase.Client;
using Qz.Infra.WebApi.Controller.Base;
using Ruoyu.App.Service.Controller.Base;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study.Student;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using VocabularyBookGrpc = Ruoyu.Study.Vocabulary.Contract.Protos.VocabularyBookGrpcService.VocabularyBookGrpcServiceClient;
using VocabularyGrpc = Ruoyu.Study.Vocabulary.Contract.Protos.VocabularyGrpcService.VocabularyGrpcServiceClient;

namespace Ruoyu.App.Study.Service.Controller.Vocabulary;

/// <summary>
/// 词汇复习控制器：处理学生词汇复习相关操作（导入、复习、查询等）
/// </summary>
[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class VocabularyReviewController(IGrpcClientFactory grpcFactory) : ControllerBase
{
    private readonly VocabularyBookGrpc _bookClient = grpcFactory.Get<VocabularyBookGrpc>(ServiceEnv.GrpcNames.Vocabulary);
    private readonly VocabularyGrpc _client = grpcFactory.Get<VocabularyGrpc>(ServiceEnv.GrpcNames.Vocabulary);

    /// <summary>
    /// 导入单词到指定单词书
    /// </summary>
    [HttpGet("Import")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Import([FromQuery] string bookId, [FromQuery] string stu)
    {
        if (string.IsNullOrWhiteSpace(bookId))
            return BadRequest("BookId is required");

        return await this.RunAsync(this.IfMyStudent(stu, () =>
        {
            var bookWordsResponse = _bookClient.GetBookWords(new IdRequest { Id = bookId });
            if (bookWordsResponse?.Words == null || !bookWordsResponse.Words.Any())
                return NotFound("Vocabulary book not found or empty");
            var dbEngine = StudentDb.Get(stu);
            var count = VocabularyService.Import(dbEngine, bookWordsResponse.Words.Select(p => p.Id).ToList(), bookId);
            return Ok(count);
        }));
    }

    /// <summary>
    /// 提交一次单词复习结果
    /// </summary>
    [HttpPost("Review")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Review([FromBody] ReviewVocabularyRequest request, [FromQuery] string stu)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.BookId) || string.IsNullOrWhiteSpace(request.WordId))
            return BadRequest("BookId and WordId are required");

        return await this.RunAsync(this.IfMyStudent(stu, () =>
        {
            var dbEngine = StudentDb.Get(stu);
            var success = VocabularyService.Review(dbEngine, request.BookId, request.WordId, request.IsCorrect);
            return success ? Ok(true) : NotFound("Word not found in your vocabulary");
        }));
    }

    /// <summary>
    /// 获取待复习的单词列表（按 nextReview 时间升序）
    /// </summary>
    [HttpGet("ReviewWords")]
    [ProducesResponseType(typeof(List<VocabularyEntity>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetReviewWords(
        [FromQuery] string bookId,
        [FromQuery] int count,
        [FromQuery] string stu)
    {
        if (string.IsNullOrWhiteSpace(bookId))
            return BadRequest("bookId is required");

        if (count is <= 0 or > 50)
            count = 10;

        return await this.RunAsync(this.IfMyStudent(stu, () =>
        {
            var dbEngine = StudentDb.Get(stu);
            var words = VocabularyService.GetReviewWords(dbEngine, bookId, count);
            return Ok(words);
        }));
    }

    /// <summary>
    /// 获取某单词书的学习进度
    /// </summary>
    [HttpGet("Progress")]
    [ProducesResponseType(typeof(VocabularyProgress), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProgress([FromQuery] string bookId, [FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, () =>
        {
            var dbEngine = StudentDb.Get(stu);
            var progress = VocabularyService.GetProgress(dbEngine, bookId);
            return Ok(progress);
        }));
    }

    /// <summary>
    /// 获取学生已开始学习的单词书列表
    /// </summary>
    [HttpGet("SelectedBooks")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSelectedBookIds([FromQuery] string stu)
    {
        return await this.RunAsync(this.IfMyStudent(stu, () =>
        {
            var dbEngine = StudentDb.Get(stu);
            var bookIds = VocabularyService.GetSelectedBookIds(dbEngine);
            return Ok(bookIds);
        }));
    }

    /// <summary>根据单词+书生成四选一题目</summary>
    [HttpGet("Question")]
    [ProducesResponseType(typeof(QuestionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetQuestion(
        [FromQuery] string wordId,
        [FromQuery] string bookId)
    {
        if (string.IsNullOrWhiteSpace(wordId) || string.IsNullOrWhiteSpace(bookId))
            return BadRequest("wordId and bookId are required");

        try
        {
            var response = await _client.GetQuestionAsync(new GetQuestionRequest { WordId = wordId, BookId = bookId });
            return Ok(response);
        }
        catch (RpcException ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, ex.Status.Detail);
        }
    }
}