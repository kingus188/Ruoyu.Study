using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeReviewBff.Shared.Models;
using Ruoyu.Study.Student.Contract.Protos;
using System.Net.Http.Json;
using System.Security.Claims;
using TeacherWebApi.Database;
using TeacherWebApi.Models;

namespace TeacherWebApi.Controllers;

[Route("api/auth")]
[ApiController]
public class AuthController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentClient;
    private readonly TeacherDbService _teacherDb;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        IHttpClientFactory httpClientFactory,
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
        TeacherDbService teacherDb,
        IConfiguration configuration,
        ILogger<AuthController> logger)
    {
        _httpClientFactory = httpClientFactory;
        _studentClient = studentClient;
        _teacherDb = teacherDb;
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
            var authority = _configuration["IdentityService:Authority"];
            var appId = _configuration["IdentityService:AppId"];
            var appSecret = _configuration["IdentityService:AppSecret"];

            using var client = _httpClientFactory.CreateClient("IdentityService");
            var url = $"{authority.TrimEnd('/')}/api/auth/sms-code";
            var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
            httpRequest.Headers.Add("X-Admin-AppId", appId);
            httpRequest.Headers.Add("X-Admin-AppSecret", appSecret);
            httpRequest.Content = JsonContent.Create(new { phone = request.Phone, clientType = "teacher" });

            var httpResponse = await client.SendAsync(httpRequest);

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
            return BadRequest(new TeacherLoginResponse
            {
                Success = false,
                Message = "手机号和验证码不能为空"
            });
        }

        if (!_teacherDb.IsTeacherByPhone(request.Phone))
        {
            return Ok(new TeacherLoginResponse
            {
                Success = false,
                Message = "该账号暂无教师权限，请联系管理员开通",
                IsTeacher = false
            });
        }

        try
        {
            var authority = _configuration["IdentityService:Authority"];
            var appId = _configuration["IdentityService:AppId"];
            var appSecret = _configuration["IdentityService:AppSecret"];

            using var client = _httpClientFactory.CreateClient("IdentityService");
            var url = $"{authority.TrimEnd('/')}/api/auth/token";
            var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
            httpRequest.Headers.Add("X-Admin-AppId", appId);
            httpRequest.Headers.Add("X-Admin-AppSecret", appSecret);
            httpRequest.Content = JsonContent.Create(new IdentityTokenRequest
            {
                GrantType = "sms",
                Phone = request.Phone,
                Code = request.Code
            });

            var httpResponse = await client.SendAsync(httpRequest, cancellationToken);
            if (!httpResponse.IsSuccessStatusCode)
            {
                _logger.LogError("Identity service call failed: {StatusCode}, Phone: {Phone}", httpResponse.StatusCode, request.Phone);
                return StatusCode(StatusCodes.Status502BadGateway);
            }

            var response = await httpResponse.Content.ReadFromJsonAsync<IdentityTokenResponse>(cancellationToken: cancellationToken);
            if (response == null)
            {
                _logger.LogError("Identity service returned empty response, Phone: {Phone}", request.Phone);
                return StatusCode(StatusCodes.Status502BadGateway);
            }

            if (!response.Success)
            {
                return Ok(new TeacherLoginResponse
                {
                    Success = false,
                    Message = response.Message
                });
            }

            if (response.UserInfo != null && !string.IsNullOrWhiteSpace(response.UserInfo.UserId))
            {
                _teacherDb.UpdateUserId(request.Phone, response.UserInfo.UserId);
            }

            var isTeacher = false;
            if (response.UserInfo != null && response.UserInfo.Roles.Count > 0)
            {
                isTeacher = response.UserInfo.Roles.Any(r =>
                    string.Equals(r, "teacher", StringComparison.OrdinalIgnoreCase));
            }

            if (!isTeacher)
            {
                _logger.LogError("Teacher role not found in JWT for phone {Phone}, callback may not be registered or failed", request.Phone);
                return Ok(new TeacherLoginResponse
                {
                    Success = false,
                    Message = "教师权限验证失败，请确认回调服务已正确配置",
                    IsTeacher = false
                });
            }

            var teacherSubjects = _teacherDb.GetSubjectsByUserId(response.UserInfo.UserId);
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
            _logger.LogError(ex, "Identity service call failed, Phone: {Phone}", request.Phone);
            return StatusCode(StatusCodes.Status502BadGateway);
        }
    }

    [HttpPost("callback")]
    [AllowAnonymous]
    public IActionResult Callback([FromBody] CallbackRequest request)
    {
        _logger.LogInformation("Identity callback received for user_id: {UserId}", request.UserId);

        if (string.IsNullOrWhiteSpace(request.UserId))
        {
            return Ok(new CallbackResponse());
        }

        var isTeacher = _teacherDb.IsTeacherByUserId(request.UserId);
        if (!isTeacher)
        {
            return Ok(new CallbackResponse());
        }

        return Ok(new CallbackResponse
        {
            Roles = ["teacher"]
        });
    }

    [HttpPost("sso")]
    [AllowAnonymous]
    public async Task<IActionResult> Sso(CancellationToken cancellationToken)
    {
        var allowedOrigins = _configuration.GetSection("Sso:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173"];
        var origin = HttpContext.Request.Headers.Origin.ToString();
        if (!string.IsNullOrWhiteSpace(origin) && !allowedOrigins.Contains(origin))
        {
            _logger.LogWarning("SSO request rejected from disallowed origin: {Origin}", origin);
            return Forbid();
        }

        var frontendBasePath = ResolveFrontendBasePath();

        var refreshToken = HttpContext.Request.Form["refreshToken"].ToString();
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return BadRequest("Missing refresh token");
        }

        try
        {
            var authority = _configuration["IdentityService:Authority"];
            var appId = _configuration["IdentityService:AppId"];
            var appSecret = _configuration["IdentityService:AppSecret"];

            using var client = _httpClientFactory.CreateClient("IdentityService");
            var url = $"{authority.TrimEnd('/')}/api/auth/token";
            var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
            httpRequest.Headers.Add("X-Admin-AppId", appId);
            httpRequest.Headers.Add("X-Admin-AppSecret", appSecret);
            httpRequest.Content = JsonContent.Create(new IdentityTokenRequest
            {
                GrantType = "refresh_token",
                RefreshToken = refreshToken
            });

            var httpResponse = await client.SendAsync(httpRequest, cancellationToken);
            httpResponse.EnsureSuccessStatusCode();

            var response = await httpResponse.Content.ReadFromJsonAsync<IdentityTokenResponse>(cancellationToken: cancellationToken);

            if (response == null || !response.Success)
            {
                _logger.LogWarning("SSO token exchange failed: {Message}", response?.Message ?? "empty response");
                return Content(
                    "<html><body><script>" +
                    "localStorage.removeItem('teacherAuthToken');" +
                    "localStorage.removeItem('teacherRefreshToken');" +
                    "localStorage.removeItem('teacherData');" +
                    $"window.location.href='{frontendBasePath}?sso=failed';" +
                    "</script></body></html>",
                    "text/html");
            }

            var isTeacher = response.UserInfo?.Roles.Any(r =>
                string.Equals(r, "teacher", StringComparison.OrdinalIgnoreCase)) ?? false;

            if (!isTeacher)
            {
                _logger.LogWarning("SSO user {UserId} does not have teacher role", response.UserInfo?.UserId);
                return Content(
                    "<html><body><script>" +
                    "localStorage.removeItem('teacherAuthToken');" +
                    "localStorage.removeItem('teacherRefreshToken');" +
                    "localStorage.removeItem('teacherData');" +
                    $"window.location.href='{frontendBasePath}?sso=no_permission';" +
                    "</script></body></html>",
                    "text/html");
            }

            var accessToken = response.AccessToken;
            var newRefreshToken = response.RefreshToken;

            var ssoPayload = new
            {
                accessToken,
                refreshToken = newRefreshToken,
                userInfo = new
                {
                    userInfo = new
                    {
                        userId = response.UserInfo?.UserId ?? "",
                        username = response.UserInfo?.Username ?? "",
                        phone = "",
                        authMethod = response.UserInfo?.AuthMethod ?? "",
                        roles = response.UserInfo?.Roles.ToList() ?? []
                    },
                    isTeacher
                },
                redirectUrl = frontendBasePath
            };
            var payloadJson = System.Text.Json.JsonSerializer.Serialize(ssoPayload);

            _logger.LogInformation("SSO login success for user {UserId}", response.UserInfo?.UserId);

            return Content(
                "<html><body><script>" +
                "(function(){" +
                "var d=JSON.parse('" + payloadJson + "');" +
                "localStorage.setItem('teacherAuthToken',d.accessToken);" +
                "localStorage.setItem('teacherRefreshToken',d.refreshToken);" +
                "localStorage.setItem('teacherData',JSON.stringify(d.userInfo));" +
                "localStorage.setItem('refreshToken',d.refreshToken);" +
                "window.location.href=d.redirectUrl;" +
                "})()" +
                "</script></body></html>",
                "text/html");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SSO token exchange error");
            return Content(
                "<html><body><script>" +
                $"window.location.href='{frontendBasePath}?sso=error';" +
                "</script></body></html>",
                "text/html");
        }
    }

    [HttpGet("check-teacher")]
    [AllowAnonymous]
    public IActionResult CheckTeacher()
    {
        var authResult = ValidateAdminRequest();
        if (authResult != null) return authResult;

        var userId = HttpContext.Request.Query["userId"].ToString();
        var phone = HttpContext.Request.Query["phone"].ToString();

        var isTeacher = false;
        if (!string.IsNullOrWhiteSpace(userId))
            isTeacher = _teacherDb.IsTeacherByUserId(userId);
        if (!isTeacher && !string.IsNullOrWhiteSpace(phone))
            isTeacher = _teacherDb.IsTeacherByPhone(phone);

        return Ok(new { isTeacher });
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

    private string ResolveFrontendBasePath()
    {
        var referer = HttpContext.Request.Headers.Referer.ToString();
        if (!string.IsNullOrWhiteSpace(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var refererUri))
        {
            var path = refererUri.AbsolutePath;
            var apiIndex = path.IndexOf("/api/", StringComparison.OrdinalIgnoreCase);
            if (apiIndex > 0)
            {
                return path[..apiIndex].TrimEnd('/') + "/";
            }
        }

        var configuredBase = _configuration["Deployment:BasePath"] ?? "/";
        return configuredBase.TrimEnd('/') + "/";
    }
}
