using Google.Protobuf;
using Grpc.Core;
using Qz.Infra.Database;
using Qz.Infra.GrpcBase.Core;
using Ruoyu.Study.Library.Contract.Protos;
using Ruoyu.Study.Library.Domain;
using Ruoyu.Study.Library.Infra.Database;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace Ruoyu.Study.Library.Service;

public class LibraryServiceImpl : LibraryGrpcService.LibraryGrpcServiceBase
{
    public override Task<QuestionDto> GetQuestion(GetQuestionRequest request, ServerCallContext context)
    {
        try
        {
            var db = QuestionLibraryDb.GetQuestionDb(request.Subject, request.Grade);
            var question = db.SelectById<Infra.Database.Entity.Question>(request.QuestionId);
            if (question == null)
            {
                throw new RpcException(new Status(StatusCode.NotFound, "Question not found"));
            }
            var dto = ConvertToQuestionDto(question);
            return Task.FromResult(dto);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override Task<QuestionPageResult> SearchQuestions(SearchQuestionsRequest request, ServerCallContext context)
    {
        try
        {
            var db = QuestionLibraryDb.GetQuestionDb(request.Subject, request.Grade);
            var where = new Qz.Infra.Database.Condition.WhereConditions();
            
            if (!string.IsNullOrWhiteSpace(request.Keyword))
            {
                where.Add(QuestionTable.Content, request.Keyword, Qz.Infra.Database.Condition.WhereOperator.Like);
            }
            
            if (request.Level > 0)
            {
                where.Add(QuestionTable.Level, request.Level);
            }
            
            if (request.Type > 0)
            {
                where.Add(QuestionTable.Type, request.Type);
            }

            var orderBy = new Qz.Infra.Database.Condition.OrderByCondition(QuestionTable.CreatedAt, true);
            var pageParam = new Qz.Infra.Database.Params.PageParam { PageNumber = request.Page, PageSize = request.Size };

            var questions = db.PageSelect<Infra.Database.Entity.Question>(
                where, orderBy, pageParam, out var totalPages, out var totalCount);

            var result = new QuestionPageResult
            {
                Items = { questions.Select(ConvertToQuestionDto) },
                TotalPage = totalPages,
                TotalCount = totalCount
            };

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override Task<BoolResponse> AddOrUpdateQuestion(AddOrUpdateQuestionRequest request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.UserId))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "User ID is required"));
            }

