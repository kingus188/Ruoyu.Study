using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Database;
using TeacherWebApi.Models;

namespace TeacherWebApi.Controllers;

[Route("api/admin")]
[ApiController]
public class AdminController : ControllerBase
{
    private readonly TeacherDbService _teacherDb;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        TeacherDbService teacherDb,
        IConfiguration configuration,
        ILogger<AdminController> logger)
    {
        _teacherDb = teacherDb;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet("teachers")]
    [AllowAnonymous]
    public IActionResult GetTeachers()
    {
        var authResult = ValidateAdminRequest();
        if (authResult != null) return authResult;

        var teachers = _teacherDb.GetAllTeachers();
        return Ok(new { success = true, data = teachers });
    }

    [HttpPost("teachers")]
    [AllowAnonymous]
    public IActionResult AddTeacher([FromBody] AddTeacherRequest request)
    {
        var authResult = ValidateAdminRequest();
        if (authResult != null) return authResult;

        if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length != 11)
        {
            return BadRequest(new { success = false, message = "手机号格式不正确" });
        }

        var existing = _teacherDb.GetByPhone(request.Phone);
        if (existing != null)
        {
            return Ok(new { success = false, message = "该手机号已是教师账号", data = existing });
        }

        var teacher = _teacherDb.AddTeacher(request.Phone, request.Username);
        _logger.LogInformation("Teacher added: Phone={Phone}, Username={Username}", request.Phone, request.Username);

        return Ok(new { success = true, data = teacher });
    }

    [HttpDelete("teachers/{phone}")]
    [AllowAnonymous]
    public IActionResult RemoveTeacher(string phone)
    {
        var authResult = ValidateAdminRequest();
        if (authResult != null) return authResult;

        var removed = _teacherDb.RemoveTeacher(phone);
        if (!removed)
        {
            return Ok(new { success = false, message = "该手机号不是教师账号" });
        }

        _logger.LogInformation("Teacher removed: Phone={Phone}", phone);
        return Ok(new { success = true });
    }

    private IActionResult? ValidateAdminRequest()
    {
        var adminApiKey = _configuration["Admin:ApiKey"];
        if (string.IsNullOrWhiteSpace(adminApiKey))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        if (!HttpContext.Request.Headers.TryGetValue("X-Admin-Key", out var key) || key != adminApiKey)
        {
            return Unauthorized();
        }

        return null;
    }
}
