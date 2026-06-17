using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using System.Security.Claims;
using Xunit;
using Moq;
using TeacherWebApi.Controllers;
using TeacherWebApi.Models;
using QuantumZhou.Identity.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;
using Grpc.Core;

namespace TeacherWebApi.Tests;

public class AuthControllerTests : TestBase
{
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        _controller = new AuthController(
            _mockAuthClient.Object,
            _mockStudentClient.Object,
            _mockTeacherDbService.Object,
            _mockConfiguration.Object,
            _mockAuthLogger.Object
        );
        SetupControllerContext();
    }

    private void SetupControllerContext()
    {
        var httpContext = new DefaultHttpContext();
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    private void SetupHttpContextWithForm(Dictionary<string, string> formData, string? origin = null)
    {
        var formCollection = new FormCollection(
            formData.ToDictionary(k => k.Key, v => new StringValues(v.Value))
        );
        var httpContext = new DefaultHttpContext
        {
            Request =
            {
                Form = formCollection,
                ContentType = "application/x-www-form-urlencoded"
            }
        };
        if (origin != null)
            httpContext.Request.Headers.Origin = origin;

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    private void SetupHttpContextWithQueryAndHeaders(Dictionary<string, string> queryParams, Dictionary<string, string> headers)
    {
        var httpContext = new DefaultHttpContext();
        var queryCollection = new QueryCollection(
            queryParams.ToDictionary(k => k.Key, v => new StringValues(v.Value))
        );
        httpContext.Request.Query = queryCollection;
        foreach (var header in headers)
            httpContext.Request.Headers[header.Key] = header.Value;

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    private void SetupHttpContextWithClaims(List<Claim> claims)
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
        };
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    private AsyncUnaryCall<TokenResponse> CreateTokenResponseCall(TokenResponse response)
    {
        return new AsyncUnaryCall<TokenResponse>(
            Task.FromResult(response),
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { });
    }

    private AsyncUnaryCall<StudentListResponse> CreateStudentListResponseCall(StudentListResponse response)
    {
        return new AsyncUnaryCall<StudentListResponse>(
            Task.FromResult(response),
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { });
    }

    private TokenResponse CreateSuccessfulTokenResponse(
        string userId = "user-123",
        string username = "testteacher",
        string phone = "13800138000",
        string[]? roles = null,
        string accessToken = "access-token-123",
        string refreshToken = "refresh-token-123")
    {
        var userInfo = new UserInfo
        {
            UserId = userId,
            Username = username,
            Phone = phone,
            AuthMethod = "sms"
        };
        if (roles != null)
            userInfo.Roles.AddRange(roles);

        return new TokenResponse
        {
            Success = true,
            Message = "OK",
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            ExpiresIn = 3600,
            ExpiresAt = 1735689600,
            UserInfo = userInfo
        };
    }

    // ========== Existing tests ==========

    [Fact]
    public void SendSmsCode_WithValidPhone_ShouldReturnSuccess()
    {
        // Arrange
        var request = new SmsSendCodeRequest { Phone = "13800138000" };

        // Act
        var result = _controller.SendSmsCode(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(200);
    }

    [Fact]
    public void SendSmsCode_WithInvalidPhone_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new SmsSendCodeRequest { Phone = "" };

        // Act
        var result = _controller.SendSmsCode(request) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task SmsLogin_WithEmptyPhoneOrCode_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "", Code = "" };

        // Act
        var result = await _controller.SmsLogin(request, CancellationToken.None) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    // ========== SmsLogin missing tests ==========

    [Fact]
    public async Task SmsLogin_WithNonTeacherPhone_ShouldReturnNoPermission()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "13900139000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13900139000")).Returns(false);

        // Act
        var result = await _controller.SmsLogin(request, CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as TeacherLoginResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeFalse();
        response.IsTeacher.Should().BeFalse();
        response.Message.Should().Contain("教师权限");
    }

    [Fact]
    public async Task SmsLogin_WithGrpcFailure_ShouldReturn502()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "13800138000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13800138000")).Returns(true);
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");
        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var result = await _controller.SmsLogin(request, CancellationToken.None) as StatusCodeResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(502);
    }

    [Fact]
    public async Task SmsLogin_WithNoTeacherRole_ShouldReturnRoleError()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "13800138000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13800138000")).Returns(true);
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");

        var tokenResponse = CreateSuccessfulTokenResponse(roles: new[] { "student" });
        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateTokenResponseCall(tokenResponse));

        // Act
        var result = await _controller.SmsLogin(request, CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as TeacherLoginResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeFalse();
        response.IsTeacher.Should().BeFalse();
        response.Message.Should().Contain("教师权限验证失败");
    }

    [Fact]
    public async Task SmsLogin_Success_ShouldUpdateUserId()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "13800138000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13800138000")).Returns(true);
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");

        var tokenResponse = CreateSuccessfulTokenResponse(userId: "user-456", roles: new[] { "teacher" });
        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateTokenResponseCall(tokenResponse));

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("user-456")).Returns(new List<int> { 1, 2 });

        var studentResponse = new StudentListResponse();
        _mockStudentClient
            .Setup(c => c.GetStudentsByIdentityAccountIdAsync(It.IsAny<GetStudentsByAccountIdRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateStudentListResponseCall(studentResponse));

        // Act
        var result = await _controller.SmsLogin(request, CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        _mockTeacherDbService.Verify(s => s.UpdateUserId("13800138000", "user-456"), Times.Once);
    }

    [Fact]
    public async Task SmsLogin_WithStudentServiceDown_ShouldDegrade()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "13800138000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13800138000")).Returns(true);
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");

        var tokenResponse = CreateSuccessfulTokenResponse(roles: new[] { "teacher" });
        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateTokenResponseCall(tokenResponse));

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("user-123")).Returns(new List<int> { 1 });

        _mockStudentClient
            .Setup(c => c.GetStudentsByIdentityAccountIdAsync(It.IsAny<GetStudentsByAccountIdRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Student service down")));

        // Act
        var result = await _controller.SmsLogin(request, CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as TeacherLoginResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.HasStudent.Should().BeFalse();
    }

    [Fact]
    public async Task SmsLogin_Success_ShouldReturnCompleteResponse()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "13800138000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13800138000")).Returns(true);
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");

        var tokenResponse = CreateSuccessfulTokenResponse(
            userId: "user-789",
            username: "teacher1",
            roles: new[] { "teacher" },
            accessToken: "at-123",
            refreshToken: "rt-456");
        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateTokenResponseCall(tokenResponse));

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("user-789")).Returns(new List<int> { 1, 2 });

        var studentResponse = new StudentListResponse();
        studentResponse.Students.Add(new StudentDto
        {
            Id = "student-1",
            Name = "Student A",
            Grade = Grade.Middle1,
            IsDefault = true
        });
        _mockStudentClient
            .Setup(c => c.GetStudentsByIdentityAccountIdAsync(It.IsAny<GetStudentsByAccountIdRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateStudentListResponseCall(studentResponse));

        // Act
        var result = await _controller.SmsLogin(request, CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as TeacherLoginResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.IsTeacher.Should().BeTrue();
        response.AccessToken.Should().Be("at-123");
        response.RefreshToken.Should().Be("rt-456");
        response.UserInfo.Should().NotBeNull();
        response.UserInfo.UserId.Should().Be("user-789");
        response.UserInfo.Username.Should().Be("teacher1");
        response.UserInfo.Phone.Should().Be("13800138000");
        response.UserInfo.Roles.Should().Contain("teacher");
        response.UserInfo.Subjects.Should().BeEquivalentTo(new List<int> { 1, 2 });
    }

    // ========== SsoLogin tests ==========

    private void SetupSsoAllowedOrigins(string[] origins)
    {
        var configBuilder = new ConfigurationBuilder();
        for (int i = 0; i < origins.Length; i++)
        {
            configBuilder.AddInMemoryCollection(new[] { new KeyValuePair<string, string?>($"Sso:AllowedOrigins:{i}", origins[i]) });
        }
        var config = configBuilder.Build();
        _mockConfiguration.Setup(c => c.GetSection("Sso:AllowedOrigins")).Returns(config.GetSection("Sso:AllowedOrigins"));
    }

    [Fact]
    public async Task Sso_WithDisallowedOrigin_ShouldReturnForbid()
    {
        // Arrange
        SetupSsoAllowedOrigins(new[] { "http://localhost:5173" });

        SetupHttpContextWithForm(
            new Dictionary<string, string> { { "refreshToken", "some-token" } },
            origin: "http://evil-site.com");

        // Act
        var result = await _controller.Sso(CancellationToken.None) as ForbidResult;

        // Assert
        result.Should().NotBeNull();
    }

    [Fact]
    public async Task Sso_WithMissingRefreshToken_ShouldReturnBadRequest()
    {
        // Arrange
        SetupSsoAllowedOrigins(new[] { "http://localhost:5173" });
        _mockConfiguration.Setup(c => c["Deployment:BasePath"]).Returns("/");

        SetupHttpContextWithForm(
            new Dictionary<string, string> { { "refreshToken", "" } },
            origin: "http://localhost:5173");

        // Act
        var result = await _controller.Sso(CancellationToken.None) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task Sso_WithValidTokenAndTeacherRole_ShouldReturnHtml()
    {
        // Arrange
        SetupSsoAllowedOrigins(new[] { "http://localhost:5173" });
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");
        _mockConfiguration.Setup(c => c["Deployment:BasePath"]).Returns("/");

        SetupHttpContextWithForm(
            new Dictionary<string, string> { { "refreshToken", "valid-refresh-token" } },
            origin: "http://localhost:5173");

        var tokenResponse = CreateSuccessfulTokenResponse(
            userId: "sso-user-1",
            username: "ssoTeacher",
            roles: new[] { "teacher" },
            accessToken: "sso-access-token",
            refreshToken: "sso-new-refresh-token");
        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateTokenResponseCall(tokenResponse));

        // Act
        var result = await _controller.Sso(CancellationToken.None) as ContentResult;

        // Assert
        result.Should().NotBeNull();
        result.ContentType.Should().Be("text/html");
        result.Content.Should().Contain("JSON.parse(");
        result.Content.Should().Contain("localStorage.setItem('teacherAuthToken',d.accessToken)");
        result.Content.Should().Contain("localStorage.setItem('teacherRefreshToken',d.refreshToken)");
        result.Content.Should().Contain("localStorage.setItem('teacherData'");
    }

    [Fact]
    public async Task Sso_WithNonTeacherRole_ShouldReturnHtmlWithNoPermission()
    {
        // Arrange
        SetupSsoAllowedOrigins(new[] { "http://localhost:5173" });
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");
        _mockConfiguration.Setup(c => c["Deployment:BasePath"]).Returns("/");

        SetupHttpContextWithForm(
            new Dictionary<string, string> { { "refreshToken", "valid-refresh-token" } },
            origin: "http://localhost:5173");

        var tokenResponse = CreateSuccessfulTokenResponse(roles: new[] { "student" });
        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateTokenResponseCall(tokenResponse));

        // Act
        var result = await _controller.Sso(CancellationToken.None) as ContentResult;

        // Assert
        result.Should().NotBeNull();
        result.ContentType.Should().Be("text/html");
        result.Content.Should().Contain("sso=no_permission");
    }

    [Fact]
    public async Task Sso_WithIdentityError_ShouldReturnHtmlWithError()
    {
        // Arrange
        SetupSsoAllowedOrigins(new[] { "http://localhost:5173" });
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");
        _mockConfiguration.Setup(c => c["Deployment:BasePath"]).Returns("/");

        SetupHttpContextWithForm(
            new Dictionary<string, string> { { "refreshToken", "valid-refresh-token" } },
            origin: "http://localhost:5173");

        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Throws(new Exception("Identity service error"));

        // Act
        var result = await _controller.Sso(CancellationToken.None) as ContentResult;

        // Assert
        result.Should().NotBeNull();
        result.ContentType.Should().Be("text/html");
        result.Content.Should().Contain("sso=error");
    }

    // ========== IdentityCallback tests ==========

    [Fact]
    public void Callback_WithTeacherUserId_ShouldReturnTeacherRole()
    {
        // Arrange
        var request = new CallbackRequest { UserId = "teacher-user-1" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId("teacher-user-1")).Returns(true);

        // Act
        var result = _controller.Callback(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as CallbackResponse;
        response.Should().NotBeNull();
        response.Roles.Should().Contain("teacher");
    }

    [Fact]
    public void Callback_WithNonTeacherUserId_ShouldReturnEmptyRoles()
    {
        // Arrange
        var request = new CallbackRequest { UserId = "non-teacher-user" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId("non-teacher-user")).Returns(false);

        // Act
        var result = _controller.Callback(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as CallbackResponse;
        response.Should().NotBeNull();
        response.Roles.Should().BeEmpty();
    }

    [Fact]
    public void Callback_WithEmptyUserId_ShouldReturnEmptyRoles()
    {
        // Arrange
        var request = new CallbackRequest { UserId = "" };

        // Act
        var result = _controller.Callback(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as CallbackResponse;
        response.Should().NotBeNull();
        response.Roles.Should().BeEmpty();
    }

    // ========== CheckTeacher tests ==========

    [Fact]
    public void CheckTeacher_WithValidAdminKeyAndTeacherUserId_ShouldReturnTrue()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Admin:ApiKey"]).Returns("valid-admin-key");
        SetupHttpContextWithQueryAndHeaders(
            new Dictionary<string, string> { { "userId", "teacher-user-1" } },
            new Dictionary<string, string> { { "X-Admin-Key", "valid-admin-key" } });
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId("teacher-user-1")).Returns(true);

        // Act
        var result = _controller.CheckTeacher() as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var isTeacherProp = result.Value.GetType().GetProperty("isTeacher");
        isTeacherProp.Should().NotBeNull();
        ((bool)isTeacherProp.GetValue(result.Value)!).Should().BeTrue();
    }

    [Fact]
    public void CheckTeacher_WithInvalidAdminKey_ShouldReturn401()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Admin:ApiKey"]).Returns("valid-admin-key");
        SetupHttpContextWithQueryAndHeaders(
            new Dictionary<string, string> { { "userId", "teacher-user-1" } },
            new Dictionary<string, string> { { "X-Admin-Key", "wrong-key" } });

        // Act
        var result = _controller.CheckTeacher() as UnauthorizedResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(401);
    }

    // ========== GetCurrentUser (Me) tests ==========

    [Fact]
    public async Task Me_WithValidToken_ShouldReturnUserInfo()
    {
        // Arrange
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "me-user-1"),
            new(ClaimTypes.Name, "TestTeacher"),
            new("phone", "13800138000"),
            new(ClaimTypes.Role, "teacher"),
            new("auth_method", "sms")
        };
        SetupHttpContextWithClaims(claims);

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("me-user-1")).Returns(new List<int> { 1, 2 });

        var studentResponse = new StudentListResponse();
        studentResponse.Students.Add(new StudentDto
        {
            Id = "student-1",
            Name = "Student A",
            Grade = Grade.Middle1,
            IsDefault = true
        });
        _mockStudentClient
            .Setup(c => c.GetStudentsByIdentityAccountIdAsync(It.IsAny<GetStudentsByAccountIdRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateStudentListResponseCall(studentResponse));

        // Act
        var result = await _controller.Me(CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as TeacherLoginResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.IsTeacher.Should().BeTrue();
        response.UserInfo.Should().NotBeNull();
        response.UserInfo.UserId.Should().Be("me-user-1");
        response.UserInfo.Username.Should().Be("TestTeacher");
        response.UserInfo.Phone.Should().Be("13800138000");
        response.UserInfo.Roles.Should().Contain("teacher");
        response.UserInfo.Subjects.Should().BeEquivalentTo(new List<int> { 1, 2 });
    }

    [Fact]
    public async Task Me_WithNoSubject_ShouldReturnWarningMessage()
    {
        // Arrange
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "me-user-2"),
            new(ClaimTypes.Name, "NoSubjectTeacher"),
            new(ClaimTypes.Role, "teacher"),
        };
        SetupHttpContextWithClaims(claims);

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("me-user-2")).Returns(new List<int>());

        var studentResponse = new StudentListResponse();
        _mockStudentClient
            .Setup(c => c.GetStudentsByIdentityAccountIdAsync(It.IsAny<GetStudentsByAccountIdRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateStudentListResponseCall(studentResponse));

        // Act
        var result = await _controller.Me(CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as TeacherLoginResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.IsTeacher.Should().BeTrue();
        response.Message.Should().Contain("尚未分配科目");
    }

    [Fact]
    public async Task Me_WithStudentServiceDown_ShouldDegrade()
    {
        // Arrange
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "me-user-3"),
            new(ClaimTypes.Name, "DegradedTeacher"),
            new(ClaimTypes.Role, "teacher"),
        };
        SetupHttpContextWithClaims(claims);

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("me-user-3")).Returns(new List<int> { 1 });

        _mockStudentClient
            .Setup(c => c.GetStudentsByIdentityAccountIdAsync(It.IsAny<GetStudentsByAccountIdRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Student service down")));

        // Act
        var result = await _controller.Me(CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as TeacherLoginResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.HasStudent.Should().BeFalse();
        response.UserInfo.Should().NotBeNull();
        response.UserInfo.UserId.Should().Be("me-user-3");
    }

    // ========== Additional AuthController tests ==========

    [Fact]
    public async Task SmsLogin_WithUnsuccessfulTokenResponse_ShouldReturnFailure()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "13800138000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13800138000")).Returns(true);
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");

        var tokenResponse = new TokenResponse
        {
            Success = false,
            Message = "验证码错误"
        };
        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateTokenResponseCall(tokenResponse));

        // Act
        var result = await _controller.SmsLogin(request, CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as TeacherLoginResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeFalse();
        response.Message.Should().Contain("验证码错误");
    }

    [Fact]
    public void CheckTeacher_WithNoAdminApiKey_ShouldReturn503()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Admin:ApiKey"]).Returns(string.Empty);
        SetupHttpContextWithQueryAndHeaders(
            new Dictionary<string, string> { { "userId", "teacher-user-1" } },
            new Dictionary<string, string>());

        // Act
        var result = _controller.CheckTeacher() as StatusCodeResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(503);
    }

    [Fact]
    public void CheckTeacher_WithPhoneParam_ShouldCheckByPhone()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Admin:ApiKey"]).Returns("valid-admin-key");
        SetupHttpContextWithQueryAndHeaders(
            new Dictionary<string, string> { { "phone", "13800138000" } },
            new Dictionary<string, string> { { "X-Admin-Key", "valid-admin-key" } });
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13800138000")).Returns(true);

        // Act
        var result = _controller.CheckTeacher() as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var isTeacherProp = result.Value!.GetType().GetProperty("isTeacher");
        isTeacherProp.Should().NotBeNull();
        ((bool)isTeacherProp!.GetValue(result.Value)!).Should().BeTrue();
    }

    [Fact]
    public void CheckTeacher_WithNonTeacherUser_ShouldReturnFalse()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Admin:ApiKey"]).Returns("valid-admin-key");
        SetupHttpContextWithQueryAndHeaders(
            new Dictionary<string, string> { { "userId", "non-teacher-user" } },
            new Dictionary<string, string> { { "X-Admin-Key", "valid-admin-key" } });
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId("non-teacher-user")).Returns(false);

        // Act
        var result = _controller.CheckTeacher() as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var isTeacherProp = result.Value!.GetType().GetProperty("isTeacher");
        isTeacherProp.Should().NotBeNull();
        ((bool)isTeacherProp!.GetValue(result.Value)!).Should().BeFalse();
    }

    [Fact]
    public async Task Sso_WithTokenExchangeFailure_ShouldReturnHtmlWithFailed()
    {
        // Arrange
        SetupSsoAllowedOrigins(new[] { "http://localhost:5173" });
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");
        _mockConfiguration.Setup(c => c["Deployment:BasePath"]).Returns("/");

        SetupHttpContextWithForm(
            new Dictionary<string, string> { { "refreshToken", "valid-refresh-token" } },
            origin: "http://localhost:5173");

        var tokenResponse = new TokenResponse
        {
            Success = false,
            Message = "Token expired"
        };
        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateTokenResponseCall(tokenResponse));

        // Act
        var result = await _controller.Sso(CancellationToken.None) as ContentResult;

        // Assert
        result.Should().NotBeNull();
        result.ContentType.Should().Be("text/html");
        result.Content.Should().Contain("sso=failed");
    }

    [Fact]
    public async Task SmsLogin_WithStudents_ShouldReturnStudentInfo()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "13800138000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13800138000")).Returns(true);
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");

        var tokenResponse = CreateSuccessfulTokenResponse(userId: "user-student-test", roles: new[] { "teacher" });
        _mockAuthClient
            .Setup(c => c.GetTokenAsync(It.IsAny<GetTokenRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateTokenResponseCall(tokenResponse));

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("user-student-test")).Returns(new List<int> { 1 });

        var studentResponse = new StudentListResponse();
        studentResponse.Students.Add(new StudentDto
        {
            Id = "student-1",
            Name = "Student A",
            Grade = Grade.Middle1,
            IsDefault = true
        });
        studentResponse.Students.Add(new StudentDto
        {
            Id = "student-2",
            Name = "Student B",
            Grade = Grade.Middle2,
            IsDefault = false
        });
        _mockStudentClient
            .Setup(c => c.GetStudentsByIdentityAccountIdAsync(It.IsAny<GetStudentsByAccountIdRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(CreateStudentListResponseCall(studentResponse));

        // Act
        var result = await _controller.SmsLogin(request, CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as TeacherLoginResponse;
        response.Should().NotBeNull();
        response.Success.Should().BeTrue();
        response.HasStudent.Should().BeTrue();
        response.Students.Should().HaveCount(2);
        response.Students[0].Name.Should().Be("Student A");
        response.Students[1].Name.Should().Be("Student B");
    }

    [Fact]
    public void SendSmsCode_WithInvalidPhoneLength_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new SmsSendCodeRequest { Phone = "12345678901" }; // 11 digits but not valid format
        // Actually the controller only checks length == 11, so this should pass
        // Let's test with a shorter phone
        var shortRequest = new SmsSendCodeRequest { Phone = "12345" };

        // Act
        var result = _controller.SendSmsCode(shortRequest) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task Me_WithNoUserId_ShouldReturnUnauthorized()
    {
        // Arrange
        var claims = new List<Claim>(); // No NameIdentifier claim
        SetupHttpContextWithClaims(claims);

        // Act
        var result = await _controller.Me(CancellationToken.None) as UnauthorizedResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(401);
    }
}
