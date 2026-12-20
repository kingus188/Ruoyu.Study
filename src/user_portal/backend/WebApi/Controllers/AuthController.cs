using Ruoyu.Study.PortalAuthBff.Shared.Sessions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using System.Security.Claims;
using WebApi.Models;
using WebApi.Services;

namespace WebApi.Controllers;

[Route("api/auth")]
[ApiController]
public class AuthController : ControllerBase
{
    private readonly IStudentInfoFetcher _studentInfoFetcher;
    private readonly IIdentitySmsService _smsService;
    private readonly IIdentityTokenExchange _tokenExchange;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        IStudentInfoFetcher studentInfoFetcher,
        IIdentitySmsService smsService,
        IIdentityTokenExchange tokenExchange,
        IHttpClientFactory httpClientFactory,
        ILogger<AuthController> logger)
    {
        _studentInfoFetcher = studentInfoFetcher;
        _smsService = smsService;
        _tokenExchange = tokenExchange;
        _httpClientFactory = httpClientFactory;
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

        var result = await _smsService.SendAsync(request.Phone, "user", cancellationToken);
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
    public Task<IActionResult> SmsLogin([FromBody] SmsLoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Phone) || string.IsNullOrWhiteSpace(request.Code))
        {
            return Task.FromResult<IActionResult>(BadRequest(new LoginResponse
            {
                Success = false,
                Message = "手机号和验证码不能为空"
            }));
        }

        return LoginAsync(IdentityTokenRequest.ForSms(request.Phone, request.Code, "user"), cancellationToken);
    }

    [HttpPost("password-login")]
    [AllowAnonymous]
    public Task<IActionResult> PasswordLogin([FromBody] PasswordLoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Task.FromResult<IActionResult>(BadRequest(new LoginResponse
            {
                Success = false,
                Message = "账号和密码不能为空"
            }));
        }

        return LoginAsync(IdentityTokenRequest.ForPassword(request.Username, request.Password, "user"), cancellationToken);
    }

    private async Task<IActionResult> LoginAsync(IdentityTokenRequest request, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            request = BrowserSession.Bind(HttpContext, request);
            var response = await _tokenExchange.ExchangeAsync(request, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (request.Grant == IdentityTokenGrant.Sms && !response.Success && response.Reason == IdentitySmsFailureReason.Disabled)
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, code = "SMS_LOGIN_DISABLED", message = "短信登录已停用，请使用账号密码登录" });

            if (!response.Success)
            {
                return Ok(new LoginResponse
                {
                    Success = false,
                    Message = response.Message
                });
            }

            if (response.UserInfo == null || string.IsNullOrWhiteSpace(response.UserInfo.UserId)
                || string.IsNullOrWhiteSpace(response.AccessToken))
            {
                _logger.LogError("Identity token exchange returned an incomplete successful response.");
                return StatusCode(StatusCodes.Status502BadGateway);
            }

            var loginResult = new LoginResponse
            {
                Success = true,
                Message = response.Message,
                AccessToken = response.AccessToken,
                RefreshToken = response.RefreshToken,
                ExpiresIn = response.ExpiresIn,
                ExpiresAt = response.ExpiresAt,
                UserInfo = new WebApi.Models.UserInfo
                {
                    UserId = response.UserInfo.UserId,
                    Username = response.UserInfo.Username,
                    AuthMethod = response.UserInfo.AuthMethod
                }
            };

            var userId = response.UserInfo.UserId;
            var membership = await TeacherMembership.ReadAsync(_httpClientFactory, userId,
                request.Grant == IdentityTokenGrant.Sms ? request.Phone : null, $"Bearer {response.AccessToken}", cancellationToken);
            if (membership == null) return StatusCode(503);
            loginResult.IsTeacher = membership.IsTeacher;
            loginResult.StudentPortalEnabled = membership.StudentPortalEnabled;
            loginResult.HasStudent = false;
            loginResult.Students = [];
            if (!loginResult.IsTeacher || membership.StudentPortalEnabled) await LoadStudentAccessAsync(loginResult, userId, cancellationToken);

            if (await PortalSessions.SaveAsync(HttpContext,response,false,cancellationToken))
                loginResult.RefreshToken = null;
            BrowserSession.Complete(HttpContext, request, response);
            return Ok(loginResult);
        }
        catch (HttpRequestException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _logger.LogError("Identity token exchange failed.");
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    private async Task LoadStudentAccessAsync(LoginResponse result, string userId, CancellationToken cancellationToken)
    {
        try
        {
            result.Students = await _studentInfoFetcher.FetchStrictAsync(userId, cancellationToken);
            result.StudentLookupConfirmed = true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Student access lookup failed. ErrorType={ErrorType}", ex.GetType().Name);
            result.Students = [];
        }
        result.HasStudent = result.Students.Count > 0;
    }

    [HttpPost("sso")]
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Sso([FromBody] SsoRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken) && !Request.Headers.ContainsKey("X-Portal-Session")) return BadRequest();
        if (Request.Headers["Sec-Fetch-Site"] == "cross-site") return Forbid();
        try
        {
            var response = await PortalSessions.SwitchAsync(HttpContext,
                _tokenExchange, request.RefreshToken, "user", cancellationToken);
            if (response == null) return Unauthorized();
            var membership = HttpContext.Items[typeof(TeacherMembership)] as TeacherMembership;
            var result = new LoginResponse
            {
                IsTeacher = membership?.IsTeacher == true, StudentPortalEnabled = membership?.StudentPortalEnabled == true,
                Success = true, AccessToken = response.AccessToken, RefreshToken = response.RefreshToken,
                ExpiresIn = response.ExpiresIn, ExpiresAt = response.ExpiresAt,
                UserInfo = new WebApi.Models.UserInfo
                {
                    UserId = response.UserInfo!.UserId, Username = response.UserInfo.Username,
                    AuthMethod = response.UserInfo.AuthMethod
                },
            };
            await LoadStudentAccessAsync(result, response.UserInfo.UserId, cancellationToken);
            if (!result.StudentLookupConfirmed) return StatusCode(StatusCodes.Status503ServiceUnavailable);
            if (!result.Students!.Any(student => !string.IsNullOrWhiteSpace(student.Id))) return Forbid();
            if (string.IsNullOrWhiteSpace(request.RefreshToken))
            {
                if (!await PortalSessions.SaveAsync(HttpContext,response,true,cancellationToken)) return Unauthorized();
                result.RefreshToken = null;
            }
            return Ok(result);
        }
        catch (HttpRequestException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _logger.LogError("Identity Portal switch request failed.");
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("me")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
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

        var loginResult = new LoginResponse
        {
            Success = true,
            UserInfo = new WebApi.Models.UserInfo
            {
                UserId = userId,
                Username = username,
                AuthMethod = User.FindFirst("auth_method")?.Value ?? "Token"
            }
        };

        var membership = await TeacherMembership.ReadCallerAsync(HttpContext, _httpClientFactory);
        if (membership == null) return StatusCode(503);
        loginResult.IsTeacher = membership.IsTeacher;
        loginResult.StudentPortalEnabled = membership.StudentPortalEnabled;
        loginResult.HasStudent = false;
        loginResult.Students = [];
        if (!loginResult.IsTeacher || membership.StudentPortalEnabled) await LoadStudentAccessAsync(loginResult, userId, cancellationToken);
        return Ok(loginResult);
    }

    [HttpGet("check-teacher")]
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CheckTeacher(CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value
                     ?? string.Empty;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var membership = await TeacherMembership.ReadCallerAsync(HttpContext, _httpClientFactory);
        return membership != null ? Ok(new { isTeacher = membership.IsTeacher, studentPortalEnabled = membership.StudentPortalEnabled }) : StatusCode(503);
    }
}
