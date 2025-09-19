using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi.Controller.Base;
using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Model;
using Qz.Infra.Database.Params;
using Qz.Infra.GrpcBase.Client;
using Qz.Infra.WebApi.Controller.Base;
using Ruoyu.App.Service.Injection;
using Ruoyu.App.Service.Roles;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Common;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study.QuestionBank;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using Ruoyu.Infrastructure.Study.Database.Tables.Question;
using ImageService = Qz.GrpcImage.Contract.Protos.ImageService.ImageServiceClient;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Authorize(Roles = RuoyuRoles.Teachers)]
public class LibraryController(IGrpcClientFactory grpcFactory) : ControllerBase
{
    private readonly ImageService _imageService
        = grpcFactory.Get<ImageService>(ServiceEnv.GrpcNames.Image);

    /// <summary>
    /// Validates grade and subject parameters
    /// </summary>
    /// <param name="grade">Grade parameter to validate</param>
    /// <param name="subject">Subject parameter to validate</param>
    /// <returns>ActionResult with validation errors or null if validation passes</returns>
    private ActionResult ValidateGradeAndSubject(int grade, int subject)
    {
        // Validate grade against system-defined grades
        var allGrades = GradeController.All();
        if (grade < 1)
        {
            return BadRequest("Grade must be greater than 0");
        }
        
        var validGrades = allGrades.Value.Select(g => g.Id).ToList();
        if (!validGrades.Contains(grade))
        {
            return BadRequest($"Grade must be one of the valid grades: {string.Join(", ", validGrades)}");
        }
        
        if (subject < 1)
        {
            return BadRequest("Subject must be greater than 0");
        }
        
        // Check if subject exists in the system
        if (!SubjectProvider.GetAll().ContainsKey(subject))
        {
            return BadRequest("Subject is not valid");
        }

        return null;
    }

    /// <summary>
    /// Validates question ID parameter
    /// </summary>
    /// <param name="id">Question ID to validate</param>
    /// <returns>ActionResult with validation errors or null if validation passes</returns>
    private ActionResult ValidateQuestionId(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("Question ID is required");
        }

