using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Contract.Protos;
using CommonOssBucket = Ruoyu.Study.Common.Oss.OssBucket;
using WebApi.Models;
using WebApi.Services;

namespace WebApi.Controllers;

[Route("api/image")]
[ApiController]
public class ImageController : ControllerBase
{
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentClient;
    private readonly IOssService _ossService;
    private readonly ThumbnailService _thumbnailService;
    private readonly ILogger<ImageController> _logger;

    public ImageController(
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
        IOssService ossService,
        ThumbnailService thumbnailService,
        ILogger<ImageController> logger)
    {
        _studentClient = studentClient;
        _ossService = ossService;
        _thumbnailService = thumbnailService;
        _logger = logger;
    }

    [HttpPost("upload-part")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> UploadPart()
    {
        IFormCollection form;
        try
        {
            form = await Request.ReadFormAsync();
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            _logger.LogWarning(ex, "上传片段读取失败");
            return BadRequest(new { success = false, message = "图片数据读取失败" });
        }

        var file = form.Files.FirstOrDefault();
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { success = false, message = "缺少图片文件" });
        }

        if (file.Length > 15 * 1024 * 1024)
        {
            return BadRequest(new { success = false, message = "单张图片不能超过15MB" });
        }

        var partId = Guid.NewGuid().ToString("N");
        var stagingPath = $"uploads/staging/{partId}/upload.jpg";

