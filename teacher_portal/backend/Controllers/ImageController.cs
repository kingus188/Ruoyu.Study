using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Oss;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

[Route("api/image")]
[ApiController]
public class ImageController : ControllerBase
{
    private readonly IOssService _ossService;
    private readonly ThumbnailService _thumbnailService;
    private readonly ILogger<ImageController> _logger;

    public ImageController(
        IOssService ossService,
        ThumbnailService thumbnailService,
        ILogger<ImageController> logger)
    {
        _ossService = ossService;
        _thumbnailService = thumbnailService;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetImage(CancellationToken cancellationToken)
    {
        var objectPath = Request.Query["path"].ToString();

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
                return NotFound();
            }

            stream = await _ossService.DownloadAsync(objectPath);
            var streamLength = stream.Length;

            if (streamLength == 0)
            {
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
