using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;

namespace TeacherWebApi.Controllers;

[Route("api/image")]
[ApiController]
public class ImageController : ControllerBase
{
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentClient;
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _mistakeClient;
    private readonly ILogger<ImageController> _logger;

    public ImageController(
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
        MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
        ILogger<ImageController> logger)
    {
        _studentClient = studentClient;
        _mistakeClient = mistakeClient;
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

        try
        {
            string presignedUrl;

            if (objectPath.StartsWith("mistakes/", StringComparison.OrdinalIgnoreCase))
            {
                var grpcResponse = await _mistakeClient.GetPresignedUrlAsync(
                    new Ruoyu.Study.Mistake.Contract.Protos.GetPresignedUrlRequest
                    {
                        ObjectPath = objectPath,
                        ExpirySeconds = 3600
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
            _logger.LogError(ex, "获取图片预签名URL失败, Path: {Path}", objectPath);
            return new StatusCodeResult(StatusCodes.Status502BadGateway);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "图片加载失败, Path: {Path}, Size: {Size}", objectPath, sizeStr);
            return NotFound();
        }
    }
}
