using Grpc.Core;
using Ruoyu.Study.Student.Contract.Protos;
using DomainModels = Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Common.Constants;

namespace Ruoyu.Study.Student.Service;

internal class StudentManagementGrpcServiceImpl : StudentManagementGrpcService.StudentManagementGrpcServiceBase
{
    private readonly StudentProfileDomainService _profileService;
    private readonly StudentUserMappingDomainService _mappingService;
    private readonly StudentOpenSubjectDomainService _openSubjectService;
    private readonly IUnitOfWork _unitOfWork;

    public StudentManagementGrpcServiceImpl(
        StudentProfileDomainService profileService,
        StudentUserMappingDomainService mappingService,
        StudentOpenSubjectDomainService openSubjectService,
        IUnitOfWork unitOfWork)
    {
        _profileService = profileService;
        _mappingService = mappingService;
        _openSubjectService = openSubjectService;
        _unitOfWork = unitOfWork;
    }

    public override async Task<StudentDto> CreateStudent(CreateStudentRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Name is required"));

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
}
