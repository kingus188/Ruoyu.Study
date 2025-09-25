using Qz.Infra.GrpcBase.Core;
using Ruoyu.Study.Library.Contract.Protos;
using Ruoyu.Study.Library.Domain;
using Ruoyu.Study.Library.Infra.Database;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Ruoyu.Study.Library.Service;

public class LibraryServiceImpl : LibraryGrpcService.LibraryGrpcServiceBase
{
    public override Task<QuestionDto> GetQuestion(GetQuestionRequest request, GrpcContext context)
    {
        try
        {
            var question = QuestionService.GetDetail(request.QuestionId, request.Subject, request.Grade);
            var dto = ConvertToQuestionDto(question);
            return Task.FromResult(dto);
        }
        catch (KeyNotFoundException)
        {
            throw new GrpcException("Question not found");
        }
    }

    public override Task<QuestionPageResult> SearchQuestions(SearchQuestionsRequest request, GrpcContext context)
    {
        var questions = QuestionService.Search(
            request.Keyword, 
            request.Level, 
            request.Type, 
            request.Subject, 
            request.Grade,
            out var totalPages, 
            out var totalCount, 
            request.Page, 
            request.Size);

        var result = new QuestionPageResult
        {
            Items = { questions.Select(ConvertToQuestionDto) },
            TotalPage = totalPages,
            TotalCount = totalCount
        };

        return Task.FromResult(result);
    }

