using Grpc.Core;
using Ruoyu.Study.Student.Contract.Protos;
using DomainModels = Ruoyu.Study.Student.Domain.Models;
using ProtoUploadStatus = Ruoyu.Study.Student.Contract.Protos.UploadStatus;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.Common.Oss;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// 管理端 gRPC 服务实现。所有 RPC 方法仅供 admin_portal 调用，不面向终端用户。
/// </summary>
internal class StudentManagementGrpcServiceImpl : StudentManagementGrpcService.StudentManagementGrpcServiceBase
{
    private readonly StudentProfileDomainService _profileService;
    private readonly StudentUserMappingDomainService _mappingService;
    private readonly StudentOpenSubjectDomainService _openSubjectService;
    private readonly IImageUploadRecordRepository _uploadRecordRepository;
    private readonly IImageFingerprintRepository _fingerprintRepository;
    private readonly IOssService _ossService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUploadAnalyzer _uploadAnalyzer;
    private readonly ImageUploadDomainService _uploadDomainService;

    public StudentManagementGrpcServiceImpl(
        StudentProfileDomainService profileService,
        StudentUserMappingDomainService mappingService,
        StudentOpenSubjectDomainService openSubjectService,
        IImageUploadRecordRepository uploadRecordRepository,
        IImageFingerprintRepository fingerprintRepository,
        IOssService ossService,
        IUnitOfWork unitOfWork,
        IUploadAnalyzer uploadAnalyzer,
        ImageUploadDomainService uploadDomainService)
    {
        _profileService = profileService;
        _mappingService = mappingService;
        _openSubjectService = openSubjectService;
        _uploadRecordRepository = uploadRecordRepository;
        _fingerprintRepository = fingerprintRepository;
        _ossService = ossService;
        _unitOfWork = unitOfWork;
        _uploadAnalyzer = uploadAnalyzer;
        _uploadDomainService = uploadDomainService;
    }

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

