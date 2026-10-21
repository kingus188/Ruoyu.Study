using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeReviewBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using System.Security.Claims;
using AssistantWebApi.Database;
using AssistantWebApi.Models;

namespace AssistantWebApi.Controllers;

[Route("api/auth")]
[ApiController]
public class AuthController : PortalSsoControllerBase
{
    private readonly IIdentitySmsService _smsService;
    private readonly IStudentInfoFetcher _studentInfoFetcher;
    private readonly AssistantDbService _assistantDb;
    private readonly ILogger<AuthController> _logger;

    protected override string Role => "assistant";
    protected override string RoleFieldName => "isAssistant";

    public AuthController(
        IIdentitySmsService smsService,
        IIdentityTokenExchange tokenExchange,
        IRoleStore roleStore,
        IStudentInfoFetcher studentInfoFetcher,
        AssistantDbService assistantDb,
        ILogger<AuthController> logger)
        : base(tokenExchange, roleStore, logger)
    {
        _smsService = smsService;
        _studentInfoFetcher = studentInfoFetcher;
        _assistantDb = assistantDb;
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

        var result = await _smsService.SendAsync(request.Phone, "assistant", cancellationToken);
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
            return BadRequest(new AssistantLoginResponse
            {
                Success = false,
                Message = "手机号和验证码不能为空"
            });
        }

        return await LoginAsync(
            IdentityTokenRequest.ForSms(request.Phone, request.Code, "assistant"),
            request.Phone,
            cancellationToken);
    }

    [HttpPost("password-login")]
    [AllowAnonymous]
    public async Task<IActionResult> PasswordLogin([FromBody] PasswordLoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new AssistantLoginResponse
            {
                Success = false,
                Message = "账号和密码不能为空"
            });
        }

        return await LoginAsync(
            IdentityTokenRequest.ForPassword(request.Username, request.Password, "assistant"),
            verifiedPhone: null,
            cancellationToken);
    }

    private async Task<IActionResult> LoginAsync(
        IdentityTokenRequest request,
        string? verifiedPhone,
        CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var response = await TokenExchange.ExchangeAsync(request, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (request.Grant == IdentityTokenGrant.Sms && !response.Success && response.Reason == IdentitySmsFailureReason.Disabled)
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, code = "SMS_LOGIN_DISABLED", message = "短信登录已停用，请使用账号密码登录" });
            if (!response.Success)
            {
                return Ok(new AssistantLoginResponse { Success = false, Message = response.Message });
            }

            var userInfo = response.UserInfo;
            if (userInfo == null || string.IsNullOrWhiteSpace(userInfo.UserId)
                || string.IsNullOrWhiteSpace(response.AccessToken))
            {
                _logger.LogError("Identity service returned an incomplete successful login response.");
                return StatusCode(StatusCodes.Status502BadGateway);
            }

            return await CompleteLoginAsync(response, userInfo, verifiedPhone, cancellationToken);
        }
        catch (HttpRequestException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _logger.LogError("Identity service login request failed.");
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    protected override Task<IActionResult> CompleteSsoAsync(
        IdentityTokenResponse response, CancellationToken cancellationToken) =>
        CompleteLoginAsync(response, response.UserInfo!, null, cancellationToken);

    private async Task<IActionResult> CompleteLoginAsync(
        IdentityTokenResponse response,
        IdentityUserInfo userInfo,
        string? verifiedPhone,
        CancellationToken cancellationToken)
    {
        var userId = userInfo.UserId;
        var isAssistant = _assistantDb.IsAssistantByUserId(userId);
        // Only an authenticated SMS phone may use the legacy membership lookup.
        if (!isAssistant && !string.IsNullOrWhiteSpace(verifiedPhone))
        {
            isAssistant = _assistantDb.IsAssistantByPhone(verifiedPhone);
        }

        if (!isAssistant)
        {
            return Ok(new AssistantLoginResponse
            {
                Success = false,
                Message = "该账号暂无助教权限，请联系管理员开通",
                IsAssistant = false
            });
        }

        var hasRole = userInfo.Roles?.Any(r =>
            string.Equals(r, "assistant", StringComparison.OrdinalIgnoreCase)) == true;
        if (!hasRole)
        {
            _logger.LogError("Assistant role not found in the authenticated Identity response.");
            return Ok(new AssistantLoginResponse
            {
                Success = false,
                Message = "助教权限验证失败，请确认回调服务已正确配置",
                IsAssistant = false
            });
        }

        // Preserve the SMS compatibility path after both membership and role checks.
        // Password login has no verified phone and must never rewrite account mappings.
        if (!string.IsNullOrWhiteSpace(verifiedPhone))
        {
            _assistantDb.UpdateUserId(verifiedPhone, userId);
        }

        var assistantSubjects = _assistantDb.GetSubjectsByUserId(userId);
        var students = await _studentInfoFetcher.FetchAsync(userId, cancellationToken);
        return Ok(new AssistantLoginResponse
        {
            Success = true,
            Message = response.Message,
            AccessToken = response.AccessToken,
            RefreshToken = response.RefreshToken,
            ExpiresIn = response.ExpiresIn,
            ExpiresAt = response.ExpiresAt,
            IsAssistant = true,
            UserInfo = new AssistantUserInfo
            {
                UserId = userId,
                Username = userInfo.Username,
                Phone = verifiedPhone ?? _assistantDb.GetByUserId(userId)?.Phone ?? string.Empty,
                AuthMethod = userInfo.AuthMethod,
                Roles = userInfo.Roles!.ToList(),
                Subjects = assistantSubjects,
                SubjectsName = Mappings.SubjectsToNames(assistantSubjects)
            },
            HasStudent = students.Count > 0,
            Students = students
        });
    }

    [HttpGet("check-assistant")]
    [Authorize]
    public async Task<IActionResult> CheckAssistant()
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
        var isAssistant = jwtRoles.Contains("assistant", StringComparer.OrdinalIgnoreCase);

        if (!isAssistant && !string.IsNullOrWhiteSpace(userId))
        {
            isAssistant = _assistantDb.IsAssistantByUserId(userId);
        }

        if (!isAssistant && !string.IsNullOrWhiteSpace(phone))
        {
            isAssistant = _assistantDb.IsAssistantByPhone(phone);
        }

        var assistantSubjects = _assistantDb.GetSubjectsByUserId(userId);
        var loginResult = new AssistantLoginResponse
        {
            Success = true,
            IsAssistant = isAssistant,
            Message = isAssistant && assistantSubjects.Count == 0 ? "您的账号尚未分配科目，请联系管理员设置后再使用" : string.Empty,
            UserInfo = new AssistantUserInfo
            {
                UserId = userId,
                Username = username,
                Phone = phone,
                AuthMethod = User.FindFirst("auth_method")?.Value ?? "Token",
                Roles = jwtRoles,
                Subjects = assistantSubjects,
                SubjectsName = Mappings.SubjectsToNames(assistantSubjects)
            }
        };

        var students = await _studentInfoFetcher.FetchAsync(userId, cancellationToken);
        loginResult.HasStudent = students.Count > 0;
        loginResult.Students = students;

        return Ok(loginResult);
    }
}
