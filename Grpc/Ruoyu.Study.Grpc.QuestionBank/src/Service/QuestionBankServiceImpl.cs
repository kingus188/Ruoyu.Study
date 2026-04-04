using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Grpc.Core;
using Mapster;
using Ruoyu.Study.QuestionBank.Contract.Protos;
using Ruoyu.Study.QuestionBank.Database.Entity;
using Ruoyu.Study.QuestionBank.Domain.Services;
using Ruoyu.Study.QuestionBank.Service.Validation;

namespace Ruoyu.Study.QuestionBank.Service;

public class QuestionBankServiceImpl : QuestionBankGrpcService.QuestionBankGrpcServiceBase
{
    private readonly IQuestionService _questionService;
    private readonly IKnowledgeService _knowledgeService;
    private readonly IMistakeService _mistakeService;
    private readonly IQuestionKnowledgeService _questionKnowledgeService;
    private readonly IProcessLogService _processLogService;
    private readonly IOssQuestionService _ossQuestionService;
    private readonly IOssMistakeService _ossMistakeService;

    public QuestionBankServiceImpl(
        IQuestionService questionService,
        IKnowledgeService knowledgeService,
        IMistakeService mistakeService,
        IQuestionKnowledgeService questionKnowledgeService,
        IProcessLogService processLogService,
        IOssQuestionService ossQuestionService,
        IOssMistakeService ossMistakeService)
    {
        _questionService = questionService;
        _knowledgeService = knowledgeService;
        _mistakeService = mistakeService;
        _questionKnowledgeService = questionKnowledgeService;
        _processLogService = processLogService;
        _ossQuestionService = ossQuestionService;
        _ossMistakeService = ossMistakeService;
        _ossQuestionService = ossQuestionService;
    }

    #region Question Operations

