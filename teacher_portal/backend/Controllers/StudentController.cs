using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Student.Contract.Protos;
using System.Security.Claims;
using TeacherWebApi.Models;

namespace TeacherWebApi.Controllers;

[Route("api/student")]
[ApiController]
public class StudentController : ControllerBase
{
    private readonly StudentManagementGrpcService.StudentManagementGrpcServiceClient _studentClient;
    private readonly ILogger<StudentController> _logger;

    public StudentController(
        StudentManagementGrpcService.StudentManagementGrpcServiceClient studentClient,
        ILogger<StudentController> logger)
    {
        _studentClient = studentClient;
        _logger = logger;
    }

    [HttpPost("set-default")]
    public async Task<IActionResult> SetDefault([FromBody] Models.SetDefaultStudentRequest request, CancellationToken cancellationToken)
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
