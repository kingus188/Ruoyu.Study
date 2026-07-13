using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeUploadBff.Shared.Models;

namespace WebApi.Controllers;

[Route("api/student")]
[ApiController]
public class StudentController : ControllerBase
{
    private readonly IStudentHttpClient _studentClient;
    private readonly ILogger<StudentController> _logger;

    public StudentController(
        IStudentHttpClient studentClient,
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
            var result = await _studentClient.GetStudentOpenSubjectsAsync(studentId, true, cancellationToken);

            var subjects = result.Subjects.Select(s => new
            {
                subject = s.Subject,
                subjectName = Mappings.SubjectToName(s.Subject),
                isActive = s.IsActive
            }).ToList();

            return Ok(new { success = true, data = subjects });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "获取开通学科失败, StudentId: {StudentId}", studentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }
}
