using Grpc.Core;
using Qz.Infra.Database;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Domain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Ruoyu.Study.Vocabulary.Service;

public class VocabularyServiceImpl : VocabularyGrpcService.VocabularyGrpcServiceBase
{
    // 获取单个词汇
    public override async Task<VocabularyDto> Get(GetDetailRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.WordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "ID is required"));
        if (string.IsNullOrWhiteSpace(request.BookId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Book ID is required"));

        try
        {
            var (word, meanings) = await Task.Run(() => VocabularyService.GetDetail(request.WordId, request.BookId));
            var dto = word.ToDto();
            dto.Meanings.AddRange(meanings.Select(m => m.ToDto()));
            return dto;
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    // 搜索词汇
    public override async Task<VocabularyPageResult> Search(SearchRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Keyword))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Keyword is required"));

        try
        {
            // 自动修正分页参数
            var page = request.Page > 0 ? request.Page : 1;
            var size = request.Size > 0 ? request.Size : 20;

            return await Task.Run(() =>
            {
                var entities = VocabularyService.Search(
                    request.Keyword,
                    out var totalPages,
                    out var totalCount,
                    page,
                    size
                );

                return new VocabularyPageResult
                {
                    Items = { entities.Select(e => e.ToDto())},
                    TotalPage = totalPages,
                    TotalCount = totalCount
                };
            });
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<BoolResponse> AddOrUpdate(AddOrUpdateRequest request, ServerCallContext context)
    {
        if (request.Word == null || request.Meaning == null)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Word and Meaning are required"));

        try
        {
            var result = await Task.Run(() =>
                VocabularyService.AddOrUpdate(request.Word.ToEntity(), request.Meaning.ToEntity()));

            return new BoolResponse
            {
                Success = result.Success,
                ErrorMessage = result.Success ? "" : result.Error ?? "AddOrUpdate failed"
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<QuestionResponse> GetQuestion(GetQuestionRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.WordId) || string.IsNullOrWhiteSpace(request.BookId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "WordId and BookId are required"));

        var db = DbContainer.Get();
        return await Task.Run(() =>
        {
            return db.Executor.Execute(con =>
            {
                // 1. 用已有的 GetDetail 拿到目标单词及所有释义
                var (word, meanings) = VocabularyService.GetDetail(db, con, 
                    request.WordId, request.BookId);
                var correctMeaning = meanings.FirstOrDefault()
                                     ?? throw new RpcException(new Status(StatusCode.NotFound, "Meaning not found"));

                // 2. 智能决定题目类型（如果前端没有指定，则使用智能算法）
                bool useChineseQuestion;
                if (request.ChineseToEnglish)
                {
                    // 前端明确指定了题目类型
                    useChineseQuestion = request.ChineseToEnglish;
                }
                else
                {
                    // 使用智能算法决定题目类型
                    useChineseQuestion = QuestionSessionService.ShouldUseChineseQuestion(request.WordId, request.BookId);
                }

                // 3. 根据决定的题目类型生成题目
                if (useChineseQuestion)
                {
                    // 中文选英语：题目是中文释义，选项是英语单词
                    var distractorWords = VocabularyService.GetDistractorWords(db, con, request.WordId, request.BookId);
                    var options = new List<OptionDto>
                    {
                        new OptionDto { Meaning = word.Word, IsCorrect = true }
                    };
                    options.AddRange(distractorWords.Select(w => new OptionDto { Meaning = w.Word, IsCorrect = false }));
                    options = options.OrderBy(_ => Guid.NewGuid()).ToList();

                    return new QuestionResponse
                    {
                        Word = correctMeaning.Meaning,
                        Options = { options }
                    };
                }
                else
                {
                    // 英语选中文：题目是英语单词，选项是中文释义
                    var distractorMeanings = VocabularyService.GetDistractorMeanings(db, con, request.WordId, request.BookId);
                    var options = new List<OptionDto>
                    {
                        new OptionDto { Meaning = correctMeaning.Meaning, IsCorrect = true }
                    };
                    options.AddRange(distractorMeanings.Select(d => new OptionDto { Meaning = d.Meaning, IsCorrect = false }));
                    options = options.OrderBy(_ => Guid.NewGuid()).ToList();

                    return new QuestionResponse
                    {
                        Word = word.Word,
                        Options = { options }
                    };
                }
            });
        });
    }

}