using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeUploadBff.Shared.Models;
using Ruoyu.Study.Student.Contract.Protos;
using System.Net.Http.Json;
using System.Security.Claims;
using WebApi.Models;

namespace WebApi.Controllers;

[Route("api/auth")]
[ApiController]
public class AuthController : ControllerBase
{
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentClient;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AuthController> logger)
    {
        _studentClient = studentClient;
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

        try
        {
            var appId = _configuration["IdentityService:AppId"] ?? string.Empty;
            var appSecret = _configuration["IdentityService:AppSecret"] ?? string.Empty;

            using var httpClient = _httpClientFactory.CreateClient("IdentityService");
            if (!string.IsNullOrEmpty(appId))
            {
                httpClient.DefaultRequestHeaders.Add("X-Admin-AppId", appId);
                httpClient.DefaultRequestHeaders.Add("X-Admin-AppSecret", appSecret);
            }

            var smsRequest = new { phone = request.Phone, clientType = "user" };
            using var httpResponse = await httpClient.PostAsJsonAsync("/api/auth/sms-code", smsRequest);

            if (!httpResponse.IsSuccessStatusCode)
            {
                _logger.LogError("Identity sms-code call failed: {StatusCode}, Phone: {Phone}", httpResponse.StatusCode, request.Phone);
                return Ok(new { success = false, message = "验证码发送失败" });
            }

            var response = await httpResponse.Content.ReadFromJsonAsync<IdentitySmsCodeResponse>();
            if (response != null && response.Success)
            {
                return Ok(new { success = true, message = "验证码已发送" });
            }

            _logger.LogWarning("Identity sms-code returned failure, Phone: {Phone}, Message: {Message}", request.Phone, response?.Message);
            return Ok(new { success = false, message = "验证码发送失败" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Identity sms-code call failed, Phone: {Phone}", request.Phone);
            return Ok(new { success = false, message = "验证码发送失败" });
        }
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
            var appId = _configuration["IdentityService:AppId"] ?? string.Empty;
            var appSecret = _configuration["IdentityService:AppSecret"] ?? string.Empty;

            using var httpClient = _httpClientFactory.CreateClient("IdentityService");
            if (!string.IsNullOrEmpty(appId))
            {
                httpClient.DefaultRequestHeaders.Add("X-Admin-AppId", appId);
                httpClient.DefaultRequestHeaders.Add("X-Admin-AppSecret", appSecret);
            }

            var tokenRequest = new IdentityTokenRequest
            {
                GrantType = "sms",
                Phone = request.Phone,
                Code = request.Code
            };

            using var httpResponse = await httpClient.PostAsJsonAsync("/api/auth/token", tokenRequest, cancellationToken);
            httpResponse.EnsureSuccessStatusCode();

            var response = await httpResponse.Content.ReadFromJsonAsync<IdentityTokenResponse>(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("Identity token response is empty");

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

            try
            {
                var userId = response.UserInfo?.UserId ?? string.Empty;
                var studentResponse = await _studentClient.GetStudentsByIdentityAccountIdAsync(
                    new GetStudentsByAccountIdRequest { AccountId = userId },
                    cancellationToken: cancellationToken);

                if (studentResponse.Students.Count == 0)
                {
                    loginResult.HasStudent = false;
                    loginResult.Students = [];
                }
                else
                {
                    loginResult.HasStudent = true;
                    loginResult.Students = studentResponse.Students.Select(p => new StudentInfo
                    {
                        Id = p.Id,
                        Name = p.Name,
                        Grade = (int)p.Grade,
                        GradeName = Mappings.GradeToName((int)p.Grade),
                        IsDefault = p.IsDefault
                    }).ToList();
                }
            }
            catch (RpcException ex)
            {
                _logger.LogWarning(ex, "学生服务查询失败, UserId: {UserId}", response.UserInfo?.UserId ?? "unknown");
                loginResult.HasStudent = false;
                loginResult.Students = [];
            }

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

        try
        {
            var studentResponse = await _studentClient.GetStudentsByIdentityAccountIdAsync(
                new GetStudentsByAccountIdRequest { AccountId = userId },
                cancellationToken: cancellationToken);

            if (studentResponse.Students.Count == 0)
            {
                loginResult.HasStudent = false;
                loginResult.Students = [];
            }
            else
            {
                loginResult.HasStudent = true;
                loginResult.Students = studentResponse.Students.Select(p => new StudentInfo
                {
                    Id = p.Id,
                    Name = p.Name,
                    Grade = (int)p.Grade,
                    GradeName = Mappings.GradeToName((int)p.Grade),
                    IsDefault = p.IsDefault
                }).ToList();
            }
        }
        catch (RpcException ex)
        {
            _logger.LogWarning(ex, "学生服务查询失败, UserId: {UserId}", userId);
            loginResult.HasStudent = false;
            loginResult.Students = [];
        }

        return Ok(loginResult);
    }

    [HttpGet("check-teacher")]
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

        var teacherPortalUrl = _configuration["TeacherPortal:InternalUrl"] ?? "http://localhost:5004";
        var adminApiKey = _configuration["TeacherPortal:AdminApiKey"] ?? "";

        if (string.IsNullOrWhiteSpace(adminApiKey))
        {
            return Ok(new { isTeacher = false });
        }

        try
        {
            using var httpClient = _httpClientFactory.CreateClient("TeacherPortal");
            httpClient.DefaultRequestHeaders.Add("X-Admin-Key", adminApiKey);
            httpClient.Timeout = TimeSpan.FromSeconds(3);

            var response = await httpClient.GetAsync(
                $"{teacherPortalUrl}/api/auth/check-teacher?userId={Uri.EscapeDataString(userId)}&phone={Uri.EscapeDataString(phone)}");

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
        var ssoPath = _configuration["TeacherPortal:SsoPath"] ?? "/api/auth/sso";
        return Ok(new { url = "", ssoPath });
    }
}
