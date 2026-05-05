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
            return BadRequest(new { success = false, message = "Invalid phone number format" });
        }

        var existing = _teacherDb.GetByPhone(request.Phone);
        if (existing != null)
        {
            return Ok(new { success = false, message = "Phone number is already a teacher account", data = existing });
        }

        var teacher = _teacherDb.AddTeacher(request.Phone, request.Username);
        _logger.LogInformation("Teacher added: Phone={Phone}, Username={Username}", request.Phone, request.Username);

        return Ok(new { success = true, data = teacher });
    }

    [HttpPost("teachers/by-user")]
    [AllowAnonymous]
    public IActionResult AddTeacherByUserId([FromBody] AddTeacherByUserIdRequest request)
    {
        var authResult = ValidateAdminRequest();
        if (authResult != null) return authResult;

        if (string.IsNullOrWhiteSpace(request.UserId))
        {
            return BadRequest(new { success = false, message = "UserId is required" });
        }

        var existing = _teacherDb.GetByUserId(request.UserId);
        if (existing != null)
        {
            return Ok(new { success = false, message = "User is already a teacher account", data = existing });
        }

        if (!string.IsNullOrWhiteSpace(request.Phone))
        {
            var existingByPhone = _teacherDb.GetByPhone(request.Phone);
            if (existingByPhone != null)
            {
                if (string.IsNullOrWhiteSpace(existingByPhone.UserId))
                {
                    _teacherDb.UpdateUserId(request.Phone, request.UserId);
                    existingByPhone.UserId = request.UserId;
                    return Ok(new { success = true, data = existingByPhone, message = "Linked existing phone record to userId" });
                }
                return Ok(new { success = false, message = "Phone number is already bound to another teacher account", data = existingByPhone });
            }
        }

        var teacher = _teacherDb.AddTeacherByUserId(request.UserId, request.Phone, request.Username);
        _logger.LogInformation("Teacher added by userId: UserId={UserId}, Phone={Phone}, Username={Username}", request.UserId, request.Phone, request.Username);

        return Ok(new { success = true, data = teacher });
    }

    [HttpDelete("teachers/by-user/{userId}")]
    [AllowAnonymous]
    public IActionResult RemoveTeacherByUserId(string userId)
    {
        var authResult = ValidateAdminRequest();
        if (authResult != null) return authResult;

        var removed = _teacherDb.RemoveTeacherByUserId(userId);
        if (!removed)
        {
            return Ok(new { success = false, message = "User is not a teacher account" });
        }

        _logger.LogInformation("Teacher removed: UserId={UserId}", userId);
        return Ok(new { success = true });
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
            return Ok(new { success = false, message = "Phone number is not a teacher account" });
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