        try
        {
            using var stream = file.OpenReadStream();
            await _ossService.UploadAsync(stream, "upload.jpg", file.ContentType ?? "image/jpeg", CommonOssBucket.Uploads, $"staging/{partId}");

            _logger.LogDebug("Upload part saved to OSS: {PartId}, Size: {Size}", partId, file.Length);

            return Ok(new { partId, ossPath = stagingPath, size = file.Length });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "上传片段保存到OSS失败, PartId: {PartId}", partId);
            return BadRequest(new { success = false, message = "图片保存失败，请重试" });
        }
    }

    [HttpPost("upload")]
    public async Task<IActionResult> Upload([FromBody] ImageUploadCommitRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            return BadRequest(new ImageUploadResponse
            {
                Success = false,
                Message = "缺少学生ID"
            });
        }

        if (request.PartIds == null || request.PartIds.Count == 0)
        {
            return BadRequest(new ImageUploadResponse
            {
                Success = false,
                Message = "请至少上传一张图片"
            });
        }

        var stagingPaths = new List<string>();

        try
        {
            foreach (var partId in request.PartIds)
            {
                if (!partId.All(c => char.IsLetterOrDigit(c)))
                {
                    return BadRequest(new ImageUploadResponse
                    {
                        Success = false,
                        Message = "无效的上传片段标识"
                    });
                }

                var stagingPath = $"uploads/staging/{partId}/upload.jpg";
                stagingPaths.Add(stagingPath);
            }

            var grpcRequest = new UploadImagesByPathsRequest
            {
                StudentId = request.StudentId,
            };
            grpcRequest.StagingPaths.AddRange(stagingPaths);

            var grpcResponse = await _studentClient.UploadImagesByPathsAsync(grpcRequest, cancellationToken: cancellationToken);

            var response = new ImageUploadResponse
            {
                Success = grpcResponse.Success,
                Message = grpcResponse.Success ? "上传成功" : "部分图片已存在于系统中",
                UploadRecordId = grpcResponse.Record?.Id ?? string.Empty,
                ImageCount = grpcResponse.Record?.ImagePaths.Count ?? 0
            };

            foreach (var dup in grpcResponse.Duplicates)
            {
                response.Duplicates.Add(new DuplicateImageInfoItem
                {
                    ImageIndex = dup.ImageIndex,
                    UploadRecordId = dup.UploadRecordId,
                    CreatedAt = dup.CreatedAt
                });
            }

            return Ok(response);
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "图片上传服务调用失败, StudentId: {StudentId}, StatusCode: {StatusCode}, Detail: {Detail}",
                request.StudentId, ex.StatusCode, ex.Status.Detail);

            try { await _ossService.DeleteManyAsync(stagingPaths); } catch { }

            return StatusCode(StatusCodes.Status502BadGateway, new ImageUploadResponse
            {
                Success = false,
                Message = $"图片上传服务暂不可用 ({ex.StatusCode})"
            });
        }
    }

    [HttpPost("check-images")]
    public async Task<IActionResult> CheckImages([FromBody] CheckImagesRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            return BadRequest(new { message = "缺少学生ID" });
        }

        if (request.ImageHashes == null || request.ImageHashes.Count == 0)
        {
            return BadRequest(new { message = "缺少图片哈希" });
        }

        try
        {
            var grpcRequest = new CheckImagesExistRequest
            {
                StudentId = request.StudentId,
            };
            grpcRequest.ImageHashes.AddRange(request.ImageHashes);

            var grpcResponse = await _studentClient.CheckImagesExistAsync(grpcRequest, cancellationToken: cancellationToken);

            var response = new CheckImagesResponse();
            foreach (var r in grpcResponse.Items)
            {
                response.Results.Add(new ImageExistenceResultItem
                {
                    ImageIndex = r.ImageIndex,
                    Exists = r.Exists,
                    UploadRecordId = r.UploadRecordId,
                    CreatedAt = r.CreatedAt
                });
            }

            return Ok(response);
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "图片预检服务调用失败, StudentId: {StudentId}", request.StudentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetImage(CancellationToken cancellationToken)
    {
        var objectPath = Request.Query["path"].ToString();
        _logger.LogInformation(">>> /api/image 请求进入, Path: {Path}, RawQs: {RawQs}", objectPath, Request.QueryString);

        if (string.IsNullOrWhiteSpace(objectPath))
        {
            return BadRequest(new { message = "缺少图片路径" });
        }

        if (objectPath.Contains("..") || objectPath.StartsWith("/") || objectPath.StartsWith("\\"))
        {
            return BadRequest(new { message = "非法路径" });
        }

        var sizeStr = Request.Query["size"].ToString().ToLowerInvariant();
        var size = sizeStr switch
        {
            "small" => ImageSize.Small,
            "thumbnail" or "thumb" or "t" => ImageSize.Thumbnail,
            "medium" or "m" => ImageSize.Medium,
            _ => ImageSize.Full,
        };

        Stream? stream = null;
        try
        {
            var exists = await _ossService.ObjectExistsAsync(objectPath);
            if (!exists)
            {
                _logger.LogWarning("OSS 对象不存在, Path: {Path}", objectPath);
                return NotFound();
            }

            stream = await _ossService.DownloadAsync(objectPath);
            var streamLength = stream.Length;
            _logger.LogInformation("OSS 下载完成, Path: {Path}, StreamLength: {StreamLength}", objectPath, streamLength);

            if (streamLength == 0)
            {
                _logger.LogWarning("OSS 返回空流但对象存在, Path: {Path}", objectPath);
                await stream.DisposeAsync();
                return NotFound();
            }

            if (streamLength < 16)
            {
                var peek = new byte[streamLength];
                await stream.ReadAsync(peek, 0, peek.Length);
                var hex = Convert.ToHexString(peek);
                _logger.LogWarning("OSS 返回数据过小, Path: {Path}, Length: {Length}, Hex: {Hex}", objectPath, streamLength, hex);
                await stream.DisposeAsync();
                return NotFound();
            }

            if (size == ImageSize.Full)
            {
                var fullContentType = GetContentType(objectPath);
                Response.Headers.CacheControl = "public, max-age=3600";
                Response.Headers["X-Content-Type-Options"] = "nosniff";
                return File(stream, fullContentType);
            }

            var (thumbData, thumbContentType) = await _thumbnailService.GenerateThumbnailAsync(stream, objectPath, size);
            await stream.DisposeAsync();
            Response.Headers.CacheControl = "public, max-age=7200";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(thumbData, thumbContentType);
        }
        catch (Exception ex)
        {
            if (stream != null)
            {
                await stream.DisposeAsync();
            }
            _logger.LogWarning(ex, "图片加载失败, Path: {Path}, Size: {Size}", objectPath, sizeStr);
            return NotFound();
        }
    }

    private static string GetContentType(string objectPath)
    {
        var ext = Path.GetExtension(objectPath).ToLowerInvariant();
        return ext switch
        {
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            _ => "image/jpeg",
        };
    }
}
