using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Contract.Protos;
using System.Security.Claims;

namespace Ruoyu.Study.PortalAuthBff.Shared.Controllers;

/// <summary>
/// Shared <c>POST api/student/set-default</c> endpoint extracted from user_portal and
/// teacher_portal (byte-level identical apart from namespace and the <c>sub</c> claim fallback).
/// </summary>
[Route("api/student")]
[ApiController]
public class SetDefaultStudentController : ControllerBase
{
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentClient;
    private readonly ILogger<SetDefaultStudentController> _logger;

    public SetDefaultStudentController(
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
        ILogger<SetDefaultStudentController> logger)
    {
        _studentClient = studentClient;
        _logger = logger;
    }

    [HttpPost("set-default")]
    public async Task<IActionResult> SetDefault([FromBody] Ruoyu.Study.PortalAuthBff.Shared.Models.SetDefaultStudentRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            return BadRequest(new { success = false, message = "缺少学生ID" });
        }

        try
        {
            var grpcRequest = new Ruoyu.Study.Student.Contract.Protos.SetDefaultStudentRequest
            {
                StudentId = request.StudentId,
                IdentityAccountId = userId
            };

            var grpcResponse = await _studentClient.SetDefaultStudentAsync(grpcRequest, cancellationToken: cancellationToken);

            return Ok(new { success = grpcResponse.Success, message = grpcResponse.Success ? "设置成功" : grpcResponse.ErrorMessage });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "设置默认学生失败, StudentId: {StudentId}", request.StudentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }
}
