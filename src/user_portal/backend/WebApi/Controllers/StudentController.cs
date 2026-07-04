using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeUploadBff.Shared.Models;
using Ruoyu.Study.Student.Contract.Protos;
using System.Security.Claims;
using WebApi.Models;

namespace WebApi.Controllers;

[Route("api/student")]
[ApiController]
public class StudentController : ControllerBase
{
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentClient;
    private readonly ILogger<StudentController> _logger;

    public StudentController(
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
        ILogger<StudentController> logger)
    {
        _studentClient = studentClient;
        _logger = logger;
    }

    [HttpGet("open-subjects")]
    public async Task<IActionResult> GetOpenSubjects(CancellationToken cancellationToken)
    {
        var studentId = Request.Query["studentId"].ToString();
        if (string.IsNullOrWhiteSpace(studentId))
            return BadRequest(new { success = false, message = "缺少学生ID" });

        try
        {
            var grpcResponse = await _studentClient.GetStudentOpenSubjectsAsync(
                new GetStudentOpenSubjectsRequest { StudentId = studentId, ActiveOnly = true },
                cancellationToken: cancellationToken);

            var subjects = grpcResponse.Subjects.Select(s => new
            {
                subject = s.Subject,
                subjectName = Mappings.SubjectToName(s.Subject),
                isActive = s.IsActive
            }).ToList();

            return Ok(new { success = true, data = subjects });
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "获取开通学科失败, StudentId: {StudentId}", studentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("set-default")]
    public async Task<IActionResult> SetDefault([FromBody] WebApi.Models.SetDefaultStudentRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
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
