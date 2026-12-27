using Ruoyu.Study.PortalAuthBff.Shared.Sessions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeReviewBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using System.Security.Claims;
using TeacherWebApi.Database;
using TeacherWebApi.Models;

namespace TeacherWebApi.Controllers;

[Route("api/auth")]
[ApiController]
public class AuthController : PortalSsoControllerBase
{
    private readonly IIdentitySmsService _smsService;
    private readonly IStudentInfoFetcher _studentInfoFetcher;
    private readonly TeacherDbService _teacherDb;
    private readonly ILogger<AuthController> _logger;

    protected override string Role => "teacher";
    protected override string RoleFieldName => "isTeacher";

    public AuthController(
        IIdentitySmsService smsService,
        IIdentityTokenExchange tokenExchange,
        IRoleStore roleStore,
        IStudentInfoFetcher studentInfoFetcher,
        TeacherDbService teacherDb,
        ILogger<AuthController> logger)
        : base(tokenExchange, roleStore, logger)
    {
        _smsService = smsService;
        _studentInfoFetcher = studentInfoFetcher;
        _teacherDb = teacherDb;
        _logger = logger;
    }

    [HttpPost("send-sms-code")]
    [AllowAnonymous]
    public async Task<IActionResult> SendSmsCode([FromBody] SmsSendCodeRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length != 11)
        {
            return BadRequest(new { success = false, message = "手机号格式不正确" });
        }

        var result = await _smsService.SendAsync(request.Phone, "teacher", cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success && result.Reason == IdentitySmsFailureReason.Disabled)
            return StatusCode(StatusCodes.Status403Forbidden, new { success = false, code = "SMS_LOGIN_DISABLED", message = "短信登录已停用，请使用账号密码登录" });
        if (result.Success)
        {
            return Ok(new { success = true, message = "验证码已发送" });
        }

