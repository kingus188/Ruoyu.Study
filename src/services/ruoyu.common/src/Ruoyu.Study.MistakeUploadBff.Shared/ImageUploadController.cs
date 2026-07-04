using System.Security.Cryptography;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;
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
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentClient;
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _mistakeClient;
    private readonly ILogger<ImageUploadController> _logger;
    private readonly IMemoryCache _memoryCache;

    // TTL for the staging-path → SHA-256 cache entry. Must comfortably exceed the
    // typical time between upload-part and upload/append-images in the same session.
    private static readonly TimeSpan HashCacheTtl = TimeSpan.FromHours(1);

    public ImageUploadController(
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
        MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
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

            var grpcRequest = new StageImageRequest
            {
                ImageData = Google.Protobuf.ByteString.CopyFrom(imageData),
                ContentType = file.ContentType ?? "image/jpeg"
            };

            var grpcResponse = await _studentClient.StageImageAsync(grpcRequest);

            if (!grpcResponse.Success)
            {
                return BadRequest(new { success = false, message = grpcResponse.ErrorMessage });
            }

            _memoryCache.Set(grpcResponse.StagingPath, hashHex, HashCacheTtl);

            var partId = grpcResponse.StagingPath.Split('/')[2];
            _logger.LogDebug("Upload part saved via gRPC: {PartId}, Size: {Size}", partId, file.Length);

            return Ok(new { partId, ossPath = grpcResponse.StagingPath, size = file.Length });
        }
        catch (RpcException ex)
        {
            _logger.LogWarning(ex, "上传片段保存失败, StatusCode: {StatusCode}", ex.StatusCode);
            return StatusCode(StatusCodes.Status502BadGateway, new { success = false, message = "图片保存服务暂不可用" });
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

            var grpcRequest = new UploadImagesByPathsRequest
            {
                StudentId = request.StudentId,
            };
            grpcRequest.StagingPaths.AddRange(stagingPaths);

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

            if (allHashesCached)
            {
                grpcRequest.ClientHashes.AddRange(clientHashes);
            }

            var grpcResponse = await _studentClient.UploadImagesByPathsAsync(grpcRequest, cancellationToken: cancellationToken);

            var response = new ImageUploadResponse
            {
                Success = grpcResponse.Success,
                Message = grpcResponse.Success ? "上传成功" : "部分图片已存在于系统中",
                UploadRecordId = grpcResponse.Record?.Id ?? string.Empty,
                ImageCount = grpcResponse.Record?.ImageEntries.Count ?? 0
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
            return new StatusCodeResult(StatusCodes.Status502BadGateway);
        }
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

        try
        {
            string presignedUrl;

            if (objectPath.StartsWith("mistakes/", StringComparison.OrdinalIgnoreCase))
            {
                var grpcResponse = await _mistakeClient.GetPresignedUrlAsync(
                    new Ruoyu.Study.Mistake.Contract.Protos.GetPresignedUrlRequest
                    {
                        ObjectPath = objectPath,
                        ExpirySeconds = 3600,
                        Size = sizeStr
                    }, cancellationToken: cancellationToken);
                presignedUrl = grpcResponse.Url;
            }
            else
            {
                var grpcResponse = await _studentClient.GetPresignedUrlAsync(
                    new Ruoyu.Study.Student.Contract.Protos.GetPresignedUrlRequest
                    {
                        ObjectPath = objectPath,
                        ExpirySeconds = 3600,
                        Size = sizeStr
                    }, cancellationToken: cancellationToken);
                presignedUrl = grpcResponse.Url;
            }

            if (string.IsNullOrWhiteSpace(presignedUrl))
            {
                return NotFound();
            }

            return Redirect(presignedUrl);
        }
        catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            _logger.LogWarning("图片不存在, Path: {Path}", objectPath);
            return NotFound();
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取图片预签名URL失败, Path: {Path}, StatusCode: {StatusCode}", objectPath, ex.StatusCode);
            return new StatusCodeResult(StatusCodes.Status502BadGateway);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "图片加载失败, Path: {Path}, Size: {Size}", objectPath, sizeStr);
            return NotFound();
        }
    }
}
