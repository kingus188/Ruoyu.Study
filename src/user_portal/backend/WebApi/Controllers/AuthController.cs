using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using System.Net.Http.Json;
using System.Security.Claims;
using WebApi.Models;

namespace WebApi.Controllers;

[Route("api/auth")]
[ApiController]
public class AuthController : ControllerBase
{
    private readonly IStudentInfoFetcher _studentInfoFetcher;
    private readonly IIdentitySmsService _smsService;
    private readonly IIdentityTokenExchange _tokenExchange;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        IStudentInfoFetcher studentInfoFetcher,
        IIdentitySmsService smsService,
        IIdentityTokenExchange tokenExchange,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AuthController> logger)
    {
        _studentInfoFetcher = studentInfoFetcher;
        _smsService = smsService;
        _tokenExchange = tokenExchange;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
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
            await LoadStudentAccessAsync(loginResult, userId, cancellationToken);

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
        if (string.IsNullOrWhiteSpace(request.RefreshToken)) return BadRequest();
        if (Request.Headers["Sec-Fetch-Site"] == "cross-site") return Forbid();
        try
        {
            var response = await PortalSwitchGrant.ExchangeAsync(
                _tokenExchange, User, request.RefreshToken, "user", cancellationToken);
            if (response == null) return Unauthorized();
            var result = new LoginResponse
            {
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

        await LoadStudentAccessAsync(loginResult, userId, cancellationToken);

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
        var phone = User.FindFirst("phone")?.Value
                    ?? User.FindFirst("phone_number")?.Value
                    ?? string.Empty;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var teacherPortalUrl = _configuration["TeacherPortal:Url"] ?? "http://localhost:5004";

        try
        {
            using var httpClient = _httpClientFactory.CreateClient("TeacherPortal");
            httpClient.Timeout = TimeSpan.FromSeconds(3);

            // Passthrough the caller's JWT so Teacher Portal can authorize the request
            // via its [Authorize] policy on the check-teacher endpoint.
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"{teacherPortalUrl}/api/auth/check-teacher?userId={Uri.EscapeDataString(userId)}&phone={Uri.EscapeDataString(phone)}");
            var authorization = Request.Headers.Authorization.ToString();
            if (!string.IsNullOrEmpty(authorization))
            {
                request.Headers.TryAddWithoutValidation("Authorization", authorization);
            }

            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(cancellationToken);
                return Ok(new { isTeacher = result.GetProperty("isTeacher").GetBoolean() });
            }

            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Teacher access lookup failed. ErrorType={ErrorType}", ex.GetType().Name);
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpGet("teacher-portal-config")]
    [AllowAnonymous]
    public IActionResult GetTeacherPortalConfig()
    {
        // url is intentionally empty: user_portal and teacher_portal are deployed under the
        // same domain (e.g. https://ry.zhoufan.asia) with teacher_portal at the /teacher/ path
        // prefix. The frontend builds a relative "/teacher{ ssoPath }" form action, which the
        // browser resolves against the current origin. Same-origin → localStorage is shared,
        // so SSO response HTML's localStorage.setItem('teacherAuthToken', ...) is readable by
        // teacher_portal. Changing the deployment domain requires NO config update.
        var ssoPath = _configuration["TeacherPortal:SsoPath"] ?? "/api/auth/sso";
        return Ok(new { url = "", ssoPath });
    }
}
