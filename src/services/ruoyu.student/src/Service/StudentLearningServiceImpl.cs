using Grpc.Core;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Contract.Protos;
using DomainModels = Ruoyu.Study.Student.Domain.Models;
using ProtoUploadStatus = Ruoyu.Study.Student.Contract.Protos.UploadStatus;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.Common.Oss;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// 通用 gRPC 服务实现。RPC 方法面向 user_portal、teacher_portal、admin_portal 和 mistake 服务调用。
/// </summary>
internal class StudentLearningServiceImpl : StudentLearningGrpcService.StudentLearningGrpcServiceBase
{
    private readonly ImageUploadDomainService _imageUploadService;
    private readonly StudentProfileDomainService _profileService;
    private readonly StudentUserMappingDomainService _mappingService;
    private readonly StudentOpenSubjectDomainService _openSubjectService;
    private readonly IImageUploadRecordRepository _uploadRecordRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IOssService _ossService;
    private readonly ILogger<StudentLearningServiceImpl> _logger;

    public StudentLearningServiceImpl(
        ImageUploadDomainService imageUploadService,
        StudentProfileDomainService profileService,
        StudentUserMappingDomainService mappingService,
        StudentOpenSubjectDomainService openSubjectService,
        IImageUploadRecordRepository uploadRecordRepository,
        IUnitOfWork unitOfWork,
        IOssService ossService,
        ILogger<StudentLearningServiceImpl> logger)
    {
        _imageUploadService = imageUploadService;
        _profileService = profileService;
        _mappingService = mappingService;
        _openSubjectService = openSubjectService;
        _uploadRecordRepository = uploadRecordRepository;
        _unitOfWork = unitOfWork;
        _ossService = ossService;
        _logger = logger;
    }

    // ========== Student CRUD ==========

    public override async Task<StudentDto> CreateStudent(CreateStudentRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Name is required"));

        if (request.Name.Trim().Length > 100)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Name must not exceed 100 characters"));

        if (request.Grade == Grade.Unspecified)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Grade is required"));

        if (request.IdentityAccountIds.Count == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "At least one Identity Account ID is required"));

