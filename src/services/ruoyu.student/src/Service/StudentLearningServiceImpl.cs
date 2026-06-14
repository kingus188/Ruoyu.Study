using Grpc.Core;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Contract.Protos;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Common.Oss;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// 学习端 gRPC 服务实现。RPC 方法面向 user_portal、teacher_portal 和 mistake 服务调用。
/// </summary>
internal class StudentLearningServiceImpl : StudentLearningGrpcService.StudentLearningGrpcServiceBase
{
    private readonly ImageUploadDomainService _imageUploadService;
    private readonly IOssService _ossService;
    private readonly ILogger<StudentLearningServiceImpl> _logger;

    public StudentLearningServiceImpl(
        ImageUploadDomainService imageUploadService,
        IOssService ossService,
        ILogger<StudentLearningServiceImpl> logger)
    {
        _imageUploadService = imageUploadService;
        _ossService = ossService;
        _logger = logger;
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

    private static UploadRecordDto MapToUploadRecordDto(ImageUploadRecordModel record)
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

        try
        {
            var exists = await _ossService.ObjectExistsAsync(request.ObjectPath).ConfigureAwait(false);
            if (!exists)
                throw new RpcException(new Status(StatusCode.NotFound, $"Object not found: {request.ObjectPath}"));

            var url = await _ossService.GetPresignedUrlAsync(request.ObjectPath, expirySeconds).ConfigureAwait(false);

            return new PresignedUrlResponse
            {
                Url = url,
                ExpirySeconds = expirySeconds
            };
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetPresignedUrl: failed for path {Path}", request.ObjectPath);
            throw new RpcException(new Status(StatusCode.Internal, $"Failed to generate presigned URL: {ex.Message}"));
        }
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
}
