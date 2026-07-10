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
    protected override string LocalStoragePrefix => "teacher";
    protected override string DefaultOrigin => "http://localhost:5173";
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
    public async Task<IActionResult> SendSmsCode([FromBody] SmsSendCodeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length != 11)
        {
            return BadRequest(new { success = false, message = "手机号格式不正确" });
        }

        var result = await _smsService.SendAsync(request.Phone, "teacher");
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

        // Quick check by phone first; if found, proceed to Identity verification.
        // If NOT found by phone, we still proceed with Identity verification and
        // check by userId afterwards — the teacher record may have been created
        // via GrantTeacherRole without a valid phone value.
        var knownByPhone = _teacherDb.IsTeacherByPhone(request.Phone);

        try
        {
            var response = await TokenExchange.ExchangeAsync(
                new IdentityTokenRequest(request.Phone, request.Code, RefreshToken: null, ClientType: "teacher"),
                cancellationToken);

            if (!response.Success)
            {
                return Ok(new TeacherLoginResponse
                {
                    Success = false,
                    Message = response.Message
                });
            }

            // Determine teacher status: check by userId (from JWT) first, then phone.
            var isTeacher = knownByPhone;
            var userId = response.UserInfo?.UserId;

            if (!isTeacher && !string.IsNullOrWhiteSpace(userId))
            {
                isTeacher = _teacherDb.IsTeacherByUserId(userId);
            }

            if (!isTeacher)
            {
                return Ok(new TeacherLoginResponse
                {
                    Success = false,
                    Message = "该账号暂无教师权限，请联系管理员开通",
                    IsTeacher = false
                });
            }

            // Back-fill phone and userId into the teacher record.
            if (!string.IsNullOrWhiteSpace(userId))
            {
                _teacherDb.UpdateUserId(request.Phone, userId);
            }

            // Verify the JWT contains the teacher role (set by Identity callback).
            var jwtHasRole = response.UserInfo != null && response.UserInfo.Roles.Any(r =>
                string.Equals(r, "teacher", StringComparison.OrdinalIgnoreCase));

            if (!jwtHasRole)
            {
                _logger.LogError("Teacher role not found in JWT for phone {Phone}, callback may not be registered or failed", request.Phone);
                return Ok(new TeacherLoginResponse
                {
                    Success = false,
                    Message = "教师权限验证失败，请确认回调服务已正确配置",
                    IsTeacher = false
                });
            }

            var teacherSubjects = _teacherDb.GetSubjectsByUserId(response.UserInfo!.UserId);
            var loginResult = new TeacherLoginResponse
            {
                Success = true,
                Message = response.Message,
                AccessToken = response.AccessToken,
                RefreshToken = response.RefreshToken,
                ExpiresIn = response.ExpiresIn,
                ExpiresAt = response.ExpiresAt,
                IsTeacher = isTeacher,
                UserInfo = response.UserInfo == null ? null : new TeacherUserInfo
                {
                    UserId = response.UserInfo.UserId,
                    Username = response.UserInfo.Username,
                    Phone = request.Phone,
                    AuthMethod = response.UserInfo.AuthMethod,
                    Roles = response.UserInfo.Roles.ToList(),
                    Subjects = teacherSubjects,
                    SubjectsName = Mappings.SubjectsToNames(teacherSubjects)
                }
            };

            var students = await _studentInfoFetcher.FetchAsync(userId ?? string.Empty, cancellationToken);
            loginResult.HasStudent = students.Count > 0;
            loginResult.Students = students;

            return Ok(loginResult);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Identity service call failed, Phone: {Phone}", request.Phone);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("check-teacher")]
    [AllowAnonymous]
    public async Task<IActionResult> CheckTeacher()
    {
        return await CheckRoleCore();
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

        var teacherSubjects = _teacherDb.GetSubjectsByUserId(userId);
        var loginResult = new TeacherLoginResponse
        {
            Success = true,
            IsTeacher = isTeacher,
            Message = isTeacher && teacherSubjects.Count == 0 ? "您的账号尚未分配科目，请联系管理员设置后再使用" : string.Empty,
            UserInfo = new TeacherUserInfo
            {
                UserId = userId,
                Username = username,
                Phone = phone,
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