        return null;
    }

    /// <summary>
    /// Validates pagination parameters
    /// </summary>
    /// <param name="pageNumber">Page number to validate</param>
    /// <param name="pageSize">Page size to validate</param>
    /// <param name="maxPageSize">Maximum page size allowed (default 30)</param>
    /// <returns>ActionResult with validation errors or null if validation passes</returns>
    private ActionResult ValidatePagination(int pageNumber, int pageSize, int maxPageSize = 30)
    {
        if (pageNumber < 1)
        {
            return BadRequest("Page number must be greater than 0");
        }
        
        if (pageSize < 1)
        {
            return BadRequest("Page size must be greater than 0");
        }
        
        if (pageSize > maxPageSize)
        {
            return BadRequest($"Page size cannot exceed {maxPageSize}");
        }

        return null;
    }

    /// <summary>
    /// Validates tag list parameters
    /// </summary>
    /// <param name="tags">Tag list to validate</param>
    /// <returns>ActionResult with validation errors or null if validation passes</returns>
    private ActionResult ValidateTags(List<KnowledgeTagDto> tags)
    {
        if (tags == null)
        {
            return BadRequest("Tags list is required");
        }
        
        if (tags.Count == 0)
        {
            return BadRequest("At least one tag must be provided");
        }

        return null;
    }

    [HttpPost("Commit")]
    public async Task<ActionResult<QuestionDto>> Commit(
        [FromBody] AddQuestionDto request, 
        [FromQuery] int grade, 
        [FromQuery] int subject)
    {
        var validationResult = ValidateGradeAndSubject(grade, subject);
        if (validationResult != null) return validationResult;
        
        if (request == null)
        {
            return BadRequest("Request body is required");
        }
        
        if (string.IsNullOrEmpty(request.Picture) && string.IsNullOrEmpty(request.Content))
        {
            return BadRequest("Either picture or content must be provided");
        }

        return await this.RunTypeAsync(this.WithMyUserId(userId =>
        {
            var entity = new QuestionService(subject, grade).Add(userId, request.ToEntity());
            return entity.ToDto(image => ThumbnailImage.Compress2M1280(image, _imageService));
        }));
    }

    [HttpPost("Query")]
    public async Task<ActionResult<PageResult<QuestionDto>>> Query(
        [FromBody] QueryQuestionDto request, 
        [FromQuery] int grade, 
        [FromQuery] int subject)
    {
        var validationResult = ValidateGradeAndSubject(grade, subject);
        if (validationResult != null) return validationResult;
        
        if (request == null)
        {
            return BadRequest("Request body is required");
        }
        
        validationResult = ValidatePagination(request.PageNumber, request.PageSize, 30);
        if (validationResult != null) return validationResult;

        return await this.RunTypeAsync(() =>
        {
            var orderBy = new OrderByCondition(QuestionTable.CreatedAt, true);
            var pageParam = new PageParam
            {
                PageSize = request.PageSize,
                PageNumber = request.PageNumber,
            };
            var dbEngine = QuestionLibraryDb.GetQuestionDb(subject, grade);
            var result = dbEngine.PageSelect<QuestionEntity>(null, orderBy, pageParam, out var totalPages, out var totalCount);
            return new PageResult<QuestionDto>
            {
                Items = result.Select(p => p.ToDto(image => ThumbnailImage.Compress05M360(image, _imageService))).ToList(),
                PageNumber = request.PageNumber,
                TotalPage = totalPages,
                TotalCount = totalCount
            };
        });
    }

    /// <summary>
    /// 给题目批量打知识点
    /// </summary>
    [HttpPost("Tag/Add/{id}")]
    public async Task<ActionResult<int>> TagKnowledge(
        [FromRoute] string id,
        [FromQuery] int grade,
        [FromQuery] int subject,
        [FromBody] List<KnowledgeTagDto> tags)
    {
        var validationResult = ValidateGradeAndSubject(grade, subject);
        if (validationResult != null) return validationResult;
        
        validationResult = ValidateQuestionId(id);
        if (validationResult != null) return validationResult;
        
        validationResult = ValidateTags(tags);
        if (validationResult != null) return validationResult;

        return await this.RunTypeAsync(() =>
        {
            var svc = new QuestionKnowledgeService(subject, grade);
            var pairs = tags.Select(t => (t.KnowledgeId, t.Weight)).ToList();
            return svc.Tag(id, pairs);
        });
    }

    /// <summary>
    /// 移除题目的所有知识点
    /// </summary>
    [HttpPost("Tag/Remove/{id}")]
    public async Task<ActionResult<bool>> RemoveAllTags(
        [FromRoute] string id,
        [FromQuery] int grade,
        [FromQuery] int subject)
    {
        var validationResult = ValidateGradeAndSubject(grade, subject);
        if (validationResult != null) return validationResult;
        
        validationResult = ValidateQuestionId(id);
        if (validationResult != null) return validationResult;

        return await this.RunTypeAsync(() =>
        {
            var svc = new QuestionKnowledgeService(subject, grade);
            return svc.RemoveAllTags(id);
        });
    }

    /// <summary>
    /// 根据题目 ID 查询关联的全部知识点
    /// </summary>
    [HttpGet("Tag/{id}")]
    public async Task<ActionResult<List<KnowledgeDto>>> GetTags(
        [FromRoute] string id,
        [FromQuery] int grade,
        [FromQuery] int subject)
    {
        var validationResult = ValidateGradeAndSubject(grade, subject);
        if (validationResult != null) return validationResult;
        
        validationResult = ValidateQuestionId(id);
        if (validationResult != null) return validationResult;

        return await this.RunTypeAsync(() =>
        {
            // 1. 取出题目-知识点关联表
            var qkService = new QuestionKnowledgeService(subject, grade);
            var qkList = qkService.GetByQuestion(id);
            if (qkList.Count == 0) return [];

            // 2. 根据 knowledgeId 批量查知识点详情
            var ids = qkList.Select(x => x.KnowledgeId).ToList();
            return KnowledgeService.Get(DbContainer.Get(), ids).Select(p => p.ToDto()).ToList();
        });
    }

    /// <summary>
    /// 根据知识点 id 分页查询题目
    /// </summary>
    [HttpGet("Tag/With/{knowledgeId}")]
    public async Task<ActionResult<PageResult<QuestionDto>>> GetQuestionsByKnowledge(
        [FromRoute] string knowledgeId,
        [FromQuery] int grade,
        [FromQuery] int subject,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        var validationResult = ValidateGradeAndSubject(grade, subject);
        if (validationResult != null) return validationResult;
        
        if (string.IsNullOrWhiteSpace(knowledgeId))
        {
            return BadRequest("Knowledge ID is required");
        }
        
        validationResult = ValidatePagination(pageNumber, pageSize, 50);
        if (validationResult != null) return validationResult;

        return await this.RunTypeAsync(() =>
        {
            var qkService = new QuestionKnowledgeService(subject, grade);
            var questionIds = qkService.GetQuestionsByTag(knowledgeId);

            if (questionIds.Count == 0)
            {
                return new PageResult<QuestionDto>
                {
                    Items = [],
                    PageNumber = pageNumber,
                    TotalPage = 0,
                    TotalCount = 0
                };
            }

            // 分页
            var totalCount = questionIds.Count;
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            var pagedIds = questionIds
                           .Skip((pageNumber - 1) * pageSize)
                           .Take(pageSize)
                           .ToList();

            // 取题目实体
            var dbEngine = QuestionLibraryDb.GetQuestionDb(subject, grade);
            var orderBy = new OrderByCondition(QuestionTable.CreatedAt, true);
            var where = new WhereConditions()
                        .In(QuestionTable.Id, pagedIds);
            var questions = dbEngine.Select<QuestionEntity>(where, orderBy);

            // 转 DTO
            var items = questions
                        .Select(q => q.ToDto(img =>
                                    ThumbnailImage.Compress2M1280(img, _imageService)))
                        .ToList();

            return new PageResult<QuestionDto>
            {
                Items = items,
                PageNumber = pageNumber,
                TotalPage = totalPages,
                TotalCount = totalCount
            };
        });
    }

    [HttpGet]
    [Authorize(Roles = RuoyuRoles.AllUser)]
    public async Task<ActionResult<QuestionDto>> Get(
        [FromQuery] int grade, 
        [FromQuery] int subject, 
        [FromQuery] string id)
    {
        var validationResult = ValidateGradeAndSubject(grade, subject);
        if (validationResult != null) return validationResult;
        
        if (string.IsNullOrEmpty(id))
        {
            return BadRequest("Question ID is required");
        }

        return await this.RunTypeAsync(() =>
        {
            var dbEngine = QuestionLibraryDb.GetQuestionDb(subject, grade);
            return dbEngine.SelectById<QuestionEntity>(id)
                .ToDto(image => 
                    ThumbnailImage.Compress2M1280(image, _imageService));
        });
    }
}