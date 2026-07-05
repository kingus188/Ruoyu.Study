using System.Net.Http.Json;
using FluentAssertions;
using Grpc.Core;
using Moq;
using Moq.Protected;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.Student.Contract.Protos;
using WebApi.Models;
using Xunit;

namespace WebApi.Tests;

public class AuthControllerTests : TestBase
{
    public AuthControllerTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    private void SetupIdentityHttpSuccess<T>(T responseObject)
    {
        Factory.MockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = JsonContent.Create(responseObject)
            });
    }

    private void SetupIdentityHttpFailure(System.Net.HttpStatusCode statusCode)
    {
        Factory.MockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(statusCode));
    }

    [Fact]
    public async Task SendSmsCode_WithValidPhone_ReturnsSuccess()
    {
        // Arrange
        SetupIdentityHttpSuccess(new IdentitySmsCodeResponse { Success = true, Message = "OK" });

        var request = new SmsSendCodeRequest { Phone = "13800138000" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/auth/send-sms-code", request);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        result.GetProperty("success").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task SendSmsCode_IdentityReturnsFailure_ReturnsFailure()
    {
        // Arrange
        SetupIdentityHttpSuccess(new IdentitySmsCodeResponse { Success = false, Message = "rate limited" });

        var request = new SmsSendCodeRequest { Phone = "13800138000" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/auth/send-sms-code", request);

        // Assert
        // AuthController.SendSmsCode 将 Identity 返回的 Success=false 透传为 200 + success=false
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        result.GetProperty("success").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task SendSmsCode_WithInvalidPhone_ReturnsBadRequest()
    {
        // Arrange
        var request = new SmsSendCodeRequest { Phone = "123" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/auth/send-sms-code", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
  public async Task SmsLogin_WithValidCredentials_ReturnsSuccess()
  {
    // Arrange
    var loginRequest = new SmsLoginRequest { Phone = "13800138000", Code = "123456" };

    var tokenResponse = new IdentityTokenResponse
    {
      Success = true,
      Message = "Success",
      AccessToken = "test-access-token",
      RefreshToken = "test-refresh-token",
      ExpiresIn = 3600,
      ExpiresAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
      UserInfo = new IdentityUserInfo
      {
        UserId = "test-user-id",
        Username = "test-user",
        AuthMethod = "sms"
      }
    };

    SetupIdentityHttpSuccess(tokenResponse);

    var studentResponse = new StudentListResponse();
    studentResponse.Students.Add(new StudentDto
    {
      Id = "student-1",
      Name = "张三",
      Grade = Ruoyu.Study.Student.Contract.Protos.Grade.Primary1,
      IsDefault = true
    });

    Factory.MockStudentClient
        .Setup(x => x.GetStudentsByIdentityAccountIdAsync(
            It.IsAny<GetStudentsByAccountIdRequest>(),
            It.IsAny<Metadata>(),
            It.IsAny<DateTime?>(),
            It.IsAny<CancellationToken>()))
        .Returns(GrpcMockHelper.CreateAsyncUnaryCall(studentResponse));

    // Act
    var response = await Client.PostAsJsonAsync("/api/auth/sms-login", loginRequest);

    // Assert
    response.EnsureSuccessStatusCode();
    var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
    result.Should().NotBeNull();
    result!.Success.Should().BeTrue();
    result.AccessToken.Should().Be("test-access-token");
    result.HasStudent.Should().BeTrue();
    result.Students.Should().HaveCount(1);
  }

    [Fact]
  public async Task Me_WithValidToken_ReturnsUserInfo()
  {
    // Arrange
    SetupAuthenticatedClient();

    var studentResponse = new StudentListResponse();
    studentResponse.Students.Add(new StudentDto
    {
      Id = "student-1",
      Name = "张三",
      Grade = Ruoyu.Study.Student.Contract.Protos.Grade.Primary1,
      IsDefault = true
    });

    Factory.MockStudentClient
        .Setup(x => x.GetStudentsByIdentityAccountIdAsync(
            It.IsAny<GetStudentsByAccountIdRequest>(),
            It.IsAny<Metadata>(),
            It.IsAny<DateTime?>(),
            It.IsAny<CancellationToken>()))
        .Returns(GrpcMockHelper.CreateAsyncUnaryCall(studentResponse));

    // Act
    var response = await Client.GetAsync("/api/auth/me");

    // Assert
    response.EnsureSuccessStatusCode();
    var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
    result.Should().NotBeNull();
    result!.Success.Should().BeTrue();
    result.UserInfo.Should().NotBeNull();
    result.UserInfo!.UserId.Should().Be("test-user-id");
  }

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        // Arrange
        // No authentication setup

        // Act
        var response = await Client.GetAsync("/api/auth/me");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SmsLogin_IdentityServiceFails_ReturnsFailure()
    {
        // Arrange
        var loginRequest = new SmsLoginRequest { Phone = "13800138000", Code = "123456" };

        var tokenResponse = new IdentityTokenResponse
        {
            Success = false,
            Message = "验证码错误"
        };

        SetupIdentityHttpSuccess(tokenResponse);

        // Act
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", loginRequest);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Message.Should().Be("验证码错误");
    }

    [Fact]
    public async Task SmsLogin_IdentityServiceHttpFailure_Returns502()
    {
        // Arrange
        var loginRequest = new SmsLoginRequest { Phone = "13800138000", Code = "123456" };

        SetupIdentityHttpFailure(System.Net.HttpStatusCode.ServiceUnavailable);

        // Act
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", loginRequest);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task SmsLogin_StudentServiceFails_ReturnsSuccessWithNoStudents()
    {
        // Arrange
        var loginRequest = new SmsLoginRequest { Phone = "13800138000", Code = "123456" };

        var tokenResponse = new IdentityTokenResponse
        {
            Success = true,
            Message = "Success",
            AccessToken = "test-access-token",
            RefreshToken = "test-refresh-token",
            ExpiresIn = 3600,
            ExpiresAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            UserInfo = new IdentityUserInfo
            {
                UserId = "test-user-id",
                Username = "test-user",
                AuthMethod = "sms"
            }
        };

        SetupIdentityHttpSuccess(tokenResponse);

        Factory.MockStudentClient
            .Setup(x => x.GetStudentsByIdentityAccountIdAsync(
                It.IsAny<GetStudentsByAccountIdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", loginRequest);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.HasStudent.Should().BeFalse();
        result.Students.Should().BeEmpty();
    }

    [Fact]
    public async Task SmsLogin_EmptyPhoneAndCode_ReturnsBadRequest()
    {
        // Arrange
        var loginRequest = new SmsLoginRequest { Phone = "", Code = "" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", loginRequest);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Me_StudentServiceFails_ReturnsSuccessWithNoStudents()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentClient
            .Setup(x => x.GetStudentsByIdentityAccountIdAsync(
                It.IsAny<GetStudentsByAccountIdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var response = await Client.GetAsync("/api/auth/me");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.HasStudent.Should().BeFalse();
        result.Students.Should().BeEmpty();
    }

    [Fact]
    public async Task CheckTeacher_WithValidToken_ReturnsResult()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.GetAsync("/api/auth/check-teacher");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        result.GetProperty("isTeacher").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task CheckTeacher_WithoutUserId_ReturnsNotTeacher()
    {
        // Arrange - authenticated but no userId claim
        var claims = new[]
        {
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "test-user"),
        };
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
            System.Text.Encoding.UTF8.GetBytes("a-very-long-secret-key-for-testing-purposes-only"));
        var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: "QuantumZhou.Identity",
            audience: "QuantumZhou.microservices",
            claims: claims,
            expires: DateTime.Now.AddHours(24),
            signingCredentials: creds);
        var tokenString = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
        Client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokenString);

        // Act
        var response = await Client.GetAsync("/api/auth/check-teacher");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        result.GetProperty("isTeacher").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task GetTeacherPortalConfig_ReturnsConfig()
    {
        // Arrange
        // Act
        var response = await Client.GetAsync("/api/auth/teacher-portal-config");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        result.GetProperty("ssoPath").GetString().Should().NotBeNullOrEmpty();
    }
}
