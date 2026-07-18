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
    public async Task<IActionResult> SendSmsCode([FromBody] SmsSendCodeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length != 11)
        {
            return BadRequest(new { success = false, message = "手机号格式不正确" });
        }

        var result = await _smsService.SendAsync(request.Phone, "user");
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
            return BadRequest(new LoginResponse
            {
                Success = false,
                Message = "手机号和验证码不能为空"
            });
        }

        try
        {
            var response = await _tokenExchange.ExchangeAsync(
                new IdentityTokenRequest(request.Phone, request.Code, RefreshToken: null, ClientType: "user"),
                cancellationToken);

            if (!response.Success)
            {
                return Ok(new LoginResponse
                {
                    Success = false,
                    Message = response.Message
                });
            }

            var loginResult = new LoginResponse
            {
                Success = true,
                Message = response.Message,
                AccessToken = response.AccessToken,
                RefreshToken = response.RefreshToken,
                ExpiresIn = response.ExpiresIn,
                ExpiresAt = response.ExpiresAt,
                UserInfo = response.UserInfo == null ? null : new WebApi.Models.UserInfo
                {
                    UserId = response.UserInfo.UserId,
                    Username = response.UserInfo.Username,
                    AuthMethod = response.UserInfo.AuthMethod
                }
            };

            var userId = response.UserInfo?.UserId ?? string.Empty;
            var students = await _studentInfoFetcher.FetchAsync(userId, cancellationToken);
            loginResult.HasStudent = students.Count > 0;
            loginResult.Students = students;

            return Ok(loginResult);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "身份服务调用失败, Phone: {Phone}", request.Phone);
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

        var students = await _studentInfoFetcher.FetchAsync(userId, cancellationToken);
        loginResult.HasStudent = students.Count > 0;
        loginResult.Students = students;

        return Ok(loginResult);
    }

    [HttpGet("check-teacher")]
    [Authorize]
    public async Task<IActionResult> CheckTeacher()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value
                     ?? string.Empty;
        var phone = User.FindFirst("phone")?.Value
                    ?? User.FindFirst("phone_number")?.Value
                    ?? string.Empty;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Ok(new { isTeacher = false });
        }

        var teacherPortalUrl = _configuration["TeacherPortal:Url"] ?? "http://localhost:5004";

        try
        {
            using var httpClient = _httpClientFactory.CreateClient("TeacherPortal");
            httpClient.Timeout = TimeSpan.FromSeconds(3);

            // Passthrough the caller's JWT so Teacher Portal can authorize the request
            // via its [Authorize] policy on the check-teacher endpoint.
            var request = new HttpRequestMessage(HttpMethod.Get,
                $"{teacherPortalUrl}/api/auth/check-teacher?userId={Uri.EscapeDataString(userId)}&phone={Uri.EscapeDataString(phone)}");
            var authorization = Request.Headers.Authorization.ToString();
            if (!string.IsNullOrEmpty(authorization))
            {
                request.Headers.TryAddWithoutValidation("Authorization", authorization);
            }

            var response = await httpClient.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
                return Ok(new { isTeacher = result.GetProperty("isTeacher").GetBoolean() });
            }

            return Ok(new { isTeacher = false });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Check-teacher request failed");
            return Ok(new { isTeacher = false });
        }
    }

    [HttpGet("teacher-portal-config")]
    [AllowAnonymous]
    public IActionResult GetTeacherPortalConfig()
    {
        // Returns the configured TeacherPortal:PublicUrl (browser-facing absolute URL, e.g.
        // https://ry.zhoufan.asia) so the frontend builds a cross-origin form POST and the
        // SSO response HTML executes under Teacher Portal's origin — see
        // docs/modules/Auth/TeacherCheck/03-DESIGN.md for the full rationale.
        //
        // DO NOT return TeacherPortal:Url here — it is the internal docker-network URL
        // (e.g. http://ruoyu-teacher-portal-api:5004) used only for server-to-server calls
        // like CheckTeacher; the browser cannot resolve it.
        //
        // When PublicUrl is unset (local dev), url falls back to "" and the frontend uses
        // a relative "/teacher{ ssoPath }" path via the vite proxy. This relative mode
        // cannot achieve true cross-origin SSO and is for local debugging only.
        var url = _configuration["TeacherPortal:PublicUrl"] ?? string.Empty;
        var ssoPath = _configuration["TeacherPortal:SsoPath"] ?? "/api/auth/sso";
        return Ok(new { url, ssoPath });
    }
}
