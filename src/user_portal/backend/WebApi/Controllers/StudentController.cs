using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeUploadBff.Shared.Models;
using Ruoyu.Study.Student.Contract.Protos;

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
}
