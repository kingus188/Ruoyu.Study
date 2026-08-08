using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Service.Dtos;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// OSS 代理 HTTP 端点（2 个，由 gRPC 2 RPC 1:1 迁移）。
/// StageImage 改为 multipart/form-data 上传；GetPresignedUrl 保持 JSON body。
/// </summary>
public static partial class OssHttpEndpoints
{
    public static IEndpointRouteBuilder MapOssHttpEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/oss");

        group.MapPost("/stage-image", StageImage)
            .DisableAntiforgery();
        group.MapPost("/presigned-url", GetPresignedUrl);
        group.MapPost("/homework-images/promote", PromoteHomeworkImages);
        group.MapPost("/homework-images/delete", DeleteHomeworkImages);
        group.MapPost("/homework-review-images/promote", PromoteHomeworkReviewImage);
        group.MapPost("/homework-review-images/delete", DeleteHomeworkReviewImage);
        group.MapGet("/homework-image-content", GetHomeworkImageContent);

        return app;
    }

    private static async Task<IResult> PromoteHomeworkImages(
        [FromBody] PromoteHomeworkImagesRequest request,
        IOssService ossService,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("OssHttpEndpoints");
        if (!Guid.TryParse(request.StudentId, out var studentId) || studentId == Guid.Empty
            || !Guid.TryParse(request.HomeworkId, out var homeworkId) || homeworkId == Guid.Empty)
            return StudentHttpResponse.BadRequest("studentId and homeworkId must be valid IDs");

        var partIds = request.PartIds
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (partIds.Count == 0 || partIds.Count > 9
            || partIds.Any(value => !Guid.TryParseExact(value, "N", out _)))
            return StudentHttpResponse.BadRequest("partIds must contain 1 to 9 staging IDs");

        var createdPaths = new List<string>();
        var finalPaths = new List<string>();
        try
        {
            foreach (var partId in partIds)
            {
                var normalizedPartId = Guid.ParseExact(partId, "N").ToString("N");
                var sourcePath = $"uploads/staging/{normalizedPartId}/upload.jpg";
                var finalPath = $"uploads/homework/{homeworkId:D}/{studentId:D}/{normalizedPartId}.jpg";
                if (!await ossService.ObjectExistsAsync(finalPath).ConfigureAwait(false))
                {
                    if (!await ossService.ObjectExistsAsync(sourcePath).ConfigureAwait(false))
                        throw new InvalidOperationException($"Staging image does not exist: {normalizedPartId}");
                    await ossService.CopyObjectAsync(sourcePath, finalPath).ConfigureAwait(false);
                    createdPaths.Add(finalPath);
                }
                finalPaths.Add(finalPath);
            }

            foreach (var partId in partIds)
                await ossService.DeleteAsync($"uploads/staging/{Guid.ParseExact(partId, "N"):N}/upload.jpg").ConfigureAwait(false);

            return StudentHttpResponse.Ok(new HomeworkImagesResponse { Success = true, ImagePaths = finalPaths });
        }
        catch (Exception ex)
        {
            await ossService.DeleteManyAsync(createdPaths).ConfigureAwait(false);
            logger.LogWarning(ex, "Failed to promote homework images for homework {HomeworkId}", homeworkId);
            return StudentHttpResponse.BadRequest("One or more staged images could not be promoted");
        }
    }

    private static async Task<IResult> DeleteHomeworkImages(
        [FromBody] HomeworkImagesRequest request,
        IOssService ossService)
    {
        if (!Guid.TryParse(request.StudentId, out var studentId) || studentId == Guid.Empty
            || !Guid.TryParse(request.HomeworkId, out var homeworkId) || homeworkId == Guid.Empty)
            return StudentHttpResponse.BadRequest("studentId and homeworkId must be valid IDs");

        var expectedPrefix = $"uploads/homework/{homeworkId:D}/{studentId:D}/";
        var paths = request.ImagePaths.Distinct(StringComparer.Ordinal).ToList();
        if (paths.Any(path => !path.StartsWith(expectedPrefix, StringComparison.Ordinal)))
            return StudentHttpResponse.BadRequest("imagePaths contain an invalid homework path");

        await ossService.DeleteManyAsync(paths).ConfigureAwait(false);
        return StudentHttpResponse.Ok();
    }

    private static async Task<IResult> PromoteHomeworkReviewImage(
        [FromBody] PromoteHomeworkReviewImageRequest request,
        IOssService ossService,
        ILoggerFactory loggerFactory)
    {
        if (!Guid.TryParse(request.StudentId, out var studentId) || studentId == Guid.Empty
            || !Guid.TryParse(request.HomeworkId, out var homeworkId) || homeworkId == Guid.Empty
            || !Guid.TryParse(request.RevisionId, out var revisionId) || revisionId == Guid.Empty
            || !Guid.TryParseExact(request.PartId, "N", out var partId))
            return StudentHttpResponse.BadRequest("studentId, homeworkId, revisionId and partId must be valid IDs");

        var sourcePath = $"uploads/staging/{partId:N}/upload.jpg";
        var finalPath = $"uploads/homework/{homeworkId:D}/{studentId:D}/reviews/{revisionId:D}.jpg";
        try
        {
            if (!await ossService.ObjectExistsAsync(finalPath).ConfigureAwait(false))
            {
                if (!await ossService.ObjectExistsAsync(sourcePath).ConfigureAwait(false))
                    return StudentHttpResponse.BadRequest("Staged review image does not exist");
                await ossService.CopyObjectAsync(sourcePath, finalPath).ConfigureAwait(false);
            }
            await ossService.DeleteAsync(sourcePath).ConfigureAwait(false);
            return StudentHttpResponse.Ok(new HomeworkReviewImageResponse { Success = true, ImagePath = finalPath });
        }
        catch (Exception ex)
        {
            loggerFactory.CreateLogger("OssHttpEndpoints").LogWarning(
                ex, "Failed to promote homework review image {RevisionId}", revisionId);
            return StudentHttpResponse.BadRequest("Review image could not be promoted");
        }
    }

    private static async Task<IResult> DeleteHomeworkReviewImage(
        [FromBody] HomeworkReviewImageRequest request, IOssService ossService)
    {
        if (!Guid.TryParse(request.StudentId, out var studentId) || studentId == Guid.Empty
            || !Guid.TryParse(request.HomeworkId, out var homeworkId) || homeworkId == Guid.Empty)
            return StudentHttpResponse.BadRequest("studentId and homeworkId must be valid IDs");
        var expectedPrefix = $"uploads/homework/{homeworkId:D}/{studentId:D}/reviews/";
        if (!request.ImagePath.StartsWith(expectedPrefix, StringComparison.Ordinal))
            return StudentHttpResponse.BadRequest("imagePath is not a homework review image");
        await ossService.DeleteAsync(request.ImagePath).ConfigureAwait(false);
        return StudentHttpResponse.Ok();
    }

    private static async Task<IResult> GetHomeworkImageContent(
        [FromQuery] string objectPath, IOssService ossService)
    {
        if (string.IsNullOrWhiteSpace(objectPath)
            || !objectPath.StartsWith("uploads/homework/", StringComparison.Ordinal)
            || objectPath.Contains("..", StringComparison.Ordinal))
            return Results.BadRequest();
        if (!await ossService.ObjectExistsAsync(objectPath).ConfigureAwait(false))
            return Results.NotFound();
        var stream = await ossService.DownloadAsync(objectPath).ConfigureAwait(false);
        return Results.Stream(stream, "image/jpeg", enableRangeProcessing: false);
    }

    // 1. POST /api/oss/stage-image — 暂存图片到 OSS（multipart/form-data）
    //    原 gRPC 接受 proto bytes；HTTP 改为接受 multipart/form-data 文件上传。
    private static async Task<IResult> StageImage(
        IFormFile file,
        IOssService ossService,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("OssHttpEndpoints");

        if (file == null || file.Length == 0)
            return StudentHttpResponse.BadRequest("Image data is required");

        var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "image/jpeg" : file.ContentType;
        var partId = Guid.NewGuid().ToString("N");

        try
        {
            using var stream = file.OpenReadStream();
            var stagingPath = await ossService.UploadAsync(
                stream, "upload.jpg", contentType, OssBucket.Uploads, $"staging/{partId}").ConfigureAwait(false);

            logger.LogDebug("StageImage: saved to {Path}, size={Size}", stagingPath, file.Length);

            return StudentHttpResponse.Ok(new StageImageResponse
            {
                Success = true,
                StagingPath = stagingPath
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "StageImage: failed to upload staging image");
            return StudentHttpResponse.Internal($"暂存上传失败: {ex.Message}");
        }
    }

    // 2. POST /api/oss/presigned-url — 获取预签名 URL
    private static async Task<IResult> GetPresignedUrl(
        [FromBody] GetPresignedUrlRequest request,
        IOssService ossService,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("OssHttpEndpoints");

        if (string.IsNullOrWhiteSpace(request.ObjectPath))
            return StudentHttpResponse.BadRequest("object_path is required");

        var expirySeconds = request.ExpirySeconds > 0 ? request.ExpirySeconds : 3600;
        var size = string.IsNullOrWhiteSpace(request.Size) ? "full" : request.Size.ToLowerInvariant();

        try
        {
            var exists = await ossService.ObjectExistsAsync(request.ObjectPath).ConfigureAwait(false);
            if (!exists)
                return StudentHttpResponse.NotFound($"Object not found: {request.ObjectPath}");

            // 原图请求：直接返回
            if (size == "full")
            {
                var url = await ossService.GetPresignedUrlAsync(request.ObjectPath, expirySeconds).ConfigureAwait(false);
                return StudentHttpResponse.Ok(new PresignedUrlResponse
                {
                    Url = url,
                    ExpirySeconds = expirySeconds
                });
            }

            // 缩略图请求：使用 ThumbnailHelper
            var loggerForHelper = loggerFactory.CreateLogger("ThumbnailHelper");
            var (thumbnailUrl, expiry) = await ThumbnailHelper.GetOrGenerateThumbnailAsync(
                request.ObjectPath, size, ossService, expirySeconds, loggerForHelper).ConfigureAwait(false);

            return StudentHttpResponse.Ok(new PresignedUrlResponse
            {
                Url = thumbnailUrl,
                ExpirySeconds = expiry
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetPresignedUrl: failed for path {Path}", request.ObjectPath);
            return StudentHttpResponse.Internal($"Failed to generate presigned URL: {ex.Message}");
        }
    }
}
