using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Database;
using TeacherWebApi.Database.Entity;
using TeacherWebApi.Models;

namespace TeacherWebApi.Controllers;

[Route("api/admin")]
[ApiController]
public class AdminController : ControllerBase
{
    private readonly TeacherDbService _teacherDb;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        TeacherDbService teacherDb,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AdminController> logger)
    {
        _teacherDb = teacherDb;
        _httpClientFactory = httpClientFactory;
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

    [HttpGet("identity-users")]
    [AllowAnonymous]
    public async Task<IActionResult> SearchIdentityUsers([FromQuery] string? keyword, [FromQuery] int? page, [FromQuery] int? pageSize)
    {
        var authResult = ValidateAdminRequest();
        if (authResult != null) return authResult;

        var gatewayAddress = _configuration["IdentityService:Authority"];
        var gatewayAppId = _configuration["IdentityService:AppId"];
        var gatewayAppSecret = _configuration["IdentityService:AppSecret"];

        if (string.IsNullOrWhiteSpace(gatewayAddress) || string.IsNullOrWhiteSpace(gatewayAppId) || string.IsNullOrWhiteSpace(gatewayAppSecret))
        {
            return Ok(new { success = true, data = new List<IdentityUserItem>(), total = 0, message = "Identity service not configured" });
        }

        try
        {
            var client = _httpClientFactory.CreateClient("IdentityService");
            var normalizedPage = page.GetValueOrDefault(1) < 1 ? 1 : page.GetValueOrDefault(1);
            var normalizedPageSize = Math.Clamp(pageSize.GetValueOrDefault(20), 1, 100);

            var url = $"{gatewayAddress.TrimEnd('/')}/api/gateway/users/search?username={Uri.EscapeDataString(keyword ?? "")}&page={normalizedPage}&pageSize={normalizedPageSize}";

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("X-Admin-AppId", gatewayAppId);
            request.Headers.Add("X-Admin-AppSecret", gatewayAppSecret);

            var response = await client.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Identity gateway search failed: {StatusCode}", response.StatusCode);
                return Ok(new { success = true, data = new List<IdentityUserItem>(), total = 0, message = "Identity service unavailable" });
            }

            var gatewayResult = await response.Content.ReadFromJsonAsync<GatewaySearchResponse>();
            if (gatewayResult == null)
            {
                return Ok(new { success = true, data = new List<IdentityUserItem>(), total = 0 });
            }

            var users = gatewayResult.Items?.Select(u =>
            {
                var isTeacher = _teacherDb.IsTeacherByUserId(u.UserId);
                return new IdentityUserItem(
                    u.UserId,
                    u.Username,
                    u.Phone,
                    u.DisplayName,
                    u.IsActive,
                    isTeacher);
            }).ToList() ?? [];

            return Ok(new { success = true, data = users, total = gatewayResult.Total, page = gatewayResult.Page, pageSize = gatewayResult.PageSize });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to search identity users");
            return Ok(new { success = true, data = new List<IdentityUserItem>(), total = 0, message = "Identity service unavailable" });
        }
    }

    [HttpPost("identity-users/{userId}/grant-teacher")]
    [AllowAnonymous]
    public async Task<IActionResult> GrantTeacherRole(string userId)
    {
        var authResult = ValidateAdminRequest();
        if (authResult != null) return authResult;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest(new { success = false, message = "UserId is required" });
        }

        var existing = _teacherDb.GetByUserId(userId);
        if (existing != null)
        {
            return Ok(new { success = false, message = "User is already a teacher", data = existing });
        }

        string? phone = null;
        string? displayName = null;

        var gatewayAddress = _configuration["IdentityService:Authority"];
        var gatewayAppId = _configuration["IdentityService:AppId"];
        var gatewayAppSecret = _configuration["IdentityService:AppSecret"];

        if (!string.IsNullOrWhiteSpace(gatewayAddress) && !string.IsNullOrWhiteSpace(gatewayAppId) && !string.IsNullOrWhiteSpace(gatewayAppSecret))
        {
            try
            {
                var client = _httpClientFactory.CreateClient("IdentityService");
                var url = $"{gatewayAddress.TrimEnd('/')}/api/gateway/users/batch";
                var request = new HttpRequestMessage(HttpMethod.Post, url);
                request.Headers.Add("X-Admin-AppId", gatewayAppId);
                request.Headers.Add("X-Admin-AppSecret", gatewayAppSecret);
                request.Content = JsonContent.Create(new List<string> { userId });

                var response = await client.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    var batchResult = await response.Content.ReadFromJsonAsync<List<GatewayUserItem>>();
                    var userInfo = batchResult?.FirstOrDefault();
                    if (userInfo != null)
                    {
                        phone = userInfo.Phone;
                        displayName = userInfo.DisplayName;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch user info from Identity for UserId={UserId}", userId);
            }
        }

        var teacher = _teacherDb.AddTeacherByUserId(userId, phone, displayName);
        _logger.LogInformation("Teacher granted: UserId={UserId}, Phone={Phone}", userId, phone);

        return Ok(new { success = true, data = teacher });
    }

    [HttpPost("identity-users/{userId}/revoke-teacher")]
    [AllowAnonymous]
    public IActionResult RevokeTeacherRole(string userId)
    {
        var authResult = ValidateAdminRequest();
        if (authResult != null) return authResult;

        var removed = _teacherDb.RemoveTeacherByUserId(userId);
        if (!removed)
        {
            return Ok(new { success = false, message = "User is not a teacher" });
        }

        _logger.LogInformation("Teacher revoked: UserId={UserId}", userId);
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
