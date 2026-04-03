using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Grpc.Core;
using Mapster;
using Ruoyu.Study.Library.Contract.Protos;
using Ruoyu.Study.Library.Domain;
using Ruoyu.Study.Library.Infra.Database.Entity;

namespace Ruoyu.Study.Library.Service;

public class LibraryServiceImpl : LibraryGrpcService.LibraryGrpcServiceBase
{
    private readonly IQuestionService _questionService;
    private readonly IKnowledgeService _knowledgeService;
    private readonly IQuestionKnowledgeService _questionKnowledgeService;

    public LibraryServiceImpl(
        IQuestionService questionService,
        IKnowledgeService knowledgeService,
        IQuestionKnowledgeService questionKnowledgeService)
    {
        _questionService = questionService;
        _knowledgeService = knowledgeService;
        _questionKnowledgeService = questionKnowledgeService;
    }

    public override async Task<QuestionDto> GetQuestion(GetQuestionRequest request, ServerCallContext context)
    {
        var question = await _questionService.GetAsync(request.QuestionId, request.Subject, request.Grade);
        if (question == null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Question not found"));
        }
        return question.Adapt<QuestionDto>();
    }

    public override async Task<QuestionPageResult> SearchQuestions(SearchQuestionsRequest request, ServerCallContext context)
    {
        var result = await _questionService.SearchAsync(
            string.IsNullOrWhiteSpace(request.Keyword) ? null : request.Keyword,
            request.Level > 0 ? request.Level : null,
            request.Type > 0 ? request.Type : null,
            request.Subject, request.Grade, request.Page, request.Size);

        return new QuestionPageResult
        {
            Items = { result.items.Adapt<List<QuestionDto>>() },
            TotalPage = result.totalPages,
            TotalCount = result.totalCount
        };
    }

