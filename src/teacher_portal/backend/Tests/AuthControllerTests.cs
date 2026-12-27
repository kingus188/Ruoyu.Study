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
using TeacherWebApi.Database.Entity;
using TeacherWebApi.Models;
using Ruoyu.Study.MistakeBff.HttpClients;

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

    [Fact]
    public void McpMembershipRequiresFreshSignedAccount()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["MistakeService:ApiKey"] = "test-key";
        var request = new McpMembershipRequest("owner", null, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var headers = _controller.Request.Headers;
        Assert.IsType<UnauthorizedResult>(_controller.McpMembership(request, config));
        headers[McpMembershipRequest.Header] = request.Sign("test-key");
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId("owner")).Returns(true);
        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId("owner")).Returns([3, 2, 3]);
        var response = Assert.IsType<OkObjectResult>(_controller.McpMembership(request, config));
        Assert.Equal("[2,3]", System.Text.Json.JsonSerializer.SerializeToElement(response.Value).GetProperty("subjects").GetRawText());
        Assert.IsType<UnauthorizedResult>(_controller.McpMembership(request with { UserId = "other" }, config));
        var expired = request with { Timestamp = 1 };
        headers[McpMembershipRequest.Header] = expired.Sign("test-key");
        Assert.IsType<UnauthorizedResult>(_controller.McpMembership(expired, config));
    }

    private void SetTeacherProfile(string userId, params int[] subjects)
    {
        _mockTeacherDbService.Setup(db => db.GetByUserId(userId)).Returns(new TeacherAccount
        {
            UserId = userId,
            Username = "Registered teacher",
            Subjects = subjects.Select(subject => new TeacherSubject { Subject = subject }).ToList()
        });
    }

    private void SetupControllerContext()
    {
        var httpContext = new DefaultHttpContext();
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

    private static TResult AssertResult<TResult>(IActionResult result)
        where TResult : IActionResult
        => result.Should().BeOfType<TResult>().Subject;

    private static TValue AssertValue<TValue>(ObjectResult result)
        => result.Value.Should().BeOfType<TValue>().Subject;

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
        var result = AssertResult<OkObjectResult>(await _controller.SendSmsCode(request));

        // Assert
        result.StatusCode.Should().Be(200);
    }

    [Fact]
    public async Task SendSmsCode_WithInvalidPhone_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new SmsSendCodeRequest { Phone = "" };

        // Act
        var result = AssertResult<BadRequestObjectResult>(await _controller.SendSmsCode(request));

        // Assert
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task SendSmsCode_WithInvalidPhoneLength_ShouldReturnBadRequest()
    {
        // Arrange
        var shortRequest = new SmsSendCodeRequest { Phone = "12345" };

        // Act
        var result = AssertResult<BadRequestObjectResult>(await _controller.SendSmsCode(shortRequest));

        // Assert
        result.StatusCode.Should().Be(400);
    }

    // ========== SmsLogin tests ==========

    [Fact]
    public async Task SmsLogin_WithEmptyPhoneOrCode_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "", Code = "" };

        // Act
        var result = AssertResult<BadRequestObjectResult>(
            await _controller.SmsLogin(request, CancellationToken.None));

        // Assert
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task SmsLogin_WithNonTeacherPhone_ShouldReturnNoPermission()
    {
        // Arrange: phone not in teacher DB, Identity returns success but userId also not in DB.
        var request = new SmsLoginRequest { Phone = "13900139000", Code = "1234" };
        _mockTeacherDbService.Setup(s => s.IsTeacherByPhone("13900139000")).Returns(false);
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId("user-not-teacher")).Returns(false);
        _mockTokenExchange.Setup(s => s.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IdentityTokenResponse
            {
                Success = true,
                AccessToken = "test-token",
                RefreshToken = "test-refresh",
                ExpiresIn = 3600,
                UserInfo = new IdentityUserInfo
                {
                    UserId = "user-not-teacher",
                    Username = "test",
                    AuthMethod = "sms",
                    Roles = new List<string>() // no teacher role
                }
            });

        // Act
        var result = AssertResult<OkObjectResult>(
            await _controller.SmsLogin(request, CancellationToken.None));

        // Assert
        var response = AssertValue<TeacherLoginResponse>(result);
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
        var result = AssertResult<StatusCodeResult>(
            await _controller.SmsLogin(request, CancellationToken.None));

        // Assert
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
        var result = AssertResult<OkObjectResult>(
            await _controller.SmsLogin(request, CancellationToken.None));

        // Assert
        var response = AssertValue<TeacherLoginResponse>(result);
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

        SetTeacherProfile("user-456", 1, 2);

        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo>());

        // Act
        _ = AssertResult<OkObjectResult>(
            await _controller.SmsLogin(request, CancellationToken.None));

        // Assert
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

        SetTeacherProfile("user-123", 1);

        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo>());

        // Act
        var result = AssertResult<OkObjectResult>(
            await _controller.SmsLogin(request, CancellationToken.None));

        // Assert
        var response = AssertValue<TeacherLoginResponse>(result);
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

        SetTeacherProfile("user-789", 1, 2);

        var students = new List<StudentInfo>
        {
            new() { Id = "student-1", Name = "Student A", Grade = 7, GradeName = "初一", IsDefault = true }
        };
        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(students);

        // Act
        var result = AssertResult<OkObjectResult>(
            await _controller.SmsLogin(request, CancellationToken.None));

        // Assert
        var response = AssertValue<TeacherLoginResponse>(result);
        response.Success.Should().BeTrue();
        response.IsTeacher.Should().BeTrue();
        response.AccessToken.Should().Be("at-123");
        response.RefreshToken.Should().Be("rt-456");
        var userInfo = response.UserInfo.Should().BeOfType<TeacherUserInfo>().Subject;
        userInfo.UserId.Should().Be("user-789");
        userInfo.Username.Should().Be("teacher1");
        userInfo.Phone.Should().Be("13800138000");
        userInfo.Roles.Should().Contain("teacher");
        userInfo.Subjects.Should().BeEquivalentTo(new List<int> { 1, 2 });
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
        var result = AssertResult<OkObjectResult>(
            await _controller.SmsLogin(request, CancellationToken.None));

        // Assert
        var response = AssertValue<TeacherLoginResponse>(result);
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

        SetTeacherProfile("user-student-test", 1);

        var students = new List<StudentInfo>
        {
            new() { Id = "student-1", Name = "Student A", Grade = 7, GradeName = "初一", IsDefault = true },
            new() { Id = "student-2", Name = "Student B", Grade = 8, GradeName = "初二", IsDefault = false }
        };
        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(students);

        // Act
        var result = AssertResult<OkObjectResult>(
            await _controller.SmsLogin(request, CancellationToken.None));

        // Assert
        var response = AssertValue<TeacherLoginResponse>(result);
        response.Success.Should().BeTrue();
        response.HasStudent.Should().BeTrue();
        var returnedStudents = response.Students.Should().BeOfType<List<StudentInfo>>().Subject;
        returnedStudents.Should().HaveCount(2);
        returnedStudents[0].Name.Should().Be("Student A");
        returnedStudents[1].Name.Should().Be("Student B");
    }

    // ========== CheckTeacher tests ==========

    [Fact]
    public async Task CheckTeacher_WithAuthenticatedUserAndTeacherUserId_ShouldReturnTrue()
    {
        // Arrange — check-teacher now requires any authenticated JWT (no admin role needed);
        // the caller (user_portal) passes its own bearer token through.
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "caller-user-1"),
            new(ClaimTypes.Role, "student"),
            new("role", "student")
        };
        SetupHttpContextWithClaims(claims);
        SetupHttpContextWithRequestServices(
            query: new Dictionary<string, string> { { "userId", "teacher-user-1" } });
        _mockRoleStore
            .Setup(s => s.IsRoleByUserIdAsync("teacher-user-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = AssertResult<OkObjectResult>(await _controller.CheckTeacher());

        // Assert
        var payload = AssertValue<Dictionary<string, object>>(result);
        ((bool)payload["isTeacher"]).Should().BeTrue();
    }

    [Theory]
    [InlineData("teacher-account", true)]
    [InlineData("other-account", false)]
    public async Task CheckTeacher_ExposesStudentGrantOnlyForAuthenticatedAccount(string caller, bool expected)
    {
        SetupHttpContextWithClaims([new(ClaimTypes.NameIdentifier, caller)]);
        _controller.Request.QueryString = new QueryString("?userId=teacher-account");
        _mockRoleStore.Setup(s => s.IsRoleByUserIdAsync("teacher-account", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _mockTeacherDbService.Setup(d => d.HasStudentPortalAccess("teacher-account")).Returns(true);

        var response = AssertResult<OkObjectResult>(await _controller.CheckTeacher());
        var payload = AssertValue<Dictionary<string, object>>(response);
        Assert.Equal(expected, payload["studentPortalEnabled"]);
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

        SetTeacherProfile("me-user-1", 1, 2);

        var students = new List<StudentInfo>
        {
            new() { Id = "student-1", Name = "Student A", Grade = 7, GradeName = "初一", IsDefault = true }
        };
        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(students);

        // Act
        var result = AssertResult<OkObjectResult>(await _controller.Me(CancellationToken.None));

        // Assert
        var response = AssertValue<TeacherLoginResponse>(result);
        response.Success.Should().BeTrue();
        response.IsTeacher.Should().BeTrue();
        var userInfo = response.UserInfo.Should().BeOfType<TeacherUserInfo>().Subject;
        userInfo.UserId.Should().Be("me-user-1");
        userInfo.Username.Should().Be("TestTeacher");
        userInfo.DisplayName.Should().Be("Registered teacher");
        userInfo.Phone.Should().Be("13800138000");
        userInfo.Roles.Should().Contain("teacher");
        userInfo.Subjects.Should().BeEquivalentTo(new List<int> { 1, 2 });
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

        SetTeacherProfile("me-user-2");

        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo>());

        // Act
        var result = AssertResult<OkObjectResult>(await _controller.Me(CancellationToken.None));

        // Assert
        var response = AssertValue<TeacherLoginResponse>(result);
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

        SetTeacherProfile("me-user-3", 1);

        _mockStudentInfoFetcher
            .Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StudentInfo>());

        // Act
        var result = AssertResult<OkObjectResult>(await _controller.Me(CancellationToken.None));

        // Assert
        var response = AssertValue<TeacherLoginResponse>(result);
        response.Success.Should().BeTrue();
        response.HasStudent.Should().BeFalse();
        var userInfo = response.UserInfo.Should().BeOfType<TeacherUserInfo>().Subject;
        userInfo.UserId.Should().Be("me-user-3");
    }

    [Fact]
    public async Task Me_WithNoUserId_ShouldReturnUnauthorized()
    {
        // Arrange
        var claims = new List<Claim>(); // No NameIdentifier claim
        SetupHttpContextWithClaims(claims);

        // Act
        var result = AssertResult<UnauthorizedResult>(await _controller.Me(CancellationToken.None));

        // Assert
        result.StatusCode.Should().Be(401);
    }
}
