using Grpc.Core;
using Ruoyu.Study.Student.Contract.Protos;
using Ruoyu.Study.Student.Domain;
using Ruoyu.Study.Student.Infra.Database;
using Ruoyu.Study.Student.Infra.Database.Entity;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// 学生学习服务 gRPC 实现
/// </summary>
public class StudentLearningServiceImpl : StudentLearningGrpcService.StudentLearningGrpcServiceBase
{
    private readonly StudentDbEngine _dbEngine;

    public StudentLearningServiceImpl(StudentDbEngine dbEngine)
    {
        _dbEngine = dbEngine;
    }

    #region 学生档案管理

    public override async Task<StudentProfileDto> CreateStudentProfile(
        CreateStudentProfileRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Name is required"));

        try
        {
            var entity = new StudentProfileEntity
            {
                Name = request.Name,
                Grade = request.Grade,
                CurrentScore = request.CurrentScore
            };

            var result = await Task.Run(() => StudentProfileService.Create(_dbEngine, entity));
            return ConvertToProfileDto(result);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<BoolResponse> UpdateStudentProfile(
        UpdateStudentProfileRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        try
        {
            var entity = new StudentProfileEntity
            {
                Id = request.StudentId,
                Name = request.Name,
                Grade = request.Grade,
                CurrentScore = request.CurrentScore
            };

            var result = await Task.Run(() => StudentProfileService.Update(_dbEngine, entity));
            return new BoolResponse { Success = result };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<StudentProfileDto> GetStudentProfile(
        IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        try
        {
            var result = await Task.Run(() => StudentProfileService.GetById(_dbEngine, request.Id));
            if (result == null)
                throw new RpcException(new Status(StatusCode.NotFound, "Student not found"));

            return ConvertToProfileDto(result);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<StudentLevelResponse> GetStudentLevel(
        GetStudentLevelRequest request, ServerCallContext context)
    {
        var level = await Task.Run(() => StudentProfileService.CalculateLevel(request.Score));
        var levelName = StudentProfileService.GetLevelName(level);

        return new StudentLevelResponse
        {
            Level = (StudentLevel)level,
            LevelName = levelName
        };
    }

    #endregion

    #region 词汇学习管理

    public override async Task<ImportVocabularyResponse> ImportVocabulary(
        ImportVocabularyRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.BookId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId and BookId are required"));

        try
        {
            var (imported, skipped) = await Task.Run(() =>
                VocabularyLearningService.ImportVocabulary(
                    _dbEngine, request.StudentId, request.BookId, request.WordIds.ToList()));

            return new ImportVocabularyResponse
            {
                ImportedCount = imported,
                SkippedCount = skipped
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<VocabularyListResponse> GetReviewWords(
        GetReviewWordsRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.BookId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId and BookId are required"));

        try
        {
            var words = await Task.Run(() =>
                VocabularyLearningService.GetReviewWords(
                    _dbEngine, request.StudentId, request.BookId, request.Count));

            return new VocabularyListResponse
            {
                Words = { words.Select(ConvertToVocabularyDto) }
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<BoolResponse> RecordReview(
        RecordReviewRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || 
            string.IsNullOrWhiteSpace(request.BookId) || 
            string.IsNullOrWhiteSpace(request.WordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId, BookId and WordId are required"));

        try
        {
            var result = await Task.Run(() =>
                VocabularyLearningService.RecordReview(
                    _dbEngine, request.StudentId, request.BookId, request.WordId, request.IsCorrect));

            return new BoolResponse { Success = result };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<LearningProgressDto> GetLearningProgress(
        GetLearningProgressRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.BookId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId and BookId are required"));

        try
        {
            var progress = await Task.Run(() =>
                VocabularyLearningService.GetLearningProgress(
                    _dbEngine, request.StudentId, request.BookId));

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
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<BookIdListResponse> GetSelectedBooks(
        IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        try
        {
            var bookIds = await Task.Run(() =>
                VocabularyLearningService.GetSelectedBookIds(_dbEngine, request.Id));

            return new BookIdListResponse { BookIds = { bookIds } };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<BoolResponse> UpdateMasteryLevel(
        UpdateMasteryLevelRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId) || 
            string.IsNullOrWhiteSpace(request.BookId) || 
            string.IsNullOrWhiteSpace(request.WordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId, BookId and WordId are required"));

        try
        {
            var result = await Task.Run(() =>
                VocabularyLearningService.UpdateMasteryLevel(
                    _dbEngine, request.StudentId, request.BookId, request.WordId, 
                    (Domain.MasteryLevel)request.Level));

            return new BoolResponse { Success = result };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    #endregion

    #region 打卡系统

    public override async Task<DailyCheckInDto> CreateDailyCheckIn(
        CreateDailyCheckInRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        try
        {
            var date = string.IsNullOrEmpty(request.Date) 
                ? (DateTime?)null 
                : DateTime.Parse(request.Date);

            var checkIn = await Task.Run(() =>
                CheckInService.CreateDailyCheckIn(_dbEngine, request.StudentId, date));

            return await ConvertToCheckInDtoAsync(checkIn);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<BoolResponse> CompleteCheckIn(
        CompleteCheckInRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.CheckInId) || string.IsNullOrWhiteSpace(request.ItemId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "CheckInId and ItemId are required"));

        try
        {
            var result = await Task.Run(() =>
                CheckInService.CompleteCheckIn(_dbEngine, request.CheckInId, request.ItemId));

            return new BoolResponse { Success = result };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<ConsecutiveDaysResponse> GetConsecutiveDays(
        IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        try
        {
            var (consecutive, total, longest) = await Task.Run(() =>
                CheckInService.GetConsecutiveDays(_dbEngine, request.Id));

            return new ConsecutiveDaysResponse
            {
                ConsecutiveDays = consecutive,
                TotalCheckIns = total,
                LongestStreak = longest
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<CheckInCalendarResponse> GetCheckInCalendar(
        GetCheckInCalendarRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        try
        {
            var days = await Task.Run(() =>
                CheckInService.GetCheckInCalendar(_dbEngine, request.StudentId, request.Year, request.Month));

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
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<TodayCheckInStatusResponse> GetTodayCheckInStatus(
        IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        try
        {
            var status = await Task.Run(() =>
                CheckInService.GetTodayCheckInStatus(_dbEngine, request.Id));

            return new TodayCheckInStatusResponse
            {
                HasCheckIn = status.HasCheckIn,
                CheckInId = status.CheckInId,
                IsCompleted = status.IsCompleted,
                CompletedItems = status.CompletedItems,
                TotalItems = status.TotalItems
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    #endregion

    #region 学习统计

    public override async Task<LearningStatsResponse> GetLearningStats(
        IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        try
        {
            // 获取所有单词书的学习进度
            var bookIds = VocabularyLearningService.GetSelectedBookIds(_dbEngine, request.Id);
            var bookStats = new List<BookStat>();
            int totalVocabulary = 0;
            int masteredVocabulary = 0;

            foreach (var bookId in bookIds)
            {
                var progress = VocabularyLearningService.GetLearningProgress(_dbEngine, request.Id, bookId);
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

            // 获取打卡统计
            var (consecutiveDays, totalCheckIns, _) = CheckInService.GetConsecutiveDays(_dbEngine, request.Id);

            // 计算平均正确率
            double averageAccuracy = 0;
            if (totalVocabulary > 0)
            {
                // 这里简化处理，实际应该查询复习记录
                averageAccuracy = 0.85; // 示例值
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
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<VocabularyLearningHistoryResponse> GetVocabularyLearningHistory(
        GetVocabularyLearningHistoryRequest request, ServerCallContext context)
    {
        // TODO: 实现词汇学习历史查询
        return new VocabularyLearningHistoryResponse();
    }

    #endregion

    #region 转换方法

    private static StudentProfileDto ConvertToProfileDto(StudentProfileEntity entity)
    {
        return new StudentProfileDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Grade = entity.Grade,
            CurrentScore = entity.CurrentScore,
            Level = (StudentLevel)entity.Level,
            CreatedAt = entity.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"),
            UpdatedAt = entity.UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss")
        };
    }

    private static StudentVocabularyDto ConvertToVocabularyDto(StudentVocabularyEntity entity)
    {
        return new StudentVocabularyDto
        {
            Id = entity.Id,
            WordId = entity.WordId,
            BookId = entity.BookId,
            ReviewCount = entity.ReviewCount,
            CorrectCount = entity.CorrectCount,
            NextReview = entity.NextReview.ToString("yyyy-MM-dd HH:mm:ss"),
            LastReview = entity.LastReview?.ToString("yyyy-MM-dd HH:mm:ss") ?? "",
            MasteryLevel = (MasteryLevel)entity.MasteryLevel
        };
    }

    private async Task<DailyCheckInDto> ConvertToCheckInDtoAsync(CheckInEntity checkIn)
    {
        var (ci, items) = await Task.Run(() =>
            CheckInService.GetCheckInDetail(_dbEngine, checkIn.Id));

        return new DailyCheckInDto
        {
            CheckInId = checkIn.Id,
            StudentId = checkIn.StudentId,
            Date = checkIn.Date,
            IsCompleted = checkIn.IsCompleted,
            CreatedAt = checkIn.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"),
            Items = { items.Select(i => new CheckInItem
            {
                ItemId = i.Id,
                Type = (CheckInItemType)i.Type,
                WordId = i.WordId ?? "",
                IsCompleted = i.IsCompleted,
                CompletedAt = i.CompletedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? ""
            })}
        };
    }

    #endregion
}
