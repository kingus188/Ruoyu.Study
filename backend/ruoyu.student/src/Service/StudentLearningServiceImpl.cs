using Grpc.Core;
using Ruoyu.Study.Student.Contract.Protos;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

internal class StudentLearningServiceImpl : StudentLearningGrpcService.StudentLearningGrpcServiceBase
{
    private readonly CheckInDomainService _checkInService;
    private readonly ImageUploadDomainService _imageUploadService;

    public StudentLearningServiceImpl(CheckInDomainService checkInService, ImageUploadDomainService imageUploadService)
    {
        _checkInService = checkInService;
        _imageUploadService = imageUploadService;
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
            CreatedAt = checkIn.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
            Items = { items.Select(i => new CheckInItem
            {
                ItemId = i.Id.ToString(),
                Type = (Contract.Protos.CheckInItemType)i.Type,
                IsCompleted = i.IsCompleted,
                CompletedAt = i.CompletedAt.HasValue ? i.CompletedAt.Value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'") : ""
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

    public override async Task<UploadImagesResponse> UploadImages(UploadImagesRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        if (request.Images.Count == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "At least one image is required"));

        var record = new ImageUploadRecordModel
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

        var record = new ImageUploadRecordModel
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
            request.Classification,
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

    public override async Task<BoolResponse> MarkUploadRecordCompleted(MarkUploadRecordCompletedRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var success = await _imageUploadService.MarkUploadRecordCompletedAsync(recordId, request.StudentId, request.Classification).ConfigureAwait(false);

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

    public override async Task<UpdateClassificationResponse> UpdateUploadRecordClassification(UpdateUploadRecordClassificationRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RecordId) || !Guid.TryParse(request.RecordId, out var recordId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid record_id format"));

        if (string.IsNullOrWhiteSpace(request.StudentId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "StudentId is required"));

        var result = await _imageUploadService.UpdateUploadRecordClassificationAsync(
            recordId, request.StudentId, request.Classification, request.Subject, request.Grade).ConfigureAwait(false);

        return new UpdateClassificationResponse
        {
            Success = result.Success,
            ErrorMessage = result.ErrorMessage ?? "",
            MistakeDispatched = result.MistakeDispatched,
            DispatchErrorMessage = result.DispatchErrorMessage ?? ""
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

    public override Task<AvailableClassificationsResponse> GetAvailableClassifications(Empty request, ServerCallContext context)
    {
        var response = new AvailableClassificationsResponse();
        response.Classifications.Add(new ClassificationOption
        {
            Value = (int)Domain.Services.UploadClassification.Mistake,
            Name = "Mistake",
            DisplayName = "错题"
        });
        response.Classifications.Add(new ClassificationOption
        {
            Value = (int)Domain.Services.UploadClassification.Homework,
            Name = "Homework",
            DisplayName = "作业"
        });
        response.Classifications.Add(new ClassificationOption
        {
            Value = (int)Domain.Services.UploadClassification.Unknown,
            Name = "Unknown",
            DisplayName = "未分类"
        });
        return Task.FromResult(response);
    }

    private static UploadRecordDto MapToUploadRecordDto(ImageUploadRecordModel record)
    {
        return new UploadRecordDto
        {
            Id = record.Id.ToString(),
            StudentId = record.StudentId,
            Status = (Contract.Protos.UploadStatus)record.Status,
            Classification = record.Classification,
            Subject = record.Subject,
            Grade = record.Grade,
            ImagePaths = { record.ImagePaths },
            ImageRotations = { record.ImageRotations },
            Comments = record.Comments ?? string.Empty,
            CreatedAt = record.CreatedAt == DateTimeOffset.MinValue ? string.Empty : record.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
            UpdatedAt = record.UpdatedAt.HasValue ? record.UpdatedAt.Value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'") : string.Empty
        };
    }
}
