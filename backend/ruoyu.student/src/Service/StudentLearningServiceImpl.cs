using Grpc.Core;
using Mapster;
using Ruoyu.Study.Student.Contract.Protos;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

internal class StudentLearningServiceImpl : StudentLearningGrpcService.StudentLearningGrpcServiceBase
{
    private readonly StudentProfileDomainService _profileService;
    private readonly StudentUserMappingDomainService _mappingService;
    private readonly CheckInDomainService _checkInService;

    public StudentLearningServiceImpl(
        StudentProfileDomainService profileService,
        StudentUserMappingDomainService mappingService,
        CheckInDomainService checkInService)
    {
        _profileService = profileService;
        _mappingService = mappingService;
        _checkInService = checkInService;
    }

    public override async Task<StudentProfileDto> CreateStudentProfile(CreateStudentProfileRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Name is required"));

        if (request.UserIds.Count == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "At least one user ID is required"));

        var model = await _profileService.CreateAsync(request.Name, request.Grade, request.UserIds.ToList()).ConfigureAwait(false);
        return model.Adapt<StudentProfileDto>();
    }

    public override async Task<BoolResponse> UpdateStudentProfile(UpdateStudentProfileRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var userIds = request.UserIds.Count > 0 ? request.UserIds.ToList() : null;
        var result = await _profileService.UpdateAsync(Guid.Parse(request.StudentId), request.Name, request.Grade, userIds).ConfigureAwait(false);
        return new BoolResponse { Success = result };
    }

    public override async Task<StudentProfileDto> GetStudentProfile(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        var result = await _profileService.GetByIdAsync(Guid.Parse(request.Id)).ConfigureAwait(false);
        if (result == null)
            throw new RpcException(new Status(StatusCode.NotFound, "Student not found"));

        return result.Adapt<StudentProfileDto>();
    }

    public override async Task<BoolResponse> DeleteStudentProfile(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        var result = await _profileService.DeleteAsync(Guid.Parse(request.Id)).ConfigureAwait(false);
        return new BoolResponse { Success = result };
    }

    public override async Task<ListStudentProfilesResponse> ListStudentProfiles(ListStudentProfilesRequest request, ServerCallContext context)
    {
        int? gradeFilter = request.GradeFilter > 0 ? request.GradeFilter : null;
        var page = request.Page > 0 ? request.Page : 1;
        var pageSize = request.PageSize > 0 ? request.PageSize : 20;

        var (items, totalCount) = await _profileService.ListAsync(
            string.IsNullOrWhiteSpace(request.NameFilter) ? null : request.NameFilter,
            gradeFilter,
            page,
            pageSize).ConfigureAwait(false);

        var response = new ListStudentProfilesResponse
        {
            TotalCount = totalCount,
            TotalPage = (int)Math.Ceiling((double)totalCount / pageSize),
            CurrentPage = page
        };

        response.Profiles.AddRange(items.Select(p => p.Adapt<StudentProfileDto>()));
        return response;
    }

    public override Task<StudentLevelResponse> GetStudentLevel(GetStudentLevelRequest request, ServerCallContext context)
    {
        var level = request.Score switch
        {
            >= 120 => Contract.Protos.StudentLevel.High,
            >= 90 => Contract.Protos.StudentLevel.Medium,
            _ => Contract.Protos.StudentLevel.Low
        };

        var levelName = level switch
        {
            Contract.Protos.StudentLevel.Low => "Low",
            Contract.Protos.StudentLevel.Medium => "Medium",
            Contract.Protos.StudentLevel.High => "High",
            _ => "Unknown"
        };

        return Task.FromResult(new StudentLevelResponse
        {
            Level = level,
            LevelName = levelName
        });
    }

    public override async Task<BoolResponse> LinkUserToStudent(LinkUserToStudentRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        if (string.IsNullOrWhiteSpace(request.UserId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "UserId is required"));

        var result = await _mappingService.LinkUserAsync(Guid.Parse(request.StudentId), request.UserId).ConfigureAwait(false);
        return new BoolResponse { Success = result };
    }

    public override async Task<BoolResponse> UnlinkUserFromStudent(UnlinkUserFromStudentRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        if (string.IsNullOrWhiteSpace(request.UserId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "UserId is required"));

        var result = await _mappingService.UnlinkUserAsync(Guid.Parse(request.StudentId), request.UserId).ConfigureAwait(false);
        if (!result)
            throw new RpcException(new Status(StatusCode.FailedPrecondition, "Cannot unlink: student must have at least one user, or mapping does not exist"));

        return new BoolResponse { Success = true };
    }

    public override async Task<StudentProfileListDto> GetStudentsByUserId(GetStudentsByUserIdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "UserId is required"));

        var profiles = await _mappingService.GetStudentsByUserIdAsync(request.UserId).ConfigureAwait(false);
        return new StudentProfileListDto
        {
            Profiles = { profiles.Select(p => p.Adapt<StudentProfileDto>()) }
        };
    }

    public override async Task<UserIdListResponse> GetUsersByStudentId(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        var userIds = await _mappingService.GetUserIdsByStudentIdAsync(Guid.Parse(request.Id)).ConfigureAwait(false);
        return new UserIdListResponse { UserIds = { userIds } };
    }

    public override async Task<DailyCheckInDto> CreateDailyCheckIn(CreateDailyCheckInRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        DateTime? date = null;
        if (!string.IsNullOrEmpty(request.Date))
            date = DateTime.Parse(request.Date);

        var checkIn = await _checkInService.CreateDailyCheckInAsync(request.StudentId, date).ConfigureAwait(false);
        var (ci, items) = await _checkInService.GetCheckInDetailAsync(checkIn.Id).ConfigureAwait(false);

        return new DailyCheckInDto
        {
            CheckInId = checkIn.Id.ToString(),
            StudentId = checkIn.StudentId,
            Date = checkIn.Date,
            IsCompleted = checkIn.IsCompleted,
            CreatedAt = checkIn.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"),
            Items = { items.Select(i => new CheckInItem
            {
                ItemId = i.Id.ToString(),
                Type = (Contract.Protos.CheckInItemType)i.Type,
                IsCompleted = i.IsCompleted,
                CompletedAt = i.CompletedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? ""
            })}
        };
    }

    public override async Task<BoolResponse> CompleteCheckIn(CompleteCheckInRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.CheckInId) || string.IsNullOrWhiteSpace(request.ItemId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "CheckInId and ItemId are required"));

        var result = await _checkInService.CompleteCheckInAsync(
            Guid.Parse(request.CheckInId), Guid.Parse(request.ItemId)).ConfigureAwait(false);

        return new BoolResponse { Success = result };
    }

    public override async Task<ConsecutiveDaysResponse> GetConsecutiveDays(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        var (consecutive, total, longest) = await _checkInService.GetConsecutiveDaysAsync(request.Id).ConfigureAwait(false);

        return new ConsecutiveDaysResponse
        {
            ConsecutiveDays = consecutive,
            TotalCheckIns = total,
            LongestStreak = longest
        };
    }

    public override async Task<CheckInCalendarResponse> GetCheckInCalendar(GetCheckInCalendarRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var days = await _checkInService.GetCheckInCalendarAsync(request.StudentId, request.Year, request.Month).ConfigureAwait(false);

        return new CheckInCalendarResponse
        {
            Days = { days.Select(d => new CheckInDay
            {
                Date = d.Date,
                IsCheckedIn = d.IsCheckedIn,
                IsCompleted = d.IsCompleted,
                CompletedItems = d.CompletedItems,
                TotalItems = d.TotalItems
            })}
        };
    }

    public override async Task<TodayCheckInStatusResponse> GetTodayCheckInStatus(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        var status = await _checkInService.GetTodayCheckInStatusAsync(request.Id).ConfigureAwait(false);

        return new TodayCheckInStatusResponse
        {
            HasCheckIn = status.HasCheckIn,
            CheckInId = status.CheckInId.ToString(),
            IsCompleted = status.IsCompleted,
            CompletedItems = status.CompletedItems,
            TotalItems = status.TotalItems
        };
    }

    public override async Task<LearningStatsResponse> GetLearningStats(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        var (consecutiveDays, totalCheckIns, _) = await _checkInService.GetConsecutiveDaysAsync(request.Id).ConfigureAwait(false);

        return new LearningStatsResponse
        {
            StudentId = request.Id,
            TotalCheckIns = totalCheckIns,
            ConsecutiveDays = consecutiveDays
        };
    }
}
