using Grpc.Core;
using Mapster;
using Ruoyu.Study.Student.Contract.Protos;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

public class StudentLearningServiceImpl : StudentLearningGrpcService.StudentLearningGrpcServiceBase
{
    private readonly StudentProfileDomainService _profileService;
    private readonly CheckInDomainService _checkInService;

    public StudentLearningServiceImpl(
        StudentProfileDomainService profileService,
        CheckInDomainService checkInService)
    {
        _profileService = profileService;
        _checkInService = checkInService;
    }

    #region 学生档案管理

    public override async Task<StudentProfileDto> CreateStudentProfile(CreateStudentProfileRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Name is required"));

        var model = await _profileService.CreateAsync(request.Name, request.Grade, request.CurrentScore);
        return model.Adapt<StudentProfileDto>();
    }

    public override async Task<BoolResponse> UpdateStudentProfile(UpdateStudentProfileRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var result = await _profileService.UpdateAsync(Guid.Parse(request.StudentId), request.Name, request.Grade, request.CurrentScore);
        return new BoolResponse { Success = result };
    }

    public override async Task<StudentProfileDto> GetStudentProfile(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        var result = await _profileService.GetByIdAsync(Guid.Parse(request.Id));
        if (result == null)
            throw new RpcException(new Status(StatusCode.NotFound, "Student not found"));

        return result.Adapt<StudentProfileDto>();
    }

    public override async Task<StudentLevelResponse> GetStudentLevel(GetStudentLevelRequest request, ServerCallContext context)
    {
        var level = StudentProfileDomainService.CalculateLevel(request.Score);
        var levelName = StudentProfileDomainService.GetLevelName(level);

        return new StudentLevelResponse
        {
            Level = (Contract.Protos.StudentLevel)level,
            LevelName = levelName
        };
    }

    #endregion

    #region 打卡系统

    public override async Task<DailyCheckInDto> CreateDailyCheckIn(CreateDailyCheckInRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        DateTime? date = null;
        if (!string.IsNullOrEmpty(request.Date))
            date = DateTime.Parse(request.Date);

        var checkIn = await _checkInService.CreateDailyCheckInAsync(request.StudentId, date);
        var (ci, items) = await _checkInService.GetCheckInDetailAsync(checkIn.Id);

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
            Guid.Parse(request.CheckInId), Guid.Parse(request.ItemId));

        return new BoolResponse { Success = result };
    }

    public override async Task<ConsecutiveDaysResponse> GetConsecutiveDays(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        var (consecutive, total, longest) = await _checkInService.GetConsecutiveDaysAsync(request.Id);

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

        var days = await _checkInService.GetCheckInCalendarAsync(request.StudentId, request.Year, request.Month);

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

        var status = await _checkInService.GetTodayCheckInStatusAsync(request.Id);

        return new TodayCheckInStatusResponse
        {
            HasCheckIn = status.HasCheckIn,
            CheckInId = status.CheckInId.ToString(),
            IsCompleted = status.IsCompleted,
            CompletedItems = status.CompletedItems,
            TotalItems = status.TotalItems
        };
    }

    #endregion

    #region 学习统计

    public override async Task<LearningStatsResponse> GetLearningStats(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        var (consecutiveDays, totalCheckIns, _) = await _checkInService.GetConsecutiveDaysAsync(request.Id);

        return new LearningStatsResponse
        {
            StudentId = request.Id,
            TotalCheckIns = totalCheckIns,
            ConsecutiveDays = consecutiveDays
        };
    }

    #endregion
}