        return ToDto(model);
    }

    public override async Task<StudentDto> GetStudent(GetStudentRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || !Guid.TryParse(request.StudentId, out var studentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid student_id format"));

        var model = await _profileService.GetByIdAsync(studentId).ConfigureAwait(false);
        if (model == null)
            throw new RpcException(new Status(StatusCode.NotFound, "Student not found"));

        return ToDto(model);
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
            Items = { items.Select(ToDto) },
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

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

        return new StudentListResponse { Students = { profiles.Select(ToDto) } };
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

    public override async Task<ListOssObjectsResponse> ListOssObjects(ListOssObjectsRequest request, ServerCallContext context)
    {
        var bucket = MapOssBucket(request.Bucket);
        var prefix = string.IsNullOrWhiteSpace(request.Prefix) ? null : request.Prefix;
        var objects = await _ossService.ListObjectsWithBucketAsync(bucket, prefix).ConfigureAwait(false);

        var response = new ListOssObjectsResponse();
        foreach (var obj in objects)
        {
            response.Objects.Add(new Contract.Protos.OssObjectInfo
            {
                ObjectPath = obj.ObjectPath,
                Size = obj.Size,
                LastModified = obj.LastModified.HasValue
                    ? obj.LastModified.Value.ToUnixTimeSeconds()
                    : 0,
            });
        }
        return response;
    }

    public override async Task<GetRegisteredOssPathsResponse> GetRegisteredOssPaths(Empty request, ServerCallContext context)
    {
        var paths = await _fingerprintRepository.GetAllOssPathsAsync().ConfigureAwait(false);
        var response = new GetRegisteredOssPathsResponse();
        response.Paths.AddRange(paths);
        return response;
    }

    public override async Task<BoolResponse> DeleteOssObject(DeleteOssObjectRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ObjectPath))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "object_path is required"));

        if (request.ObjectPath.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Cannot delete objects from uploads bucket"));

        // Remove associated fingerprint data
        try
        {
            await _fingerprintRepository.RemoveByOssPathAsync(request.ObjectPath).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Fingerprint may not exist for this path; don't block OSS deletion
        }

        var deleted = await _ossService.DeleteAsync(request.ObjectPath).ConfigureAwait(false);
        return new BoolResponse { Success = deleted, ErrorMessage = deleted ? "" : "Failed to delete object" };
    }

    public override async Task<MoveOssObjectResponse> MoveOssObject(MoveOssObjectRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.SourcePath))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "source_path is required"));

        if (request.DestBucket == Contract.Protos.OssBucket.Unspecified || request.DestBucket == Contract.Protos.OssBucket.Uploads)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "dest_bucket must be Mistakes or Questions"));

        var sourcePath = request.SourcePath;
        var destPrefix = request.DestBucket switch
        {
            Contract.Protos.OssBucket.Mistakes => "mistakes",
            Contract.Protos.OssBucket.Questions => "questions",
            _ => "others"
        };

        string newPath;
        if (sourcePath.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase))
            newPath = destPrefix + sourcePath.Substring(7);
        else
            newPath = $"{destPrefix}/{sourcePath}";

        try
        {
            await _ossService.CopyObjectAsync(sourcePath, newPath).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, $"Failed to copy object: {ex.Message}"));
        }

        try
        {
            await _ossService.DeleteAsync(sourcePath).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, $"Object copied but failed to delete source: {ex.Message}"));
        }

        return new MoveOssObjectResponse { Success = true, NewPath = newPath };
    }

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
            Items = { items.Select(ToUploadRecordDto) },
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    private static StudentDto ToDto(DomainModels.StudentProfileModel model) => new()
    {
        Id = model.Id.ToString(),
        Name = model.Name,
        Grade = (Grade)model.Grade,
        IdentityAccountIds = { model.UserIds },
        CreatedAt = (long)(model.CreatedAt - DateTimeOffset.UnixEpoch).TotalSeconds,
        UpdatedAt = (long)(model.UpdatedAt - DateTimeOffset.UnixEpoch).TotalSeconds,
        IsDefault = model.IsDefault
    };

    private static UploadRecordDto ToUploadRecordDto(Domain.Models.ImageUploadRecordModel model) => new()
    {
        Id = model.Id.ToString(),
        StudentId = model.StudentId,
        Status = (ProtoUploadStatus)model.Status,
        ImagePaths = { model.ImagePaths },
        Comments = model.Comments ?? "",
        CreatedAt = model.CreatedAt == default ? string.Empty : model.CreatedAt.ToString("o"),
        UpdatedAt = model.UpdatedAt.HasValue ? model.UpdatedAt.Value.ToString("o") : string.Empty
    };

    public override async Task<BoolResponse> AdminDeleteUploadRecord(AdminDeleteUploadRecordRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        var result = await _uploadDomainService.AdminDeleteUploadRecordAsync(recordId, request.DeleteOssFiles).ConfigureAwait(false);

        return new BoolResponse { Success = result, ErrorMessage = result ? "" : "Record not found or is being processed" };
    }

    public override async Task<BoolResponse> AdminResetUploadRecordStatus(AdminResetUploadRecordStatusRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (request.TargetStatus == ProtoUploadStatus.Unspecified)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "target_status is required"));

        var result = await _uploadDomainService.AdminResetUploadRecordStatusAsync(recordId, (Domain.Services.UploadStatus)request.TargetStatus).ConfigureAwait(false);

        return new BoolResponse { Success = result, ErrorMessage = result ? "" : "Record not found" };
    }

    public override async Task<RemoveImagesFromRecordResponse> AdminRemoveImageFromRecord(AdminRemoveImageFromRecordRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (request.ImagePaths.Count == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "At least one image_path is required"));

        var result = await _uploadDomainService.AdminRemoveImagesFromRecordAsync(recordId, request.ImagePaths.ToList()).ConfigureAwait(false);

        return new RemoveImagesFromRecordResponse
        {
            Success = result.Success,
            ErrorMessage = result.ErrorMessage ?? "",
            RecordDeleted = result.RecordDeleted,
            RemainingImageCount = result.RemainingImageCount
        };
    }

    public override async Task<BoolResponse> AdminCompleteUploadReviewAsUnderReview(AdminCompleteUploadReviewRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        var result = await _uploadDomainService.AdminCompleteUploadReviewAsync(recordId).ConfigureAwait(false);

        return new BoolResponse { Success = result, ErrorMessage = result ? "" : "Record still has images, cannot complete review" };
    }

    public override async Task<AnalyzeUploadRecordResponse> AnalyzeUploadRecord(AnalyzeUploadRecordRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        var record = await _uploadRecordRepository.GetByIdAsync(recordId).ConfigureAwait(false);
        if (record == null)
            throw new RpcException(new Status(StatusCode.NotFound, "Upload record not found"));

        if (record.ImagePaths == null || record.ImagePaths.Count == 0)
            return new AnalyzeUploadRecordResponse
            {
                Success = true,
                Skipped = true,
                ErrorMessage = "该记录没有图片"
            };

        try
        {
            var analysisResult = await _uploadAnalyzer.AnalyzeAsync(record.StudentId, record.ImagePaths).ConfigureAwait(false);

            var response = new AnalyzeUploadRecordResponse
            {
                Success = true,
                Skipped = analysisResult.Skipped,
                RawResponse = analysisResult.RawResponse ?? "",
                Prompt = analysisResult.Prompt ?? "",
            };

            response.CompressedImages.AddRange(analysisResult.CompressedImages);

            foreach (var group in analysisResult.Groups)
            {
                var protoGroup = new AnalyzeImageGroup
                {
                    Subject = group.Subject,
                    Grade = group.Grade,
                    Description = group.Description ?? "",
                };
                protoGroup.ImageIndices.AddRange(group.ImageIndices);
                response.Groups.Add(protoGroup);
            }

            return response;
        }
        catch (Exception ex)
        {
            return new AnalyzeUploadRecordResponse
            {
                Success = false,
                ErrorMessage = ex.Message,
            };
        }
    }

    private static Common.Oss.OssBucket MapOssBucket(Contract.Protos.OssBucket bucket) => bucket switch
    {
        Contract.Protos.OssBucket.Mistakes => Common.Oss.OssBucket.Mistakes,
        Contract.Protos.OssBucket.Uploads => Common.Oss.OssBucket.Uploads,
        Contract.Protos.OssBucket.Questions => Common.Oss.OssBucket.Questions,
        _ => Common.Oss.OssBucket.Uploads
    };
}