    public override async Task<QuestionDto> GetQuestion(GetQuestionRequest request, ServerCallContext context)
    {
        var question = await _questionService.GetAsync(request.QuestionId);
        if (question == null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Question not found"));
        }
        var dto = question.Adapt<QuestionDto>();
        ConvertQuestionPicturePathsToUrls(dto);
        return dto;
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
            Items = { ConvertQuestionPicturePathsToUrls(result.items.Adapt<List<QuestionDto>>()) },
            TotalPage = result.totalPages,
            TotalCount = result.totalCount
        };
    }

    public override async Task<BoolResponse> AddOrUpdateQuestion(AddOrUpdateQuestionRequest request, ServerCallContext context)
    {
        List<string>? uploadedPaths = null;
        List<(Stream stream, string fileName, string contentType)>? streams = null;

        try
        {
            if (string.IsNullOrWhiteSpace(request.UserId))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "User ID is required"));
            }

            var question = request.Question.Adapt<Question>();

            // 安全校验：图片大小和格式
            if (request.Pictures.Count > 0)
            {
                ImageValidationHelper.ValidateImages(request.Pictures);

                streams = request.Pictures.Select((bytes, idx) =>
                {
                    var stream = new MemoryStream(bytes.ToByteArray());
                    return ((Stream)stream, $"q_{Guid.NewGuid():N}_{idx}.jpg", "image/jpeg");
                }).ToList();

                uploadedPaths = await _ossQuestionService.UploadPicturesAsync(streams);
                question.PicturePathList = uploadedPaths;
            }

            // 判断是新增还是更新
            if (!string.IsNullOrWhiteSpace(question.Id))
            {
                var existing = await _questionService.GetAsync(question.Id);
                if (existing != null)
                {
                    existing.Content = question.Content;
                    existing.Level = question.Level;
                    existing.Type = question.Type;
                    existing.Grade = question.Grade;
                    existing.Subject = question.Subject;
                    existing.StudentId = question.StudentId;
                    existing.MistakeId = question.MistakeId;
                    existing.UpdatedAt = DateTime.UtcNow;
                    if (question.PicturePathList.Count > 0)
                    {
                        existing.PicturePathList = question.PicturePathList;
                    }
                    await _questionService.UpdateAsync(existing);
                    return new BoolResponse { Success = true };
                }
            }

            var result = await _questionService.AddAsync(request.UserId, question, request.Subject, request.Grade);
            return new BoolResponse { Success = result != null, ErrorMessage = result == null ? "Failed to add question" : null };
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // 补偿：DB写入失败时删除已上传的OSS文件
            if (uploadedPaths != null && uploadedPaths.Count > 0)
            {
                await _ossQuestionService.DeletePicturesAsync(uploadedPaths);
            }
            return new BoolResponse { Success = false, ErrorMessage = ex.Message };
        }
        finally
        {
            if (streams != null)
            {
                foreach (var (stream, _, _) in streams)
                {
                    stream.Dispose();
                }
            }
        }
    }

    public override async Task<BoolResponse> DeleteQuestion(IdRequest request, ServerCallContext context)
    {
        // 先获取题目以提取图片路径
        var question = await _questionService.GetAsync(request.Id);
        if (question != null && question.PicturePathList.Count > 0)
        {
            await _ossQuestionService.DeletePicturesAsync(question.PicturePathList);
        }

        var success = await _questionService.DeleteAsync(request.Id);
        return new BoolResponse { Success = success, ErrorMessage = success ? null : "Delete failed" };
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
            Questions = { ConvertQuestionPicturePathsToUrls(result.items.Adapt<List<QuestionDto>>()) }
        };
    }

    #endregion

    #region Knowledge Operations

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
                if (result.wouldCreateCycle)
                {
                    return new BoolResponse { Success = false, ErrorMessage = "Cannot update: would create circular parent reference" };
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

    public override async Task<KnowledgeDtoList> GetKnowledgeByNameLike(GetKnowledgeByNameLikeRequest request, ServerCallContext context)
    {
        var knowledges = await _knowledgeService.GetLikeAsync(request.Name);
        return new KnowledgeDtoList
        {
            Knowledges = { knowledges.Adapt<List<KnowledgeDto>>() }
        };
    }

    public override async Task<KnowledgePageResult> GetAllKnowledgesWithPaging(GetAllKnowledgesWithPagingRequest request, ServerCallContext context)
    {
        var result = await _knowledgeService.GetAllAsync(request.Page, request.Size);
        return new KnowledgePageResult
        {
            Items = { result.items.Adapt<List<KnowledgeDto>>() },
            TotalPage = result.totalPages,
            TotalCount = result.totalCount
        };
    }

    #endregion

    #region Question-Knowledge Relations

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
        var relations = await _questionKnowledgeService.GetByQuestionAsync(request.QuestionId);
        return new QuestionKnowledgeDtoList
        {
            Relations = { relations.Adapt<List<QuestionKnowledgeDto>>() }
        };
    }

    public override async Task<QuestionPageResult> GetQuestionsByKnowledge(GetQuestionsByKnowledgeRequest request, ServerCallContext context)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var size = request.Size < 1 ? 10 : request.Size;

        var (questionIds, totalCount) = await _questionKnowledgeService.GetQuestionsByTagAsync(request.KnowledgeId, page, size);

        if (totalCount == 0)
        {
            return new QuestionPageResult
            {
                Items = { },
                TotalPage = 0,
                TotalCount = 0
            };
        }

        var totalPages = (int)Math.Ceiling(totalCount / (double)size);
        var questions = await _questionService.GetByIdsAsync(questionIds);

        return new QuestionPageResult
        {
            Items = { ConvertQuestionPicturePathsToUrls(questions.Adapt<List<QuestionDto>>()) },
            TotalPage = totalPages,
            TotalCount = totalCount
        };
    }

    public override async Task<BoolResponse> RemoveAllQuestionKnowledges(RemoveAllQuestionKnowledgesRequest request, ServerCallContext context)
    {
        try
        {
            var success = await _questionKnowledgeService.RemoveAllTagsAsync(request.QuestionId);
            return new BoolResponse { Success = success, ErrorMessage = success ? null : "Failed to remove all question knowledges" };
        }
        catch (Exception ex)
        {
            return new BoolResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    #endregion

    #region Mistake Operations

    public override async Task<MistakeDto> AddMistake(AddMistakeRequest request, ServerCallContext context)
    {
        List<string>? uploadedPaths = null;
        List<(Stream stream, string fileName, string contentType)>? streams = null;

        try
        {
            var mistake = new Mistake
            {
                StudentId = request.StudentId,
                Subject = request.Subject,
                Grade = request.Grade,
                Content = request.Content,
                CorrectAnswer = request.CorrectAnswer,
                StudentAnswer = request.StudentAnswer,
                Comments = request.Comments,
                LibraryId = string.IsNullOrEmpty(request.LibraryId) ? null : request.LibraryId
            };

            // 安全校验：图片大小和格式
            if (request.Images.Count > 0)
            {
                ImageValidationHelper.ValidateImages(request.Images);

                streams = request.Images.Select((bytes, idx) =>
                {
                    var stream = new MemoryStream(bytes.ToByteArray());
                    return ((Stream)stream, $"m_{Guid.NewGuid():N}_{idx}.jpg", "image/jpeg");
                }).ToList();

                uploadedPaths = await _ossMistakeService.UploadImagesAsync(streams);
                mistake.ImagePathList = uploadedPaths;
            }

            var result = await _mistakeService.AddAsync(mistake);
            if (result == null)
            {
                throw new RpcException(new Status(StatusCode.Internal, "Failed to add mistake"));
            }

            var dto = result.Adapt<MistakeDto>();
            ConvertMistakeImagePathsToUrls(dto);
            return dto;
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception)
        {
            // 补偿：DB写入失败时删除已上传的OSS文件
            if (uploadedPaths != null && uploadedPaths.Count > 0)
            {
                await _ossMistakeService.DeleteImagesAsync(uploadedPaths);
            }
            throw;
        }
        finally
        {
            if (streams != null)
            {
                foreach (var (stream, _, _) in streams)
                {
                    stream.Dispose();
                }
            }
        }
    }

    public override async Task<BoolResponse> UpdateMistake(UpdateMistakeRequest request, ServerCallContext context)
    {
        var existing = await _mistakeService.GetAsync(request.MistakeId);
        if (existing == null)
        {
            return new BoolResponse { Success = false, ErrorMessage = "Mistake not found" };
        }

        var oldImagePaths = existing.ImagePathList;
        List<string>? newUploadedPaths = null;
        List<(Stream stream, string fileName, string contentType)>? streams = null;

        try
        {
            existing.Content = request.Content;
            existing.CorrectAnswer = request.CorrectAnswer;
            existing.StudentAnswer = request.StudentAnswer;
            existing.Comments = request.Comments;
            existing.UpdatedAt = DateTime.UtcNow;

            // 安全校验：图片大小和格式
            if (request.Images.Count > 0)
            {
                ImageValidationHelper.ValidateImages(request.Images);

                streams = request.Images.Select((bytes, idx) =>
                {
                    var stream = new MemoryStream(bytes.ToByteArray());
                    return ((Stream)stream, $"m_{Guid.NewGuid():N}_{idx}.jpg", "image/jpeg");
                }).ToList();

                newUploadedPaths = await _ossMistakeService.UploadImagesAsync(streams);
                existing.ImagePathList = newUploadedPaths;
            }

            var success = await _mistakeService.UpdateAsync(existing);

            // DB写入成功后删除旧图片
            if (success && oldImagePaths.Count > 0)
            {
                await _ossMistakeService.DeleteImagesAsync(oldImagePaths);
            }

            return new BoolResponse { Success = success, ErrorMessage = success ? null : "Update failed" };
        }
        catch (Exception)
        {
            // 补偿：DB写入失败时删除新上传的OSS文件
            if (newUploadedPaths != null && newUploadedPaths.Count > 0)
            {
                await _ossMistakeService.DeleteImagesAsync(newUploadedPaths);
            }
            throw;
        }
        finally
        {
            if (streams != null)
            {
                foreach (var (stream, _, _) in streams)
                {
                    stream.Dispose();
                }
            }
        }
    }

    public override async Task<BoolResponse> DeleteMistake(IdRequest request, ServerCallContext context)
    {
        // 先获取错题以提取图片路径
        var mistake = await _mistakeService.GetAsync(request.Id);
        if (mistake != null && mistake.ImagePathList.Count > 0)
        {
            await _ossMistakeService.DeleteImagesAsync(mistake.ImagePathList);
        }

        var success = await _mistakeService.DeleteAsync(request.Id);
        return new BoolResponse { Success = success, ErrorMessage = success ? null : "Delete failed" };
    }

    public override async Task<MistakeDto> GetMistake(GetMistakeRequest request, ServerCallContext context)
    {
        var mistake = await _mistakeService.GetByStudentAsync(request.MistakeId, request.StudentId);
        if (mistake == null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Mistake not found"));
        }
        var dto = mistake.Adapt<MistakeDto>();
        ConvertMistakeImagePathsToUrls(dto);
        return dto;
    }

    public override async Task<MistakePageResult> GetMistakeList(GetMistakeListRequest request, ServerCallContext context)
    {
        DateTime? startDate = null;
        DateTime? endDate = null;

        if (!string.IsNullOrEmpty(request.StartDate) && DateTime.TryParse(request.StartDate, out var parsedStart))
        {
            startDate = parsedStart;
        }

        if (!string.IsNullOrEmpty(request.EndDate) && DateTime.TryParse(request.EndDate, out var parsedEnd))
        {
            endDate = parsedEnd;
        }

        var result = await _mistakeService.SearchAsync(
            request.StudentId,
            request.Subject > 0 ? request.Subject : null,
            request.Grade > 0 ? request.Grade : null,
            (int)request.Type > 0 ? (int?)request.Type : null,
            startDate, endDate,
            request.Page, request.Size);

        return new MistakePageResult
        {
            Items = { ConvertMistakeImagePathsToUrls(result.items.Adapt<List<MistakeDto>>()) },
            PageMeta = new PageMeta
            {
                Page = request.Page,
                Size = request.Size,
                TotalCount = result.totalCount,
                TotalPages = result.totalPages
            }
        };
    }

    #endregion

    #region Mistake Analysis

    public override async Task<MistakeTypeResponse> AnalyzeMistakeType(AnalyzeMistakeRequest request, ServerCallContext context)
    {
        // 简单的分析逻辑 - 实际项目中可以调用 AI 服务
        var type = (MistakeType)0; // Unspecified
        var typeName = "未分类";
        var reason = "无法分析";

        if (!string.IsNullOrEmpty(request.Content) && !string.IsNullOrEmpty(request.CorrectAnswer))
        {
            if (request.Content.Contains("计算") || request.StudentAnswer != request.CorrectAnswer)
            {
                type = (MistakeType)2; // Calculation
                typeName = "计算错误";
                reason = "题目涉及计算过程，学生答案与正确答案不符";
            }
            else if (request.Content.Contains("理解") || request.Content.Contains("意思"))
            {
                type = (MistakeType)1; // Comprehension
                typeName = "理解错误";
                reason = "学生对题目意思理解有偏差";
            }
            else
            {
                type = (MistakeType)5; // Other
                typeName = "其他错误";
                reason = "需要进一步分析";
            }
        }

        return new MistakeTypeResponse
        {
            Type = type,
            TypeName = typeName,
            AnalysisReason = reason
        };
    }

    public override async Task<KnowledgeListResponse> GetMistakeKnowledges(IdRequest request, ServerCallContext context)
    {
        // 获取错题关联的知识点
        var relations = await _questionKnowledgeService.GetByQuestionAsync(request.Id);
        var knowledgeIds = relations.Select(r => r.KnowledgeId).ToList();

        if (knowledgeIds.Count == 0)
        {
            return new KnowledgeListResponse { Knowledges = { } };
        }

        var knowledges = await _knowledgeService.GetAsync(knowledgeIds);
        return new KnowledgeListResponse
        {
            Knowledges = { knowledges.Adapt<List<KnowledgeDto>>() }
        };
    }

    public override async Task<BoolResponse> LogMistakeProcess(LogMistakeProcessRequest request, ServerCallContext context)
    {
        try
        {
            await _processLogService.AddAsync(
                request.MistakeId,
                (int)request.Action,
                request.Details);
            return new BoolResponse { Success = true };
        }
        catch (Exception ex)
        {
            return new BoolResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public override async Task<ProcessLogListResponse> GetMistakeProcessHistory(IdRequest request, ServerCallContext context)
    {
        var logs = await _processLogService.GetByMistakeAsync(request.Id);
        var result = new ProcessLogListResponse();
        foreach (var log in logs)
        {
            result.Logs.Add(new ProcessLogDto
            {
                Id = log.Id,
                MistakeId = log.MistakeId,
                Action = (ProcessAction)log.Action,
                Details = log.Details ?? "",
                CreatedAt = log.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")
            });
        }
        return result;
    }

    #endregion

    #region Helpers

    private void ConvertQuestionPicturePathsToUrls(QuestionDto dto)
    {
        if (dto.PicturePaths.Count > 0)
        {
            var urls = _ossQuestionService.GetPictureUrls(dto.PicturePaths);
            dto.PicturePaths.Clear();
            dto.PicturePaths.Add(urls);
        }
    }

    private void ConvertMistakeImagePathsToUrls(MistakeDto dto)
    {
        if (dto.ImagePaths.Count > 0)
        {
            var urls = _ossMistakeService.GetImageUrls(dto.ImagePaths);
            dto.ImagePaths.Clear();
            dto.ImagePaths.Add(urls);
        }
    }

    private List<QuestionDto> ConvertQuestionPicturePathsToUrls(List<QuestionDto> dtos)
    {
        foreach (var dto in dtos)
        {
            ConvertQuestionPicturePathsToUrls(dto);
        }
        return dtos;
    }

    private List<MistakeDto> ConvertMistakeImagePathsToUrls(List<MistakeDto> dtos)
    {
        foreach (var dto in dtos)
        {
            ConvertMistakeImagePathsToUrls(dto);
        }
        return dtos;
    }

    #endregion
}
