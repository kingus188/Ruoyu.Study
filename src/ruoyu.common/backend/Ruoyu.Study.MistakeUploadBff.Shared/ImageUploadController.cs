using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeUploadBff.Shared.Models;

namespace Ruoyu.Study.MistakeUploadBff.Shared;

/// <summary>
/// Shared endpoints for staging images, checking student image fingerprints, and previewing images.
/// </summary>
[Route("api/image")]
[ApiController]
public class ImageUploadController : ControllerBase
{
    private readonly IStudentHttpClient _studentClient;
    private readonly IMistakeHttpClient _mistakeClient;
    private readonly ILogger<ImageUploadController> _logger;

    public ImageUploadController(
        IStudentHttpClient studentClient,
        IMistakeHttpClient mistakeClient,
        ILogger<ImageUploadController> logger)
    {
        _studentClient = studentClient;
        _mistakeClient = mistakeClient;
        _logger = logger;
    }

    [HttpPost("upload-part")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> UploadPart()
    {
        IFormCollection form;
        try
        {
            form = await Request.ReadFormAsync(HttpContext.RequestAborted);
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
            var result = await _studentClient.StageImageAsync(
                stream, file.ContentType ?? "image/jpeg", HttpContext.RequestAborted);

            if (!result.Success)
            {
                return BadRequest(new { success = false, message = result.ErrorMessage });
            }

            var partId = result.StagingPath.Split('/')[2];
            _logger.LogDebug("Upload part saved via HTTP: {PartId}, Size: {Size}", partId, file.Length);

            return Ok(new { partId, ossPath = result.StagingPath, size = file.Length });
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to stage image");
            return BadRequest(new { success = false, message = "图片保存失败，请重试" });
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

        if (MistakeImages.IsRetiredConversationPath(objectPath) || MistakeImages.IsSharedOriginalPath(objectPath)) return NotFound();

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