    public override async Task<BoolResponse> AddOrUpdateQuestion(AddOrUpdateQuestionRequest request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.UserId))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "User ID is required"));
            }

            var question = request.Question.Adapt<Question>();
            var result = await _questionService.AddAsync(request.UserId, question, request.Subject, request.Grade);
            return new BoolResponse { Success = result != null, ErrorMessage = result == null ? "Failed to add question" : null };
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new BoolResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public override Task<BoolResponse> DeleteQuestion(IdRequest request, ServerCallContext context)
    {
        return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = "Delete operation not supported" });
    }

    public override async Task<QuestionDtoList> GetQuestions(GetQuestionsRequest request, ServerCallContext context)
    {
        var result = await _questionService.SearchAsync(
            null,
            request.Level > 0 ? request.Level : null,
            request.Type > 0 ? request.Type : null,
            request.Subject, request.Grade, request.Page, request.Size);

        return new QuestionDtoList
        {
            Questions = { result.items.Adapt<List<QuestionDto>>() }
        };
    }

    public override async Task<KnowledgeDto> GetKnowledge(IdRequest request, ServerCallContext context)
    {
        var knowledge = await _knowledgeService.GetAsync(request.Id);
        if (knowledge == null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Knowledge not found"));
        }
        return knowledge.Adapt<KnowledgeDto>();
    }

    public override async Task<KnowledgeDtoList> GetAllKnowledges(GetAllKnowledgesRequest request, ServerCallContext context)
    {
        var knowledges = await _knowledgeService.GetChildrenAsync(
            string.IsNullOrEmpty(request.ParentId) ? null : request.ParentId);

        return new KnowledgeDtoList
        {
            Knowledges = { knowledges.Adapt<List<KnowledgeDto>>() }
        };
    }

    public override async Task<BoolResponse> AddOrUpdateKnowledge(AddOrUpdateKnowledgeRequest request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.UserId))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "User ID is required"));
            }

            var knowledge = request.Knowledge.Adapt<Knowledge>();

            bool success;
            if (string.IsNullOrEmpty(knowledge.Id))
            {
                var result = await _knowledgeService.AddAsync(knowledge, request.UserId);
                success = result.success;
                if (result.isDuplicate)
                {
                    return new BoolResponse { Success = false, ErrorMessage = "Knowledge already exists" };
                }
            }
            else
            {
                var result = await _knowledgeService.UpdateAsync(knowledge, request.UserId);
                success = result.success;
                if (result.isReferenced)
                {
                    return new BoolResponse { Success = false, ErrorMessage = "Knowledge is referenced and cannot be updated" };
                }
            }

            return new BoolResponse { Success = success, ErrorMessage = success ? null : "Operation failed" };
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new BoolResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public override async Task<BoolResponse> DeleteKnowledge(IdRequest request, ServerCallContext context)
    {
        try
        {
            var result = await _knowledgeService.DeleteAsync(request.Id);
            if (result.isReferenced)
            {
                return new BoolResponse { Success = false, ErrorMessage = "Knowledge is referenced and cannot be deleted" };
            }
            return new BoolResponse { Success = result.success, ErrorMessage = result.success ? null : "Delete failed" };
        }
        catch (Exception ex)
        {
            return new BoolResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public override async Task<KnowledgeDtoList> GetKnowledgesByGradeAndSubject(GetKnowledgesByGradeAndSubjectRequest request, ServerCallContext context)
    {
        var result = await _knowledgeService.GetByGradeAndSubjectAsync(
            request.Grade, request.Subject, request.Page, request.Size);

        return new KnowledgeDtoList
        {
            Knowledges = { result.items.Adapt<List<KnowledgeDto>>() }
        };
    }

    public override async Task<BoolResponse> BatchTagKnowledge(BatchTagKnowledgeRequest request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.UserId))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "User ID is required"));
            }

            var tags = new List<(string knowledgeId, double weight)> { (request.KnowledgeId, 1.0) };

            int totalSuccess = 0;
            foreach (var questionId in request.QuestionIds)
            {
                var result = await _questionKnowledgeService.TagAsync(questionId, tags, request.Subject, request.Grade);
                if (result > 0) totalSuccess++;
            }

            return new BoolResponse
            {
                Success = totalSuccess > 0,
                ErrorMessage = totalSuccess > 0 ? null : "Failed to tag knowledge to any question"
            };
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new BoolResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public override async Task<QuestionKnowledgeDtoList> GetQuestionKnowledges(GetQuestionKnowledgesRequest request, ServerCallContext context)
    {
        var relations = await _questionKnowledgeService.GetByQuestionAsync(
            request.QuestionId, request.Subject, request.Grade);

        return new QuestionKnowledgeDtoList
        {
            Relations = { relations.Adapt<List<QuestionKnowledgeDto>>() }
        };
    }

    public override async Task<QuestionPageResult> GetQuestionsByKnowledge(GetQuestionsByKnowledgeRequest request, ServerCallContext context)
    {
        var questionIds = await _questionKnowledgeService.GetQuestionsByTagAsync(
            request.KnowledgeId, request.Subject, request.Grade);

        if (questionIds.Count == 0)
        {
            return new QuestionPageResult
            {
                Items = { },
                TotalPage = 0,
                TotalCount = 0
            };
        }

        // 分页
        var totalCount = questionIds.Count;
        var totalPages = (int)Math.Ceiling(totalCount / (double)request.Size);
        var pagedIds = questionIds
                       .Skip((request.Page - 1) * request.Size)
                       .Take(request.Size)
                       .ToList();

        // 获取题目实体
        var questions = await _questionService.GetByIdsAsync(pagedIds, request.Subject, request.Grade);

        return new QuestionPageResult
        {
            Items = { questions.Adapt<List<QuestionDto>>() },
            TotalPage = totalPages,
            TotalCount = totalCount
        };
    }

    public override async Task<BoolResponse> RemoveAllQuestionKnowledges(RemoveAllQuestionKnowledgesRequest request, ServerCallContext context)
    {
        try
        {
            var success = await _questionKnowledgeService.RemoveAllTagsAsync(
                request.QuestionId, request.Subject, request.Grade);
            return new BoolResponse { Success = success, ErrorMessage = success ? null : "Failed to remove all question knowledges" };
        }
        catch (Exception ex)
        {
            return new BoolResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public override async Task<KnowledgeDtoList> GetKnowledgeByNameLike(GetKnowledgeByNameLikeRequest request, ServerCallContext context)
    {
        try
        {
            var knowledges = await _knowledgeService.GetLikeAsync(request.Name);
            return new KnowledgeDtoList
            {
                Knowledges = { knowledges.Adapt<List<KnowledgeDto>>() }
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<KnowledgePageResult> GetAllKnowledgesWithPaging(GetAllKnowledgesWithPagingRequest request, ServerCallContext context)
    {
        try
        {
            var result = await _knowledgeService.GetAllAsync(request.Page, request.Size);
            return new KnowledgePageResult
            {
                Items = { result.items.Adapt<List<KnowledgeDto>>() },
                TotalPage = result.totalPages,
                TotalCount = result.totalCount
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }
}
