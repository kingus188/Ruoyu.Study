using Grpc.Core;
using Mapster;
using Ruoyu.Study.Student.Contract.Protos;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

public class StudentLearningServiceImpl : StudentLearningGrpcService.StudentLearningGrpcServiceBase
{
    private readonly StudentProfileDomainService _profileService;
    private readonly VocabularyLearningDomainService _vocabularyService;
    private readonly CheckInDomainService _checkInService;

    public StudentLearningServiceImpl(
        StudentProfileDomainService profileService,
        VocabularyLearningDomainService vocabularyService,
        CheckInDomainService checkInService)
    {
        _profileService = profileService;
        _vocabularyService = vocabularyService;
        _checkInService = checkInService;
    }

    #region 学生档案管理

    public override async Task<StudentProfileDto> CreateStudentProfile(CreateStudentProfileRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Name is required"));

        var entity = await _profileService.CreateAsync(request.Name, request.Grade, request.CurrentScore);
        return entity.Adapt<StudentProfileDto>();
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

    #region 词汇学习管理

    public override async Task<ImportVocabularyResponse> ImportVocabulary(ImportVocabularyRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.BookId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId and BookId are required"));

        var (imported, skipped) = await _vocabularyService.ImportVocabularyAsync(
            request.StudentId, request.BookId, request.WordIds.ToList());

        return new ImportVocabularyResponse
        {
            ImportedCount = imported,
            SkippedCount = skipped
        };
    }

    public override async Task<VocabularyListResponse> GetReviewWords(GetReviewWordsRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.BookId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId and BookId are required"));

        if (request.Size > 100) request.Size = 100;

        var words = await _vocabularyService.GetReviewWordsAsync(request.StudentId, request.BookId, request.Count);

        return new VocabularyListResponse
        {
            Words = { words.Select(w => w.Adapt<StudentVocabularyDto>()) }
        };
    }

    public override async Task<BoolResponse> RecordReview(RecordReviewRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) ||
            string.IsNullOrWhiteSpace(request.BookId) ||
            string.IsNullOrWhiteSpace(request.WordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId, BookId and WordId are required"));

        var result = await _vocabularyService.RecordReviewAsync(
            request.StudentId, request.BookId, request.WordId, request.IsCorrect);

        return new BoolResponse { Success = result };
    }

    public override async Task<LearningProgressDto> GetLearningProgress(GetLearningProgressRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.BookId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId and BookId are required"));

        var progress = await _vocabularyService.GetLearningProgressAsync(request.StudentId, request.BookId);

        return new LearningProgressDto
        {
            BookId = progress.BookId,
            Imported = progress.Imported,
            Learned = progress.Learned,
            Due = progress.Due,
            Mastered = progress.Mastered,
            CompletionRate = progress.CompletionRate
        };
    }

    public override async Task<BookIdListResponse> GetSelectedBooks(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        var bookIds = await _vocabularyService.GetSelectedBookIdsAsync(request.Id);

        return new BookIdListResponse { BookIds = { bookIds } };
    }

    public override async Task<BoolResponse> UpdateMasteryLevel(UpdateMasteryLevelRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) ||
            string.IsNullOrWhiteSpace(request.BookId) ||
            string.IsNullOrWhiteSpace(request.WordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId, BookId and WordId are required"));

        var result = await _vocabularyService.UpdateMasteryLevelAsync(
            request.StudentId, request.BookId, request.WordId,
            (Domain.Services.MasteryLevel)request.Level);

        return new BoolResponse { Success = result };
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
                Type = (CheckInItemType)i.Type,
                WordId = i.WordId ?? "",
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

        var bookIds = await _vocabularyService.GetSelectedBookIdsAsync(request.Id);
        var bookStats = new List<BookStat>();
        int totalVocabulary = 0;
        int masteredVocabulary = 0;

        foreach (var bookId in bookIds)
        {
            var progress = await _vocabularyService.GetLearningProgressAsync(request.Id, bookId);
            totalVocabulary += progress.Imported;
            masteredVocabulary += progress.Mastered;

            bookStats.Add(new BookStat
            {
                BookId = bookId,
                TotalWords = progress.Imported,
                LearnedWords = progress.Learned,
                MasteredWords = progress.Mastered,
                ProgressPercentage = progress.CompletionRate * 100
            });
        }

        var (consecutiveDays, totalCheckIns, _) = await _checkInService.GetConsecutiveDaysAsync(request.Id);

        double averageAccuracy = 0;
        if (totalVocabulary > 0)
        {
            averageAccuracy = 0.85;
        }

        return new LearningStatsResponse
        {
            StudentId = request.Id,
            TotalVocabulary = totalVocabulary,
            MasteredVocabulary = masteredVocabulary,
            TotalCheckIns = totalCheckIns,
            ConsecutiveDays = consecutiveDays,
            AverageAccuracy = averageAccuracy,
            BookStats = { bookStats }
        };
    }

    public override Task<VocabularyLearningHistoryResponse> GetVocabularyLearningHistory(GetVocabularyLearningHistoryRequest request, ServerCallContext context)
    {
        return Task.FromResult(new VocabularyLearningHistoryResponse());
    }

    #endregion
}
