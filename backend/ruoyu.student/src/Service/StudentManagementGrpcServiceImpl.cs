using Grpc.Core;
using Ruoyu.Study.Student.Contract.Protos;
using DomainModels = Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

internal class StudentManagementGrpcServiceImpl : StudentManagementGrpcService.StudentManagementGrpcServiceBase
{
    private readonly StudentProfileDomainService _profileService;
    private readonly StudentUserMappingDomainService _mappingService;

    public StudentManagementGrpcServiceImpl(
        StudentProfileDomainService profileService,
        StudentUserMappingDomainService mappingService)
    {
        _profileService = profileService;
        _mappingService = mappingService;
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

    private static StudentDto ToDto(DomainModels.StudentProfileModel model) => new()
    {
        Id = model.Id.ToString(),
        Name = model.Name,
        Grade = (Grade)model.Grade,
        IdentityAccountIds = { model.UserIds },
        CreatedAt = new DateTimeOffset(model.CreatedAt).ToUnixTimeSeconds(),
        UpdatedAt = new DateTimeOffset(model.UpdatedAt).ToUnixTimeSeconds()
    };
}