        var invalidIds = request.IdentityAccountIds.Where(id => !Guid.TryParse(id, out _)).ToList();
        if (invalidIds.Count > 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, $"Invalid Identity Account IDs: {string.Join(", ", invalidIds)}"));

        var model = await _profileService.CreateAsync(
            request.Name.Trim(),
            (DomainModels.Grade)request.Grade,
            request.IdentityAccountIds.ToList()).ConfigureAwait(false);

        return ToStudentDto(model);
    }

    public override async Task<StudentDto> GetStudent(GetStudentRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid student_id format"));

        var model = await _profileService.GetByIdAsync(studentId).ConfigureAwait(false);
        if (model == null)
            throw new RpcException(new Status(StatusCode.NotFound, "Student not found"));

        return ToStudentDto(model);
    }

    public override async Task<BoolResponse> UpdateStudent(UpdateStudentRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid student_id format"));

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Name is required"));

        if (request.Name.Trim().Length > 100)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Name must not exceed 100 characters"));

        if (request.Grade == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Grade is required"));

        List<string>? userIds = null;
        if (request.IdentityAccountIds.Count > 0)
        {
            var invalidIds = request.IdentityAccountIds.Where(id => !Guid.TryParse(id, out _)).ToList();
            if (invalidIds.Count > 0)
                throw new RpcException(new Status(StatusCode.InvalidArgument, $"Invalid Identity Account IDs: {string.Join(", ", invalidIds)}"));
            userIds = request.IdentityAccountIds.ToList();
        }

        var result = await _profileService.UpdateAsync(studentId, request.Name.Trim(), (DomainModels.Grade)request.Grade, userIds).ConfigureAwait(false);

        return new BoolResponse { Success = result, ErrorMessage = result ? "" : "Student not found" };
    }

    public override async Task<BoolResponse> DeleteStudent(DeleteStudentRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid student_id format"));

        var result = await _profileService.DeleteAsync(studentId).ConfigureAwait(false);

        return new BoolResponse { Success = result, ErrorMessage = result ? "" : "Student not found" };
    }

    public override async Task<PagedStudentResponse> ListStudents(ListStudentsRequest request, ServerCallContext context)
    {
        var page = Math.Max(request.Page, 1);
        var pageSize = Math.Clamp(request.PageSize > 0 ? request.PageSize : 20, 1, 100);

        var nameFilter = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name;
        DomainModels.Grade? gradeFilter = request.Grade != Grade.Unspecified ? (DomainModels.Grade)request.Grade : null;

        var (items, totalCount) = await _profileService.ListAsync(nameFilter, gradeFilter, page, pageSize).ConfigureAwait(false);

        return new PagedStudentResponse
        {
            Items = { items.Select(ToStudentDto) },
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    // ========== User Account Management ==========

    public override async Task<AccountListResponse> GetIdentityAccountsByStudentId(GetAccountsByStudentIdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid student_id format"));

        var accountIds = await _mappingService.GetUserIdsByStudentIdAsync(studentId).ConfigureAwait(false);

        return new AccountListResponse { AccountIds = { accountIds } };
    }

    public override async Task<BoolResponse> LinkIdentityAccountToStudent(LinkAccountRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid student_id format"));

        if (string.IsNullOrWhiteSpace(request.IdentityAccountId) || !Guid.TryParse(request.IdentityAccountId, out _))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid identity_account_id format"));

        var result = await _mappingService.LinkUserAsync(studentId, request.IdentityAccountId).ConfigureAwait(false);

        return new BoolResponse { Success = result, ErrorMessage = result ? "" : "Student not found or account already linked" };
    }

    public override async Task<BoolResponse> UnlinkIdentityAccountFromStudent(UnlinkAccountRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid student_id format"));

        if (string.IsNullOrWhiteSpace(request.AccountId) || !Guid.TryParse(request.AccountId, out _))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid account_id format"));

        var result = await _mappingService.UnlinkUserAsync(studentId, request.AccountId).ConfigureAwait(false);

        return new BoolResponse { Success = result, ErrorMessage = result ? "" : "Student/mapping not found, or student must have at least one linked account" };
    }

    public override async Task<StudentListResponse> GetStudentsByIdentityAccountId(GetStudentsByAccountIdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.AccountId) || !Guid.TryParse(request.AccountId, out _))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid account_id format"));

        var profiles = await _mappingService.GetStudentsByUserIdAsync(request.AccountId).ConfigureAwait(false);

        return new StudentListResponse { Students = { profiles.Select(ToStudentDto) } };
    }

    public override async Task<BoolResponse> SetDefaultStudent(SetDefaultStudentRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid student_id format"));

        if (string.IsNullOrWhiteSpace(request.IdentityAccountId) || !Guid.TryParse(request.IdentityAccountId, out _))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid identity_account_id format"));

        var result = await _mappingService.SetDefaultStudentAsync(studentId, request.IdentityAccountId).ConfigureAwait(false);

        return new BoolResponse { Success = result, ErrorMessage = result ? "" : "Student-user mapping not found" };
    }

    // ========== Open Subjects Management ==========

    public override async Task<OpenSubjectsResponse> GetStudentOpenSubjects(GetStudentOpenSubjectsRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid student_id format"));

        List<DomainModels.StudentOpenSubjectModel> subjects;
        if (request.ActiveOnly)
        {
            subjects = await _openSubjectService.GetActiveSubjectsAsync(studentId).ConfigureAwait(false);
        }
        else
        {
            subjects = await _openSubjectService.GetAllSubjectsAsync(studentId).ConfigureAwait(false);
        }

        var currentDate = DateOnly.FromDateTime(DateTimeOffset.UtcNow.UtcDateTime);
        return new OpenSubjectsResponse
        {
            Subjects = { subjects.Select(s => new OpenSubjectDto
            {
                Id = s.Id.ToString(),
                Subject = s.Subject,
                OpenStartDate = s.OpenStartDate.ToString(SubjectConstants.DateFormat),
                OpenEndDate = s.OpenEndDate?.ToString(SubjectConstants.DateFormat) ?? "",
                IsActive = s.IsActiveOn(currentDate)
            }).ToList() }
        };
    }

    public override async Task<BoolResponse> SetStudentOpenSubjects(SetOpenSubjectsRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid student_id format"));

        if (request.Subjects.Count == 0)
        {
            await _openSubjectService.ClearStudentSubjectsAsync(studentId).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync().ConfigureAwait(false);
            return new BoolResponse { Success = true };
        }

        var parsedSubjects = new List<(int subject, DateOnly startDate, DateOnly? endDate)>();
        foreach (var item in request.Subjects)
        {
            if (item.Subject < 1 || item.Subject > 9)
                throw new RpcException(new Status(StatusCode.InvalidArgument, $"Invalid subject value: {item.Subject}"));

            if (!DateOnly.TryParse(item.OpenStartDate, out var startDate))
                throw new RpcException(new Status(StatusCode.InvalidArgument, $"Invalid start date: {item.OpenStartDate}"));

            DateOnly? endDate = null;
            if (!string.IsNullOrEmpty(item.OpenEndDate))
            {
                if (!DateOnly.TryParse(item.OpenEndDate, out var parsed))
                    throw new RpcException(new Status(StatusCode.InvalidArgument, $"Invalid end date: {item.OpenEndDate}"));
                endDate = parsed;
            }

            if (endDate.HasValue && endDate < startDate)
                throw new RpcException(new Status(StatusCode.InvalidArgument, "End date cannot be before start date"));

            parsedSubjects.Add((item.Subject, startDate, endDate));
        }

        await _openSubjectService.SetStudentSubjectsAsync(studentId, parsedSubjects).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync().ConfigureAwait(false);

        return new BoolResponse { Success = true };
    }

    public override Task<AvailableSubjectsResponse> GetAvailableSubjects(Empty request, ServerCallContext context)
    {
        var subjects = new AvailableSubjectsResponse
        {
            Subjects =
            {
                new SubjectOption { Value = 1, Name = "CHINESE", DisplayName = "语文" },
                new SubjectOption { Value = 2, Name = "MATHEMATICS", DisplayName = "数学" },
                new SubjectOption { Value = 3, Name = "ENGLISH", DisplayName = "英语" },
                new SubjectOption { Value = 4, Name = "PHYSICS", DisplayName = "物理" },
                new SubjectOption { Value = 5, Name = "CHEMISTRY", DisplayName = "化学" },
                new SubjectOption { Value = 6, Name = "BIOLOGY", DisplayName = "生物" },
                new SubjectOption { Value = 7, Name = "HISTORY", DisplayName = "历史" },
                new SubjectOption { Value = 8, Name = "GEOGRAPHY", DisplayName = "地理" },
                new SubjectOption { Value = 9, Name = "POLITICS", DisplayName = "政治" }
            }
        };
        return Task.FromResult(subjects);
    }

    // ========== Image Upload ==========

    public override async Task<UploadImagesResponse> UploadImages(UploadImagesRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        if (request.Images.Count == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "At least one image is required"));

        var record = new DomainModels.ImageUploadRecordModel
        {
            StudentId = request.StudentId,
            Comments = request.Comments
        };

        var images = request.Images.Select(b => b.ToByteArray()).ToList();

        var result = await _imageUploadService.UploadImagesAsync(record, images).ConfigureAwait(false);

        return BuildUploadImagesResponse(result);
    }

    public override async Task<UploadImagesResponse> UploadImagesByPaths(UploadImagesByPathsRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        if (request.StagingPaths.Count == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "At least one staging path is required"));

        var record = new DomainModels.ImageUploadRecordModel
        {
            StudentId = request.StudentId,
            Comments = request.Comments
        };

        var stagingPaths = request.StagingPaths.ToList();

        var result = await _imageUploadService.UploadImagesFromStagingAsync(record, stagingPaths).ConfigureAwait(false);

        return BuildUploadImagesResponse(result);
    }

    private static UploadImagesResponse BuildUploadImagesResponse(UploadImagesResult result)
    {
        var response = new UploadImagesResponse
        {
            Success = result.Success
        };

        if (result.Success && result.Record != null)
        {
            response.Record = MapToUploadRecordDto(result.Record);
        }

        foreach (var dup in result.Duplicates)
        {
            response.Duplicates.Add(new Contract.Protos.DuplicateImageInfo
            {
                ImageIndex = dup.ImageIndex,
                UploadRecordId = dup.UploadRecordId.ToString(),
                CreatedAt = dup.CreatedAt == DateTimeOffset.MinValue ? string.Empty : dup.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")
            });
        }

        return response;
    }

    public override async Task<UploadRecordDto> GetUploadRecord(GetUploadRecordRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var record = await _imageUploadService.GetUploadRecordAsync(recordId, request.StudentId).ConfigureAwait(false);
        if (record == null)
            throw new RpcException(new Status(StatusCode.NotFound, "Upload record not found"));

        return MapToUploadRecordDto(record);
    }

    public override async Task<UploadRecordsPageResult> GetUploadRecords(GetUploadRecordsRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var (items, totalCount) = await _imageUploadService.GetUploadRecordsAsync(
            request.StudentId,
            (int)request.Status,
            request.Page,
            request.PageSize).ConfigureAwait(false);

        var result = new UploadRecordsPageResult
        {
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
        result.Items.AddRange(items.Select(MapToUploadRecordDto));
        return result;
    }

    public override async Task<BoolResponse> DeleteUploadRecord(DeleteUploadRecordRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var success = await _imageUploadService.DeleteUploadRecordAsync(recordId, request.StudentId, request.DeleteOssFiles).ConfigureAwait(false);

        return new BoolResponse
        {
            Success = success,
            ErrorMessage = success ? "" : "Upload record not found or currently processing"
        };
    }

    public override async Task<BoolResponse> MarkUploadRecordUnderReview(MarkUploadRecordUnderReviewRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var success = await _imageUploadService.MarkUploadRecordUnderReviewAsync(recordId, request.StudentId).ConfigureAwait(false);

        return new BoolResponse
        {
            Success = success,
            ErrorMessage = success ? "" : "Upload record not found"
        };
    }

    public override async Task<RemoveImageFromRecordResponse> RemoveImageFromRecord(RemoveImageFromRecordRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        if (request.ImageIndex < 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Image index must be non-negative"));

        var result = await _imageUploadService.RemoveImageFromRecordAsync(recordId, request.StudentId, request.ImageIndex).ConfigureAwait(false);

        return new RemoveImageFromRecordResponse
        {
            Success = result.Success,
            Message = result.Message ?? "",
            RecordDeleted = result.RecordDeleted,
            RemainingImageCount = result.RemainingImageCount,
        };
    }

    public override async Task<CheckImagesExistResponse> CheckImagesExist(CheckImagesExistRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        if (request.ImageHashes.Count == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "At least one image hash is required"));

        var results = await _imageUploadService.CheckImagesExistAsync(request.StudentId, request.ImageHashes.ToList()).ConfigureAwait(false);

        var response = new CheckImagesExistResponse();
        foreach (var r in results)
        {
            response.Items.Add(new ImageExistenceInfo
            {
                ImageIndex = r.ImageIndex,
                Exists = r.Exists,
                UploadRecordId = r.UploadRecordId.ToString(),
                CreatedAt = r.CreatedAt == DateTimeOffset.MinValue ? string.Empty : r.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")
            });
        }
        return response;
    }

    public override async Task<UploadImagesResponse> CreateReturnedRecord(CreateReturnedRecordRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        if (request.ImagePaths.Count == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "At least one image path is required"));

        var result = await _imageUploadService.CreateReturnedRecordAsync(
            request.StudentId,
            request.ImagePaths.ToList(),
            request.Comments).ConfigureAwait(false);

        return BuildUploadImagesResponse(result);
    }

    public override async Task<BoolResponse> ResetUploadRecordStatus(ResetUploadRecordStatusRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var targetStatus = (Domain.Services.UploadStatus)request.TargetStatus;
        var success = await _imageUploadService.ResetUploadRecordStatusAsync(
            recordId, request.StudentId, targetStatus).ConfigureAwait(false);

        return new BoolResponse
        {
            Success = success,
            ErrorMessage = success ? "" : "Upload record not found"
        };
    }

    public override async Task<RemoveImagesFromRecordResponse> RemoveImagesFromRecord(RemoveImagesFromRecordRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var imagePathsToRemove = request.ImagePaths.ToList();
        var result = await _imageUploadService.RemoveImagesFromRecordAsync(recordId, request.StudentId, imagePathsToRemove).ConfigureAwait(false);

        return new RemoveImagesFromRecordResponse
        {
            Success = result.Success,
            ErrorMessage = result.ErrorMessage ?? "",
            RecordDeleted = result.RecordDeleted,
            RemainingImageCount = result.RemainingImageCount
        };
    }

    public override async Task<BoolResponse> MarkUploadRecordAsReturned(MarkUploadRecordAsReturnedRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var success = await _imageUploadService.MarkUploadRecordAsReturnedAsync(
            recordId, request.StudentId, request.Comments).ConfigureAwait(false);

        return new BoolResponse
        {
            Success = success,
            ErrorMessage = success ? "" : "Upload record not found or cannot be returned"
        };
    }

    public override async Task<BoolResponse> DeleteUploadRecordAfterReview(DeleteUploadRecordAfterReviewRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var success = await _imageUploadService.DeleteUploadRecordAfterReviewAsync(
            recordId, request.StudentId).ConfigureAwait(false);

        return new BoolResponse
        {
            Success = success,
            ErrorMessage = success ? "" : "Upload record not found"
        };
    }

    public override async Task<AppendImagesToRecordResponse> AppendImagesToRecord(AppendImagesToRecordRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        if (request.StagingPaths.Count == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "At least one staging path is required"));

        var result = await _imageUploadService.AppendImagesToRecordAsync(
            recordId,
            request.StudentId,
            request.StagingPaths.ToList()).ConfigureAwait(false);

        var response = new AppendImagesToRecordResponse
        {
            Success = result.Success,
            ErrorMessage = result.Success ? string.Empty : "追加图片失败"
        };

        if (result.Success && result.Record != null)
        {
            response.Record = MapToUploadRecordDto(result.Record);
        }

        foreach (var dup in result.Duplicates)
        {
            response.Duplicates.Add(new Contract.Protos.DuplicateImageInfo
            {
                ImageIndex = dup.ImageIndex,
                UploadRecordId = dup.UploadRecordId.ToString(),
                CreatedAt = dup.CreatedAt == DateTimeOffset.MinValue ? string.Empty : dup.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")
            });
        }

        return response;
    }

    public override async Task<BoolResponse> RotateUploadImage(RotateUploadImageRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var success = await _imageUploadService.RotateUploadImageAsync(recordId, request.StudentId, request.ImageIndex, request.Rotation).ConfigureAwait(false);

        return new BoolResponse
        {
            Success = success,
            ErrorMessage = success ? "" : "Failed to rotate image"
        };
    }

    // ========== GetAllUploadRecords（支持无 studentId 的分页查询） ==========

    public override async Task<UploadRecordsPageResult> GetAllUploadRecords(GetAllUploadRecordsRequest request, ServerCallContext context)
    {
        var page = Math.Max(request.Page, 1);
        var pageSize = Math.Clamp(request.PageSize > 0 ? request.PageSize : 20, 1, 100);

        var studentIdFilter = string.IsNullOrWhiteSpace(request.StudentId) ? null : request.StudentId;
        var statusFilter = request.Status != ProtoUploadStatus.Unspecified ? (int)request.Status : -1;

        List<DomainModels.ImageUploadRecordModel> items;
        int totalCount;

        if (studentIdFilter != null)
        {
            (items, totalCount) = await _uploadRecordRepository.GetListAsync(studentIdFilter, statusFilter, page, pageSize).ConfigureAwait(false);
        }
        else
        {
            items = new List<DomainModels.ImageUploadRecordModel>();
            totalCount = 0;

            var allStudents = await _profileService.ListAsync(null, null, 1, 1000).ConfigureAwait(false);
            foreach (var student in allStudents.Items)
            {
                var (studentItems, studentTotal) = await _uploadRecordRepository.GetListAsync(student.Id.ToString(), statusFilter, 1, 1000).ConfigureAwait(false);
                items.AddRange(studentItems);
                totalCount += studentTotal;
            }

            items = items.OrderByDescending(r => r.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToList();
        }

        return new UploadRecordsPageResult
        {
            Items = { items.Select(MapToUploadRecordDto) },
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    // ========== OSS 代理接口实现 ==========

    public override async Task<StageImageResponse> StageImage(StageImageRequest request, ServerCallContext context)
    {
        if (request.ImageData.IsEmpty)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Image data is required"));

        var contentType = string.IsNullOrWhiteSpace(request.ContentType) ? "image/jpeg" : request.ContentType;
        var partId = Guid.NewGuid().ToString("N");

        try
        {
            using var stream = new MemoryStream(request.ImageData.ToByteArray());
            var stagingPath = await _ossService.UploadAsync(
                stream, "upload.jpg", contentType, Common.Oss.OssBucket.Uploads, $"staging/{partId}").ConfigureAwait(false);

            _logger.LogDebug("StageImage: saved to {Path}, size={Size}", stagingPath, request.ImageData.Length);

            return new StageImageResponse
            {
                Success = true,
                StagingPath = stagingPath
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "StageImage: failed to upload staging image");
            return new StageImageResponse
            {
                Success = false,
                ErrorMessage = $"暂存上传失败: {ex.Message}"
            };
        }
    }

    public override async Task<PresignedUrlResponse> GetPresignedUrl(GetPresignedUrlRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ObjectPath))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "object_path is required"));

        var expirySeconds = request.ExpirySeconds > 0 ? request.ExpirySeconds : 3600;
        var size = string.IsNullOrWhiteSpace(request.Size) ? "full" : request.Size.ToLowerInvariant();

        try
        {
            var exists = await _ossService.ObjectExistsAsync(request.ObjectPath).ConfigureAwait(false);
            if (!exists)
                throw new RpcException(new Status(StatusCode.NotFound, $"Object not found: {request.ObjectPath}"));

            // 原图请求：直接返回
            if (size == "full")
            {
                var url = await _ossService.GetPresignedUrlAsync(request.ObjectPath, expirySeconds).ConfigureAwait(false);
                return new PresignedUrlResponse { Url = url, ExpirySeconds = expirySeconds };
            }

            // 缩略图请求：检查缓存 → 生成 → 返回
            var thumbnailRelativePath = GetThumbnailPath(request.ObjectPath, size);
            var fullThumbnailPath = $"uploads/{thumbnailRelativePath}";

            if (await _ossService.ObjectExistsAsync(fullThumbnailPath).ConfigureAwait(false))
            {
                // 缓存命中
                var cachedUrl = await _ossService.GetPresignedUrlAsync(fullThumbnailPath, expirySeconds).ConfigureAwait(false);
                return new PresignedUrlResponse { Url = cachedUrl, ExpirySeconds = expirySeconds };
            }

            // 缓存未命中：生成缩略图
            try
            {
                var maxPixel = size switch
                {
                    "medium" => 800,
                    "small" => 400,
                    "thumbnail" => 200,
                    _ => 800
                };

                using var originalStream = await _ossService.DownloadAsync(request.ObjectPath).ConfigureAwait(false);
                using var image = await Image.LoadAsync(originalStream).ConfigureAwait(false);

                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Size = new Size(maxPixel, maxPixel),
                    Mode = ResizeMode.Max
                }));

                using var thumbnailStream = new MemoryStream();
                await image.SaveAsJpegAsync(thumbnailStream).ConfigureAwait(false);
                thumbnailStream.Position = 0;

                // 上传缩略图到 OSS：folder 为 thumbnails/...（不含 bucket 前缀），UploadAsync 会自动加 uploads/ 前缀
                var thumbnailFileName = Path.GetFileName(thumbnailRelativePath);
                var thumbnailFolder = Path.GetDirectoryName(thumbnailRelativePath)?.Replace("\\", "/");

                await _ossService.UploadAsync(thumbnailStream, thumbnailFileName, "image/jpeg", OssBucket.Uploads, thumbnailFolder).ConfigureAwait(false);

                var thumbnailUrl = await _ossService.GetPresignedUrlAsync(fullThumbnailPath, expirySeconds).ConfigureAwait(false);
                return new PresignedUrlResponse { Url = thumbnailUrl, ExpirySeconds = expirySeconds };
            }
            catch (Exception thumbEx)
            {
                // 缩略图生成失败：降级返回原图
                _logger.LogWarning(thumbEx, "GetPresignedUrl: thumbnail generation failed for {Path}, size={Size}, falling back to original", request.ObjectPath, size);
                var fallbackUrl = await _ossService.GetPresignedUrlAsync(request.ObjectPath, expirySeconds).ConfigureAwait(false);
                return new PresignedUrlResponse { Url = fallbackUrl, ExpirySeconds = expirySeconds };
            }
        }
        catch (RpcException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetPresignedUrl: failed for path {Path}", request.ObjectPath);
            throw new RpcException(new Status(StatusCode.Internal, $"Failed to generate presigned URL: {ex.Message}"));
        }
    }

    /// <summary>
    /// 计算缩略图存储路径（相对于 bucket 前缀）：thumbnails/{原路径去掉前缀}_{size}.jpg
    /// 示例：uploads/2025/06/14/abc/image.jpg → thumbnails/2025/06/14/abc/image_small.jpg
    /// 完整 OSS 路径为 uploads/thumbnails/2025/06/14/abc/image_small.jpg
    /// </summary>
    private static string GetThumbnailPath(string objectPath, string size)
    {
        // 去掉前缀 (uploads/ 或 mistakes/ 等)
        var pathWithoutPrefix = objectPath;
        var slashIndex = objectPath.IndexOf('/');
        if (slashIndex > 0)
            pathWithoutPrefix = objectPath[(slashIndex + 1)..];

        // 去掉原始扩展名，加 _{size}.jpg
        var ext = Path.GetExtension(pathWithoutPrefix);
        var pathWithoutExt = pathWithoutPrefix[..^ext.Length];

        return $"thumbnails/{pathWithoutExt}_{size}.jpg";
    }

    public override async Task<MigrateImagesToMistakeResponse> MigrateImagesToMistake(MigrateImagesToMistakeRequest request, ServerCallContext context)
    {
        if (request.SourcePaths.Count == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "At least one source path is required"));

        var response = new MigrateImagesToMistakeResponse();

        foreach (var sourcePath in request.SourcePaths)
        {
            if (!sourcePath.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase))
            {
                response.Results.Add(new MigrateImageResult
                {
                    SourcePath = sourcePath,
                    Success = false,
                    ErrorMessage = "Source path must start with uploads/"
                });
                continue;
            }

            var newPath = "mistakes" + sourcePath.Substring("uploads".Length);

            try
            {
                await _ossService.CopyObjectAsync(sourcePath, newPath).ConfigureAwait(false);

                try
                {
                    await _ossService.DeleteAsync(sourcePath).ConfigureAwait(false);
                }
                catch (Exception delEx)
                {
                    _logger.LogWarning(delEx, "MigrateImagesToMistake: Failed to delete source {Path} after copy, but copy succeeded", sourcePath);
                }

                _logger.LogDebug("MigrateImagesToMistake: Migrated {OldPath} -> {NewPath}", sourcePath, newPath);

                response.Results.Add(new MigrateImageResult
                {
                    SourcePath = sourcePath,
                    NewPath = newPath,
                    Success = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "MigrateImagesToMistake: Failed to migrate {Path}", sourcePath);
                response.Results.Add(new MigrateImageResult
                {
                    SourcePath = sourcePath,
                    NewPath = newPath,
                    Success = false,
                    ErrorMessage = ex.Message
                });
            }
        }

        return response;
    }

    // ========== Private Helpers ==========

    private static StudentDto ToStudentDto(DomainModels.StudentProfileModel model) => new()
    {
        Id = model.Id.ToString(),
        Name = model.Name,
        Grade = (Grade)model.Grade,
        IdentityAccountIds = { model.UserIds },
        CreatedAt = (long)(model.CreatedAt - DateTimeOffset.UnixEpoch).TotalSeconds,
        UpdatedAt = (long)(model.UpdatedAt - DateTimeOffset.UnixEpoch).TotalSeconds,
        IsDefault = model.IsDefault
    };

    private static UploadRecordDto MapToUploadRecordDto(DomainModels.ImageUploadRecordModel record)
    {
        return new UploadRecordDto
        {
            Id = record.Id.ToString(),
            StudentId = record.StudentId,
            Status = (Contract.Protos.UploadStatus)record.Status,
            ImagePaths = { record.ImagePaths },
            ImageRotations = { record.ImageRotations },
            Comments = record.Comments ?? string.Empty,
            CreatedAt = record.CreatedAt == DateTimeOffset.MinValue ? string.Empty : record.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
            UpdatedAt = record.UpdatedAt.HasValue ? record.UpdatedAt.Value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'") : string.Empty
        };
    }
}
