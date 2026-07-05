using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using System.Security.Claims;
using Xunit;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Controllers;
using TeacherWebApi.Models;
using Ruoyu.Study.Student.Contract.Protos;

namespace TeacherWebApi.Tests;

public class AuthControllerTests : TestBase
{
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        _controller = new AuthController(
            _mockSmsService.Object,
            _mockTokenExchange.Object,
            _mockRoleStore.Object,
            _mockStudentInfoFetcher.Object,
            _mockTeacherDbService.Object,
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

    private void SetupHttpContextWithRequestServices(
        Dictionary<string, string>? query = null,
        Dictionary<string, string>? headers = null,
        IConfiguration? configuration = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration ?? _mockConfiguration.Object);
        var serviceProvider = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext
        {
            RequestServices = serviceProvider
        };

        if (query != null)
        {
            var queryCollection = new QueryCollection(
                query.ToDictionary(k => k.Key, v => new StringValues(v.Value))
            );
            httpContext.Request.Query = queryCollection;
        }

        if (headers != null)
        {
            foreach (var header in headers)
                httpContext.Request.Headers[header.Key] = header.Value;
        }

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

    private IdentityTokenResponse CreateSuccessfulTokenResponse(
        string userId = "user-123",
        string username = "testteacher",
        string phone = "13800138000",
        string[]? roles = null,
        string accessToken = "access-token-123",
        string refreshToken = "refresh-token-123")
    {
        var userInfo = new IdentityUserInfo
        {
            UserId = userId,
            Username = username,
            AuthMethod = "sms"
        };
        if (roles != null)
            userInfo.Roles.AddRange(roles);

        return new IdentityTokenResponse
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

    private void SetupTokenExchangeSuccess(IdentityTokenResponse response)
    {
        _mockTokenExchange
            .Setup(x => x.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);
    }

    private void SetupTokenExchangeFailure(HttpRequestException ex)
    {
        _mockTokenExchange
            .Setup(x => x.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(ex);
    }

    // ========== SendSmsCode tests ==========

    [Fact]
    public async Task SendSmsCode_WithValidPhone_ShouldReturnSuccess()
    {
        // Arrange
        var request = new SmsSendCodeRequest { Phone = "13800138000" };
        _mockSmsService
            .Setup(s => s.SendAsync(request.Phone, "teacher", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IdentitySmsResult(true));

        // Act
        var result = await _controller.SendSmsCode(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(200);
    }

    [Fact]
    public async Task SendSmsCode_WithInvalidPhone_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new SmsSendCodeRequest { Phone = "" };

        // Act
        var result = await _controller.SendSmsCode(request) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task SendSmsCode_WithInvalidPhoneLength_ShouldReturnBadRequest()
    {
        // Arrange
        var shortRequest = new SmsSendCodeRequest { Phone = "12345" };

        // Act
        var result = await _controller.SendSmsCode(shortRequest) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    // ========== SmsLogin tests ==========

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
        SetupTokenExchangeFailure(new HttpRequestException("Connection refused"));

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

        var tokenResponse = CreateSuccessfulTokenResponse(roles: new[] { "student" });
        SetupTokenExchangeSuccess(tokenResponse);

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

        var tokenResponse = CreateSuccessfulTokenResponse(userId: "user-456", roles: new[] { "teacher" });
        SetupTokenExchangeSuccess(tokenResponse);

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("user-456")).Returns(new List<int> { 1, 2 });

        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo>());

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

        var tokenResponse = CreateSuccessfulTokenResponse(roles: new[] { "teacher" });
        SetupTokenExchangeSuccess(tokenResponse);

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("user-123")).Returns(new List<int> { 1 });

        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo>());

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

        var tokenResponse = CreateSuccessfulTokenResponse(
            userId: "user-789",
            username: "teacher1",
            roles: new[] { "teacher" },
            accessToken: "at-123",
            refreshToken: "rt-456");
        SetupTokenExchangeSuccess(tokenResponse);

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("user-789")).Returns(new List<int> { 1, 2 });

        var students = new List<StudentInfo>
        {
            new() { Id = "student-1", Name = "Student A", Grade = (int)Grade.Middle1, GradeName = "初一", IsDefault = true }
        };
        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(students);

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

    [Fact]
    public async Task SmsLogin_WithUnsuccessfulTokenResponse_ShouldReturnFailure()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "13800138000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13800138000")).Returns(true);

        var tokenResponse = new IdentityTokenResponse
        {
            Success = false,
            Message = "验证码错误"
        };
        SetupTokenExchangeSuccess(tokenResponse);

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
    public async Task SmsLogin_WithStudents_ShouldReturnStudentInfo()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "13800138000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13800138000")).Returns(true);

        var tokenResponse = CreateSuccessfulTokenResponse(userId: "user-student-test", roles: new[] { "teacher" });
        SetupTokenExchangeSuccess(tokenResponse);

        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("user-student-test")).Returns(new List<int> { 1 });

        var students = new List<StudentInfo>
        {
            new() { Id = "student-1", Name = "Student A", Grade = (int)Grade.Middle1, GradeName = "初一", IsDefault = true },
            new() { Id = "student-2", Name = "Student B", Grade = (int)Grade.Middle2, GradeName = "初二", IsDefault = false }
        };
        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(students);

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

    // ========== SsoLogin tests ==========

    private IConfiguration BuildSsoConfiguration(string[]? origins = null, string? basePath = null)
    {
        var configValues = new Dictionary<string, string?>();
        if (origins != null)
        {
            for (int i = 0; i < origins.Length; i++)
            {
                configValues[$"Sso:AllowedOrigins:{i}"] = origins[i];
            }
        }
        if (basePath != null)
        {
            configValues["Deployment:BasePath"] = basePath;
        }
        return new ConfigurationBuilder().AddInMemoryCollection(configValues).Build();
    }

    [Fact]
    public async Task Sso_WithDisallowedOrigin_ShouldReturnForbid()
    {
        // Arrange
        var config = BuildSsoConfiguration(origins: new[] { "http://localhost:5173" }, basePath: "/");
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        var sp = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = sp };
        httpContext.Request.Form = new FormCollection(
            new Dictionary<string, StringValues> { { "refreshToken", "some-token" } });
        httpContext.Request.ContentType = "application/x-www-form-urlencoded";
        httpContext.Request.Headers.Origin = "http://evil-site.com";
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        // Act
        var result = await _controller.Sso(CancellationToken.None) as ForbidResult;

        // Assert
        result.Should().NotBeNull();
    }

    [Fact]
    public async Task Sso_WithMissingRefreshToken_ShouldReturnBadRequest()
    {
        // Arrange
        var config = BuildSsoConfiguration(origins: new[] { "http://localhost:5173" }, basePath: "/");
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        var sp = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = sp };
        httpContext.Request.Form = new FormCollection(
            new Dictionary<string, StringValues> { { "refreshToken", "" } });
        httpContext.Request.ContentType = "application/x-www-form-urlencoded";
        httpContext.Request.Headers.Origin = "http://localhost:5173";
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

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
        var config = BuildSsoConfiguration(origins: new[] { "http://localhost:5173" }, basePath: "/");
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        var sp = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = sp };
        httpContext.Request.Form = new FormCollection(
            new Dictionary<string, StringValues> { { "refreshToken", "valid-refresh-token" } });
        httpContext.Request.ContentType = "application/x-www-form-urlencoded";
        httpContext.Request.Headers.Origin = "http://localhost:5173";
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        var tokenResponse = CreateSuccessfulTokenResponse(
            userId: "sso-user-1",
            username: "ssoTeacher",
            roles: new[] { "teacher" },
            accessToken: "sso-access-token",
            refreshToken: "sso-new-refresh-token");
        SetupTokenExchangeSuccess(tokenResponse);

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
        var config = BuildSsoConfiguration(origins: new[] { "http://localhost:5173" }, basePath: "/");
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        var sp = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = sp };
        httpContext.Request.Form = new FormCollection(
            new Dictionary<string, StringValues> { { "refreshToken", "valid-refresh-token" } });
        httpContext.Request.ContentType = "application/x-www-form-urlencoded";
        httpContext.Request.Headers.Origin = "http://localhost:5173";
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        var tokenResponse = CreateSuccessfulTokenResponse(roles: new[] { "student" });
        SetupTokenExchangeSuccess(tokenResponse);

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
        var config = BuildSsoConfiguration(origins: new[] { "http://localhost:5173" }, basePath: "/");
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        var sp = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = sp };
        httpContext.Request.Form = new FormCollection(
            new Dictionary<string, StringValues> { { "refreshToken", "valid-refresh-token" } });
        httpContext.Request.ContentType = "application/x-www-form-urlencoded";
        httpContext.Request.Headers.Origin = "http://localhost:5173";
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        SetupTokenExchangeFailure(new HttpRequestException("Internal Server Error"));

        // Act
        var result = await _controller.Sso(CancellationToken.None) as ContentResult;

        // Assert
        result.Should().NotBeNull();
        result.ContentType.Should().Be("text/html");
        result.Content.Should().Contain("sso=error");
    }

    [Fact]
    public async Task Sso_WithTokenExchangeFailure_ShouldReturnHtmlWithFailed()
    {
        // Arrange
        var config = BuildSsoConfiguration(origins: new[] { "http://localhost:5173" }, basePath: "/");
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        var sp = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = sp };
        httpContext.Request.Form = new FormCollection(
            new Dictionary<string, StringValues> { { "refreshToken", "valid-refresh-token" } });
        httpContext.Request.ContentType = "application/x-www-form-urlencoded";
        httpContext.Request.Headers.Origin = "http://localhost:5173";
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        var tokenResponse = new IdentityTokenResponse
        {
            Success = false,
            Message = "Token expired"
        };
        SetupTokenExchangeSuccess(tokenResponse);

        // Act
        var result = await _controller.Sso(CancellationToken.None) as ContentResult;

        // Assert
        result.Should().NotBeNull();
        result.ContentType.Should().Be("text/html");
        result.Content.Should().Contain("sso=failed");
    }

    // ========== IdentityCallback tests ==========

    [Fact]
    public async Task Callback_WithTeacherUserId_ShouldReturnTeacherRole()
    {
        // Arrange
        var request = new CallbackRequest { UserId = "teacher-user-1" };
        _mockRoleStore
            .Setup(s => s.IsRoleByUserIdAsync("teacher-user-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _controller.Callback(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as CallbackResponse;
        response.Should().NotBeNull();
        response.Roles.Should().Contain("teacher");
    }

    [Fact]
    public async Task Callback_WithNonTeacherUserId_ShouldReturnEmptyRoles()
    {
        // Arrange
        var request = new CallbackRequest { UserId = "non-teacher-user" };
        _mockRoleStore
            .Setup(s => s.IsRoleByUserIdAsync("non-teacher-user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _controller.Callback(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as CallbackResponse;
        response.Should().NotBeNull();
        response.Roles.Should().BeEmpty();
    }

    [Fact]
    public async Task Callback_WithEmptyUserId_ShouldReturnEmptyRoles()
    {
        // Arrange
        var request = new CallbackRequest { UserId = "" };

        // Act
        var result = await _controller.Callback(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var response = result.Value as CallbackResponse;
        response.Should().NotBeNull();
        response.Roles.Should().BeEmpty();
    }

    // ========== CheckTeacher tests ==========

    [Fact]
    public async Task CheckTeacher_WithValidAdminKeyAndTeacherUserId_ShouldReturnTrue()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new[] { new KeyValuePair<string, string?>("Admin:ApiKey", "valid-admin-key") })
            .Build();
        SetupHttpContextWithRequestServices(
            query: new Dictionary<string, string> { { "userId", "teacher-user-1" } },
            headers: new Dictionary<string, string> { { "X-Admin-Key", "valid-admin-key" } },
            configuration: config);
        _mockRoleStore
            .Setup(s => s.IsRoleByUserIdAsync("teacher-user-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _controller.CheckTeacher() as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var payload = (Dictionary<string, object>)result.Value!;
        ((bool)payload["isTeacher"]).Should().BeTrue();
    }

    [Fact]
    public async Task CheckTeacher_WithInvalidAdminKey_ShouldReturn401()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new[] { new KeyValuePair<string, string?>("Admin:ApiKey", "valid-admin-key") })
            .Build();
        SetupHttpContextWithRequestServices(
            query: new Dictionary<string, string> { { "userId", "teacher-user-1" } },
            headers: new Dictionary<string, string> { { "X-Admin-Key", "wrong-key" } },
            configuration: config);

        // Act
        var result = await _controller.CheckTeacher() as UnauthorizedResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task CheckTeacher_WithNoAdminApiKey_ShouldReturn503()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new[] { new KeyValuePair<string, string?>("Admin:ApiKey", "") })
            .Build();
        SetupHttpContextWithRequestServices(
            query: new Dictionary<string, string> { { "userId", "teacher-user-1" } },
            headers: new Dictionary<string, string>(),
            configuration: config);

        // Act
        var result = await _controller.CheckTeacher() as StatusCodeResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(503);
    }

    [Fact]
    public async Task CheckTeacher_WithPhoneParam_ShouldCheckByPhone()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new[] { new KeyValuePair<string, string?>("Admin:ApiKey", "valid-admin-key") })
            .Build();
        SetupHttpContextWithRequestServices(
            query: new Dictionary<string, string> { { "phone", "13800138000" } },
            headers: new Dictionary<string, string> { { "X-Admin-Key", "valid-admin-key" } },
            configuration: config);
        _mockRoleStore
            .Setup(s => s.IsRoleByPhoneAsync("13800138000", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _controller.CheckTeacher() as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var payload = (Dictionary<string, object>)result.Value!;
        ((bool)payload["isTeacher"]).Should().BeTrue();
    }

    [Fact]
    public async Task CheckTeacher_WithNonTeacherUser_ShouldReturnFalse()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new[] { new KeyValuePair<string, string?>("Admin:ApiKey", "valid-admin-key") })
            .Build();
        SetupHttpContextWithRequestServices(
            query: new Dictionary<string, string> { { "userId", "non-teacher-user" } },
            headers: new Dictionary<string, string> { { "X-Admin-Key", "valid-admin-key" } },
            configuration: config);
        _mockRoleStore
            .Setup(s => s.IsRoleByUserIdAsync("non-teacher-user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _controller.CheckTeacher() as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        var payload = (Dictionary<string, object>)result.Value!;
        ((bool)payload["isTeacher"]).Should().BeFalse();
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

        var students = new List<StudentInfo>
        {
            new() { Id = "student-1", Name = "Student A", Grade = (int)Grade.Middle1, GradeName = "初一", IsDefault = true }
        };
        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(students);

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

        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo>());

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

        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo>());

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