        return Ok(new { success = false, message = result.ErrorMessage ?? "验证码发送失败" });
    }

    [HttpPost("sms-login")]
    [AllowAnonymous]
    public async Task<IActionResult> SmsLogin([FromBody] SmsLoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Phone) || string.IsNullOrWhiteSpace(request.Code))
        {
            return BadRequest(new TeacherLoginResponse
            {
                Success = false,
                Message = "手机号和验证码不能为空"
            });
        }

        return await LoginAsync(
            IdentityTokenRequest.ForSms(request.Phone, request.Code, "teacher"),
            request.Phone, cancellationToken);
    }

    [HttpPost("password-login")]
    [AllowAnonymous]
    public async Task<IActionResult> PasswordLogin([FromBody] PasswordLoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new TeacherLoginResponse
            {
                Success = false,
                Message = "账号和密码不能为空"
            });
        }

        return await LoginAsync(
            IdentityTokenRequest.ForPassword(request.Username, request.Password, "teacher"),
            verifiedPhone: null, cancellationToken);
    }

    private async Task<IActionResult> LoginAsync(
        IdentityTokenRequest request, string? verifiedPhone, CancellationToken cancellationToken)
    {
        IdentityTokenResponse response;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            request = BrowserSession.Bind(HttpContext, request);
            response = await TokenExchange.ExchangeAsync(request, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (request.Grant == IdentityTokenGrant.Sms && !response.Success && response.Reason == IdentitySmsFailureReason.Disabled)
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, code = "SMS_LOGIN_DISABLED", message = "短信登录已停用，请使用账号密码登录" });
        }
        catch (HttpRequestException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _logger.LogError("Identity service login request failed.");
            return StatusCode(StatusCodes.Status502BadGateway);
        }

        if (!response.Success)
        {
            return Ok(new TeacherLoginResponse { Success = false, Message = response.Message });
        }

        var userInfo = response.UserInfo;
        if (userInfo == null || string.IsNullOrWhiteSpace(userInfo.UserId)
            || string.IsNullOrWhiteSpace(response.AccessToken))
        {
            _logger.LogError("Identity service returned an incomplete successful login response.");
            return StatusCode(StatusCodes.Status502BadGateway);
        }

        var result = await CompleteLoginAsync(response, userInfo, verifiedPhone, cancellationToken);
        if (result is OkObjectResult { Value: TeacherLoginResponse { Success: true } login })
        {
            if (await PortalSessions.SaveAsync(HttpContext,response,false,cancellationToken)) login.RefreshToken = null;
            BrowserSession.Complete(HttpContext, request, response);
        }
        return result;
    }

    protected override async Task<IActionResult> CompleteSsoAsync(
        IdentityTokenResponse response, CancellationToken cancellationToken)
    {
        var result = await CompleteLoginAsync(response, response.UserInfo!, null, cancellationToken);
        if (result is OkObjectResult { Value: TeacherLoginResponse { Success: true } login }
            && Request.Headers.ContainsKey("X-Portal-Session"))
        {
            if (!await PortalSessions.SaveAsync(HttpContext,response,true,cancellationToken)) return Unauthorized();
            login.RefreshToken = null;
        }
        return result;
    }

    private async Task<IActionResult> CompleteLoginAsync(IdentityTokenResponse response,
        IdentityUserInfo userInfo, string? verifiedPhone, CancellationToken cancellationToken)
    {
        var userId = userInfo.UserId;
        var isTeacher = _teacherDb.IsTeacherByUserId(userId)
            || (verifiedPhone != null && _teacherDb.IsTeacherByPhone(verifiedPhone));
        if (!isTeacher)
        {
            return Ok(new TeacherLoginResponse
            {
                Success = false,
                Message = "该账号暂无教师权限，请联系管理员开通",
                IsTeacher = false
            });
        }

        if (userInfo.Roles?.Any(r => string.Equals(r, "teacher", StringComparison.OrdinalIgnoreCase)) != true)
        {
            _logger.LogError("Teacher role not found in Identity login response.");
            return Ok(new TeacherLoginResponse
            {
                Success = false,
                Message = "教师权限验证失败，请确认回调服务已正确配置",
                IsTeacher = false
            });
        }

        // Only a successfully authenticated SMS phone may update the existing mapping.
        if (verifiedPhone != null)
        {
            _teacherDb.UpdateUserId(verifiedPhone, userId);
        }

        var teacher = _teacherDb.GetByUserId(userId);
        var teacherSubjects = teacher?.Subjects.Select(s => s.Subject).Order().ToList() ?? [];
        var students = await _studentInfoFetcher.FetchAsync(userId, cancellationToken);
        return Ok(new TeacherLoginResponse
        {
            Success = true,
            Message = response.Message,
            AccessToken = response.AccessToken,
            RefreshToken = response.RefreshToken,
            ExpiresIn = response.ExpiresIn,
            ExpiresAt = response.ExpiresAt,
            IsTeacher = true,
            UserInfo = new TeacherUserInfo
            {
                UserId = userId,
                Username = userInfo.Username,
                DisplayName = teacher?.Username,
                Phone = verifiedPhone ?? teacher?.Phone ?? string.Empty,
                AuthMethod = userInfo.AuthMethod,
                Roles = userInfo.Roles.ToList(),
                Subjects = teacherSubjects,
                SubjectsName = Mappings.SubjectsToNames(teacherSubjects)
            },
            HasStudent = students.Count > 0,
            Students = students
        });
    }

    [AllowAnonymous, HttpPost("mcp-membership"), RequestSizeLimit(4096)]
    public IActionResult McpMembership(McpMembershipRequest request, [FromServices] IConfiguration config)
    {
        if (!request.IsValid(config["MistakeService:ApiKey"], Request.Headers[McpMembershipRequest.Header].ToString()))
            return Unauthorized();
        var assigned = _teacherDb.IsTeacherByUserId(request.UserId);
        var isTeacher = assigned
            || (!string.IsNullOrWhiteSpace(request.Phone) && _teacherDb.IsTeacherByPhone(request.Phone));
        // Phone-based compatibility never conveys the authority to delegate a subject.
        var subjects = assigned ? _teacherDb.GetSubjectsByUserId(request.UserId).Distinct().Order().ToArray() : [];
        return Ok(new { isTeacher, subjects, studentPortalEnabled = isTeacher && _teacherDb.HasStudentPortalAccess(request.UserId) });
    }

    [HttpGet("check-teacher")]
    [Authorize]
    public async Task<IActionResult> CheckTeacher()
    {
        var isTeacher = await CheckRequestedRoleAsync();
        var callerId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        var enabled = isTeacher && !string.IsNullOrWhiteSpace(callerId) && Request.Query["userId"] == callerId
            && _teacherDb.HasStudentPortalAccess(callerId);
        return Ok(new Dictionary<string, object> { ["isTeacher"] = isTeacher, ["studentPortalEnabled"] = enabled });
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var username = User.FindFirst(ClaimTypes.Name)?.Value
                       ?? User.FindFirst("unique_name")?.Value
                       ?? string.Empty;
        var phone = User.FindFirst("phone")?.Value
                    ?? User.FindFirst("phone_number")?.Value
                    ?? string.Empty;

        var jwtRoles = User.FindAll(ClaimTypes.Role)
            .Concat(User.FindAll("role"))
            .Select(c => c.Value)
            .ToList();
        var isTeacher = jwtRoles.Contains("teacher", StringComparer.OrdinalIgnoreCase);

        if (!isTeacher && !string.IsNullOrWhiteSpace(userId))
        {
            isTeacher = _teacherDb.IsTeacherByUserId(userId);
        }

        if (!isTeacher && !string.IsNullOrWhiteSpace(phone))
        {
            isTeacher = _teacherDb.IsTeacherByPhone(phone);
        }

        var teacher = _teacherDb.GetByUserId(userId);
        var teacherSubjects = teacher?.Subjects.Select(s => s.Subject).Order().ToList() ?? [];
        var loginResult = new TeacherLoginResponse
        {
            Success = true,
            IsTeacher = isTeacher,
            Message = isTeacher && teacherSubjects.Count == 0 ? "您的账号尚未分配科目，请联系管理员设置后再使用" : string.Empty,
            UserInfo = new TeacherUserInfo
            {
                UserId = userId,
                Username = username,
                DisplayName = teacher?.Username,
                Phone = string.IsNullOrWhiteSpace(phone) ? teacher?.Phone ?? string.Empty : phone,
                AuthMethod = User.FindFirst("auth_method")?.Value ?? "Token",
                Roles = jwtRoles,
                Subjects = teacherSubjects,
                SubjectsName = Mappings.SubjectsToNames(teacherSubjects)
            }
        };

        var students = await _studentInfoFetcher.FetchAsync(userId, cancellationToken);
        loginResult.HasStudent = students.Count > 0;
        loginResult.Students = students;

        return Ok(loginResult);
    }
}