            var question = ConvertFromQuestionDto(request.Question);
            var service = new QuestionService(request.Subject, request.Grade);
            var result = service.Add(request.UserId, question);
            return Task.FromResult(new BoolResponse { Success = result != null, ErrorMessage = result == null ? "Failed to add question" : null });
        }
        catch (RpcException)
        {
            throw; // 重新抛出RpcException
        }
        catch (Exception ex)
        {
            return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = ex.Message });
        }
    }

    public override Task<BoolResponse> DeleteQuestion(IdRequest request, ServerCallContext context)
    {
        // WebApi中的QuestionService没有Delete方法，这里返回不支持
        return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = "Delete operation not supported" });
    }

    public override Task<QuestionDtoList> GetQuestions(GetQuestionsRequest request, ServerCallContext context)
    {
        try
        {
            var db = QuestionLibraryDb.GetQuestionDb(request.Subject, request.Grade);
            var where = new Qz.Infra.Database.Condition.WhereConditions();
            
            if (request.Level > 0)
            {
                where.Add(QuestionTable.Level, request.Level);
            }
            
            if (request.Type > 0)
            {
                where.Add(QuestionTable.Type, request.Type);
            }

            var orderBy = new Qz.Infra.Database.Condition.OrderByCondition(QuestionTable.CreatedAt, true);
            var pageParam = new Qz.Infra.Database.Params.PageParam { PageNumber = request.Page, PageSize = request.Size };

            var questions = db.PageSelect<Infra.Database.Entity.Question>(
                where, orderBy, pageParam, out var totalPages, out var totalCount);

            var result = new QuestionDtoList
            {
                Questions = { questions.Select(ConvertToQuestionDto) }
            };

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override Task<KnowledgeDto> GetKnowledge(IdRequest request, ServerCallContext context)
    {
        try
        {
            var knowledge = KnowledgeService.Get(DbContainer.Get(), request.Id);
            if (knowledge == null)
            {
                throw new RpcException(new Status(StatusCode.NotFound, "Knowledge not found"));
            }
            var dto = ConvertToKnowledgeDto(knowledge);
            return Task.FromResult(dto);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override Task<KnowledgeDtoList> GetAllKnowledges(GetAllKnowledgesRequest request, ServerCallContext context)
    {
        var knowledges = KnowledgeService.GetChildren(request.ParentId);
        var result = new KnowledgeDtoList
        {
            Knowledges = { knowledges.Select(ConvertToKnowledgeDto) }
        };

        return Task.FromResult(result);
    }

    public override Task<BoolResponse> AddOrUpdateKnowledge(AddOrUpdateKnowledgeRequest request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.UserId))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "User ID is required"));
            }

            var knowledge = ConvertFromKnowledgeDto(request.Knowledge);
            
            bool success;
            if (string.IsNullOrEmpty(knowledge.Id))
            {
                // 新增
                success = KnowledgeService.Add(knowledge, request.UserId, out var isDuplicate);
                if (isDuplicate)
                {
                    return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = "Knowledge already exists" });
                }
            }
            else
            {
                // 更新
                success = KnowledgeService.Update(knowledge, request.UserId, out var isReferenced);
                if (isReferenced)
                {
                    return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = "Knowledge is referenced and cannot be updated" });
                }
            }
            
            return Task.FromResult(new BoolResponse { Success = success, ErrorMessage = success ? null : "Operation failed" });
        }
        catch (RpcException)
        {
            throw; // 重新抛出RpcException
        }
        catch (Exception ex)
        {
            return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = ex.Message });
        }
    }

    public override Task<BoolResponse> DeleteKnowledge(IdRequest request, ServerCallContext context)
    {
        try
        {
            var success = KnowledgeService.Delete(request.Id, out var isReferenced);
            if (isReferenced)
            {
                return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = "Knowledge is referenced and cannot be deleted" });
            }
            return Task.FromResult(new BoolResponse { Success = success, ErrorMessage = success ? null : "Delete failed" });
        }
        catch (Exception ex)
        {
            return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = ex.Message });
        }
    }

    public override Task<KnowledgeDtoList> GetKnowledgesByGradeAndSubject(GetKnowledgesByGradeAndSubjectRequest request, ServerCallContext context)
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

    public override Task<BoolResponse> BatchTagKnowledge(BatchTagKnowledgeRequest request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.UserId))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "User ID is required"));
            }

            var service = new QuestionKnowledgeService(request.Subject, request.Grade);
            var tags = new List<(string knowledgeId, double weight)> { (request.KnowledgeId, 1.0) };
            
            // 修复：循环处理所有题目ID，而不是只处理第一个
            int totalSuccess = 0;
            foreach (var questionId in request.QuestionIds)
            {
                var result = service.Tag(questionId, tags);
                if (result > 0) totalSuccess++;
            }
            
            return Task.FromResult(new BoolResponse { 
                Success = totalSuccess > 0, 
                ErrorMessage = totalSuccess > 0 ? null : "Failed to tag knowledge to any question" 
            });
        }
        catch (RpcException)
        {
            throw; // 重新抛出RpcException
        }
        catch (Exception ex)
        {
            return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = ex.Message });
        }
    }

    public override Task<QuestionKnowledgeDtoList> GetQuestionKnowledges(GetQuestionKnowledgesRequest request, ServerCallContext context)
    {
        var service = new QuestionKnowledgeService(request.Subject, request.Grade);
        var relations = service.GetByQuestion(request.QuestionId);
        var result = new QuestionKnowledgeDtoList
        {
            Relations = { relations.Select(r => ConvertToQuestionKnowledgeDto(r, request.Subject, request.Grade)) }
        };

        return Task.FromResult(result);
    }

    public override Task<QuestionPageResult> GetQuestionsByKnowledge(GetQuestionsByKnowledgeRequest request, ServerCallContext context)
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
        var orderBy = new Qz.Infra.Database.Condition.OrderByCondition(QuestionTable.CreatedAt, true);
        var questions = db.Select<Infra.Database.Entity.Question>(where, orderBy, (IDbConnection)null);

        var result = new QuestionPageResult
        {
            Items = { questions.Select(ConvertToQuestionDto) },
            TotalPage = totalPages,
            TotalCount = totalCount
        };

        return Task.FromResult(result);
    }

    public override Task<BoolResponse> RemoveAllQuestionKnowledges(RemoveAllQuestionKnowledgesRequest request, ServerCallContext context)
    {
        try
        {
            var service = new QuestionKnowledgeService(request.Subject, request.Grade);
            var success = service.RemoveAllTags(request.QuestionId);
            return Task.FromResult(new BoolResponse { Success = success, ErrorMessage = success ? null : "Failed to remove all question knowledges" });
        }
        catch (Exception ex)
        {
            return Task.FromResult(new BoolResponse { Success = false, ErrorMessage = ex.Message });
        }
    }

    public override Task<KnowledgeDtoList> GetKnowledgeByNameLike(GetKnowledgeByNameLikeRequest request, ServerCallContext context)
    {
        try
        {
            var knowledges = KnowledgeService.GetLike(request.Name);
            var result = new KnowledgeDtoList
            {
                Knowledges = { knowledges.Select(ConvertToKnowledgeDto) }
            };

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override Task<KnowledgePageResult> GetAllKnowledgesWithPaging(GetAllKnowledgesWithPagingRequest request, ServerCallContext context)
    {
        try
        {
            var knowledges = KnowledgeService.GetAll(request.Page, request.Size, out var totalPages, out var totalCount);
            var result = new KnowledgePageResult
            {
                Items = { knowledges.Select(ConvertToKnowledgeDto) },
                TotalPage = totalPages,
                TotalCount = totalCount
            };

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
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
            Picture = ByteString.CopyFrom(question.Picture ?? new byte[0]),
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

    private static QuestionKnowledgeDto ConvertToQuestionKnowledgeDto(Infra.Database.Entity.QuestionKnowledge relation, int subject, int grade)
    {
        return new QuestionKnowledgeDto
        {
            Id = relation.Id,
            QuestionId = relation.QuestionId,
            KnowledgeId = relation.KnowledgeId,
            Subject = subject,
            Grade = grade
        };
    }
}