    public override Task<BoolResponse> AddOrUpdateQuestion(AddOrUpdateQuestionRequest request, GrpcContext context)
    {
        try
        {
            var question = ConvertFromQuestionDto(request.Question);
            // 从context中获取userId，这里暂时使用默认值
            // TODO: 实现从context获取userId的逻辑
            var userId = "system"; // 临时使用默认值
            
            var result = QuestionService.Add(userId, question, request.Subject, request.Grade);
            return Task.FromResult(new BoolResponse { Success = result != null, ErrorMessage = result == null ? "Failed to add question" : null });
        }
        catch (Exception ex)
        {
            return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = ex.Message });
        }
    }

    public override Task<BoolResponse> DeleteQuestion(IdRequest request, GrpcContext context)
    {
        // WebApi中的QuestionService没有Delete方法，这里返回不支持
        return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = "Delete operation not supported" });
    }

    public override Task<QuestionDtoList> GetQuestions(GetQuestionsRequest request, GrpcContext context)
    {
        var questions = QuestionService.GetQuestions(
            request.Level, 
            request.Type, 
            request.Subject, 
            request.Grade,
            out var totalPages, 
            out var totalCount, 
            request.Page, 
            request.Size);

        var result = new QuestionDtoList
        {
            Questions = { questions.Select(ConvertToQuestionDto) }
        };

        return Task.FromResult(result);
    }

    public override Task<KnowledgeDto> GetKnowledge(IdRequest request, GrpcContext context)
    {
        try
        {
            var knowledge = KnowledgeService.GetDetail(request.Id);
            var dto = ConvertToKnowledgeDto(knowledge);
            return Task.FromResult(dto);
        }
        catch (KeyNotFoundException)
        {
            throw new GrpcException("Knowledge not found");
        }
    }

    public override Task<KnowledgeDtoList> GetAllKnowledges(GetAllKnowledgesRequest request, GrpcContext context)
    {
        var knowledges = KnowledgeService.GetAllKnowledges(request.ParentId);
        var result = new KnowledgeDtoList
        {
            Knowledges = { knowledges.Select(ConvertToKnowledgeDto) }
        };

        return Task.FromResult(result);
    }

    public override Task<BoolResponse> AddOrUpdateKnowledge(AddOrUpdateKnowledgeRequest request, GrpcContext context)
    {
        try
        {
            var knowledge = ConvertFromKnowledgeDto(request.Knowledge);
            var result = KnowledgeService.AddOrUpdate(knowledge);
            return Task.FromResult(new BoolResponse { Success = result.Success, ErrorMessage = result.Error });
        }
        catch (Exception ex)
        {
            return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = ex.Message });
        }
    }

    public override Task<BoolResponse> DeleteKnowledge(IdRequest request, GrpcContext context)
    {
        var result = KnowledgeService.Delete(request.Id);
        return Task.FromResult(new BoolResponse { Success = result.Success, ErrorMessage = result.Error });
    }

    public override Task<KnowledgeDtoList> GetKnowledgesByGradeAndSubject(GetKnowledgesByGradeAndSubjectRequest request, GrpcContext context)
    {
        var knowledges = KnowledgeService.GetByGradeAndSubject(
            request.Grade, 
            request.Subject,
            request.Page, 
            request.Size,
            out var totalPages, 
            out var totalCount);

        var result = new KnowledgeDtoList
        {
            Knowledges = { knowledges.Select(ConvertToKnowledgeDto) }
        };

        return Task.FromResult(result);
    }

    public override Task<BoolResponse> BatchTagKnowledge(BatchTagKnowledgeRequest request, GrpcContext context)
    {
        try
        {
            var service = new QuestionKnowledgeService(request.Subject, request.Grade);
            var tags = request.QuestionIds.Select(id => (request.KnowledgeId, 1.0)).ToList();
            var result = service.Tag(request.QuestionIds.FirstOrDefault(), tags);
            
            return Task.FromResult(new BoolResponse { Success = result > 0, ErrorMessage = result > 0 ? null : "Failed to tag knowledge" });
        }
        catch (Exception ex)
        {
            return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = ex.Message });
        }
    }

    public override Task<QuestionKnowledgeDtoList> GetQuestionKnowledges(GetQuestionKnowledgesRequest request, GrpcContext context)
    {
        var service = new QuestionKnowledgeService(request.Subject, request.Grade);
        var relations = service.GetByQuestion(request.QuestionId);
        var result = new QuestionKnowledgeDtoList
        {
            Relations = { relations.Select(ConvertToQuestionKnowledgeDto) }
        };

        return Task.FromResult(result);
    }

    public override Task<QuestionPageResult> GetQuestionsByKnowledge(GetQuestionsByKnowledgeRequest request, GrpcContext context)
    {
        var service = new QuestionKnowledgeService(request.Subject, request.Grade);
        var questionIds = service.GetQuestionsByTag(request.KnowledgeId);

        if (questionIds.Count == 0)
        {
            return Task.FromResult(new QuestionPageResult
            {
                Items = { },
                TotalPage = 0,
                TotalCount = 0
            });
        }

        // 分页
        var totalCount = questionIds.Count;
        var totalPages = (int)Math.Ceiling(totalCount / (double)request.Size);
        var pagedIds = questionIds
                       .Skip((request.Page - 1) * request.Size)
                       .Take(request.Size)
                       .ToList();

        // 获取题目实体
        var db = QuestionLibraryDb.GetQuestionDb(request.Subject, request.Grade);
        var where = new Qz.Infra.Database.Condition.WhereConditions().In(QuestionTable.Id, pagedIds);
        var orderBy = new Qz.Infra.Database.Condition.OrderByCondition(QuestionTable.CreatedAt, Qz.Infra.Database.Condition.OrderDirection.Desc);
        var questions = db.Select<Infra.Database.Entity.Question>(where, orderBy, null);

        var result = new QuestionPageResult
        {
            Items = { questions.Select(ConvertToQuestionDto) },
            TotalPage = totalPages,
            TotalCount = totalCount
        };

        return Task.FromResult(result);
    }

    /**********************************************************************/

    private static QuestionDto ConvertToQuestionDto(Infra.Database.Entity.Question question)
    {
        return new QuestionDto
        {
            Id = question.Id,
            CreatedAt = question.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"),
            UpdatedAt = question.UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss"),
            Level = question.Level,
            Type = question.Type,
            Width = question.Width,
            Height = question.Height,
            Picture = question.Picture ?? new byte[0],
            Content = question.Content ?? "",
            UserId = question.UserId ?? "",
            StudentId = question.StudentId ?? "",
            MistakeId = question.MistakeId ?? "",
            Subject = question.Subject,
            Grade = question.Grade
        };
    }

    private static Infra.Database.Entity.Question ConvertFromQuestionDto(QuestionDto dto)
    {
        return new Infra.Database.Entity.Question
        {
            Id = dto.Id,
            Level = dto.Level,
            Type = dto.Type,
            Width = dto.Width,
            Height = dto.Height,
            Picture = dto.Picture?.ToByteArray(),
            Content = dto.Content,
            UserId = dto.UserId,
            StudentId = dto.StudentId,
            MistakeId = dto.MistakeId,
            Subject = dto.Subject,
            Grade = dto.Grade
        };
    }

    private static KnowledgeDto ConvertToKnowledgeDto(Infra.Database.Entity.Knowledge knowledge)
    {
        return new KnowledgeDto
        {
            Id = knowledge.Id,
            ParentId = knowledge.ParentId ?? "",
            Name = knowledge.Name,
            Description = knowledge.Description ?? "",
            CreatedBy = knowledge.CreatedBy,
            CreatedAt = knowledge.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"),
            IsReferenced = knowledge.IsReferenced,
            Subject = knowledge.Subject ?? 0,
            Grade = knowledge.Grade ?? 0,
            UpdatedBy = knowledge.UpdatedBy ?? "",
            UpdatedAt = knowledge.UpdatedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? ""
        };
    }

    private static Infra.Database.Entity.Knowledge ConvertFromKnowledgeDto(KnowledgeDto dto)
    {
        return new Infra.Database.Entity.Knowledge
        {
            Id = dto.Id,
            ParentId = string.IsNullOrEmpty(dto.ParentId) ? null : dto.ParentId,
            Name = dto.Name,
            Description = dto.Description,
            CreatedBy = dto.CreatedBy,
            IsReferenced = dto.IsReferenced,
            Subject = dto.Subject == 0 ? null : dto.Subject,
            Grade = dto.Grade == 0 ? null : dto.Grade,
            UpdatedBy = string.IsNullOrEmpty(dto.UpdatedBy) ? null : dto.UpdatedBy
        };
    }

    private static QuestionKnowledgeDto ConvertToQuestionKnowledgeDto(Infra.Database.Entity.QuestionKnowledge relation)
    {
        return new QuestionKnowledgeDto
        {
            Id = relation.Id,
            QuestionId = relation.QuestionId,
            KnowledgeId = relation.KnowledgeId,
            Subject = 0, // 从context中获取
            Grade = 0    // 从context中获取
        };
    }
}
