using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeUploadBff.Shared.Models;

namespace Ruoyu.Study.MistakeUploadBff.Shared;

/// <summary>
/// Image staging/upload/preview endpoints shared by user_portal and assistant_portal.
/// The uploader identity is irrelevant — studentId is supplied per request, so an
/// assistant can stage and commit images on behalf of any student.
/// </summary>
[Route("api/image")]
[ApiController]
public class ImageUploadController : ControllerBase
{
    private readonly IStudentHttpClient _studentClient;
    private readonly IMistakeHttpClient _mistakeClient;
    private readonly ILogger<ImageUploadController> _logger;
    private readonly IMemoryCache _memoryCache;

    // TTL for the staging-path → SHA-256 cache entry. Must comfortably exceed the
    // typical time between upload-part and upload/append-images in the same session.
    private static readonly TimeSpan HashCacheTtl = TimeSpan.FromHours(1);

    public ImageUploadController(
        IStudentHttpClient studentClient,
        IMistakeHttpClient mistakeClient,
        ILogger<ImageUploadController> logger,
        IMemoryCache memoryCache)
    {
        _studentClient = studentClient;
        _mistakeClient = mistakeClient;
        _logger = logger;
        _memoryCache = memoryCache;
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

        try
        {
            using var stream = file.OpenReadStream();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            var imageData = ms.ToArray();

            // Plan C: the bytes are already in memory for the gRPC StageImage call,
            // so compute the SHA-256 here and cache it keyed by stagingPath. The hash
            // is later passed to the backend via client_hashes so it can skip
            // re-downloading the staging object for dedup. Never logged or returned.
            var hashHex = Convert.ToHexString(SHA256.HashData(imageData)).ToLowerInvariant();

            var result = await _studentClient.StageImageAsync(imageData, file.ContentType ?? "image/jpeg");

            if (!result.Success)
            {
                return BadRequest(new { success = false, message = result.ErrorMessage });
            }

            _memoryCache.Set(result.StagingPath, hashHex, HashCacheTtl);

            var partId = result.StagingPath.Split('/')[2];
            _logger.LogDebug("Upload part saved via HTTP: {PartId}, Size: {Size}", partId, file.Length);

            return Ok(new { partId, ossPath = result.StagingPath, size = file.Length });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "上传片段保存失败");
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

            // Plan C: pass through the SHA-256 hashes cached during upload-part so the
            // backend can skip re-downloading the staging objects for dedup. The cache
            // is keyed by stagingPath with a 1h TTL. Adopt an all-or-nothing strategy:
            // only forward hashes when every stagingPath for this batch is still cached.
            var clientHashes = new List<string>(stagingPaths.Count);
            var allHashesCached = true;
            foreach (var stagingPath in stagingPaths)
            {
                if (_memoryCache.TryGetValue<string>(stagingPath, out var hashHex)
                    && !string.IsNullOrWhiteSpace(hashHex))
                {
                    clientHashes.Add(hashHex);
                }
                else
                {
                    allHashesCached = false;
                    break;
                }
            }

            var result = await _studentClient.UploadImagesByPathsAsync(request.StudentId, stagingPaths, allHashesCached ? clientHashes : null, null, cancellationToken);

            var response = new ImageUploadResponse
            {
                Success = result.Success,
                Message = result.Success ? "上传成功" : "部分图片已存在于系统中",
                UploadRecordId = result.Record?.Id ?? string.Empty,
                ImageCount = result.Record?.ImageEntries.Count ?? 0
            };

            foreach (var dup in result.Duplicates)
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
        catch (Exception ex)
        {
            _logger.LogError(ex, "图片上传服务调用失败, StudentId: {StudentId}", request.StudentId);

            return StatusCode(StatusCodes.Status502BadGateway, new ImageUploadResponse
            {
                Success = false,
                Message = "图片上传服务暂不可用"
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
            var result = await _studentClient.CheckImagesExistAsync(request.StudentId, request.ImageHashes, cancellationToken);

            var response = new CheckImagesResponse();
            foreach (var r in result.Items)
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
        catch (Exception ex)
        {
            _logger.LogError(ex, "图片预检服务调用失败, StudentId: {StudentId}", request.StudentId);
            return new StatusCodeResult(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetImage(CancellationToken cancellationToken)
    {
        var objectPath = Request.Query["path"].ToString();
        if (objectPath.StartsWith("mistakes/", StringComparison.OrdinalIgnoreCase))
            cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(objectPath))
        {
            return BadRequest(new { message = "缺少图片路径" });
        }

        if (objectPath.Contains("..") || objectPath.StartsWith("/") || objectPath.StartsWith("\\"))
        {
            return BadRequest(new { message = "非法路径" });
        }

        if (ConversationMistakeImages.IsConversationPath(objectPath)) return NotFound();

        var sizeStr = Request.Query["size"].ToString().ToLowerInvariant();

        try
        {
            string presignedUrl;

            if (objectPath.StartsWith("mistakes/", StringComparison.OrdinalIgnoreCase))
            {
                var grpcResponse = await _mistakeClient.GetPresignedUrlAsync(
                    objectPath, 3600, sizeStr, cancellationToken);
                presignedUrl = grpcResponse.Url;
            }
            else
            {
                var result = await _studentClient.GetPresignedUrlAsync(objectPath, 3600, sizeStr, cancellationToken);
                presignedUrl = result.Url;
            }

            if (string.IsNullOrWhiteSpace(presignedUrl))
            {
                return NotFound();
            }

            return Redirect(presignedUrl);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested
            && objectPath.StartsWith("mistakes/", StringComparison.OrdinalIgnoreCase))
        {
            throw;
        }
        catch (MistakeFailureException failure)
        {
            return StatusCode(failure.StatusCode, new { success = false, message = failure.PublicMessage });
        }
        catch (Exception) when (objectPath.StartsWith("mistakes/", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Portal Mistake image operation failed.");
            return StatusCode(StatusCodes.Status502BadGateway);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "图片加载失败, Path: {Path}, Size: {Size}", objectPath, sizeStr);
            return NotFound();
        }
    }
}
