using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssistantWebApi.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.Student.Contract.Protos;
using Xunit;

namespace AssistantWebApi.Tests;

public class AuthControllerTests : TestBase
{
    public AuthControllerTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    // ===== POST /api/auth/send-sms-code =====

    [Fact]
    public async Task SendSmsCode_EmptyPhone_ReturnsBadRequest()
    {
        var request = new { phone = "" };
        var response = await Client.PostAsJsonAsync("/api/auth/send-sms-code", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SendSmsCode_InvalidPhoneLength_ReturnsBadRequest()
    {
        var request = new { phone = "12345" };
        var response = await Client.PostAsJsonAsync("/api/auth/send-sms-code", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SendSmsCode_IdentitySuccess_ReturnsSuccess()
    {
        SetupIdentityHttpSuccess(new IdentitySmsCodeResponse { Success = true, Message = "OK" });

        var request = new { phone = "13800138000" };
        var response = await Client.PostAsJsonAsync("/api/auth/send-sms-code", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task SendSmsCode_IdentityReturnsFailure_ReturnsFailure()
    {
        SetupIdentityHttpSuccess(new IdentitySmsCodeResponse { Success = false, Message = "rate limited" });

        var request = new { phone = "13800138000" };
        var response = await Client.PostAsJsonAsync("/api/auth/send-sms-code", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task SendSmsCode_IdentityHttpException_ReturnsFailure()
    {
        SetupIdentityHttpException(new HttpRequestException("Connection refused"));

        var request = new { phone = "13800138000" };
        var response = await Client.PostAsJsonAsync("/api/auth/send-sms-code", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    // ===== POST /api/auth/sms-login =====

    [Fact]
    public async Task SmsLogin_EmptyParams_ReturnsBadRequest()
    {
        var request = new { phone = "", code = "" };
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SmsLogin_NotAssistant_ReturnsFailureWithIsAssistantFalse()
    {
        // Phone not in assistant DB
        var request = new { phone = "13900000000", code = "123456" };
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.NotNull(result);
        Assert.False(result!.Success);
        Assert.False(result.IsAssistant);
    }

    [Fact]
    public async Task SmsLogin_IdentityHttpFailure_Returns502()
    {
        GetDbService().AddAssistant("13800138000", [1]);
        SetupIdentityHttpFailure(HttpStatusCode.ServiceUnavailable);

        var request = new { phone = "13800138000", code = "123456" };
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", request);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task SmsLogin_IdentityReturnsFailure_ReturnsFailure()
    {
        GetDbService().AddAssistant("13800138000", [1]);
        SetupIdentityHttpSuccess(new IdentityTokenResponse { Success = false, Message = "验证码错误" });

        var request = new { phone = "13800138000", code = "wrong" };
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.NotNull(result);
        Assert.False(result!.Success);
        Assert.Equal("验证码错误", result.Message);
    }

    [Fact]
    public async Task SmsLogin_NoAssistantRole_ReturnsFailure()
    {
        GetDbService().AddAssistant("13800138000", [1]);
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            Message = "OK",
            AccessToken = "access",
            RefreshToken = "refresh",
            ExpiresIn = 3600,
            ExpiresAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            UserInfo = new IdentityUserInfo
            {
                UserId = "user-1",
                Username = "test",
                AuthMethod = "sms",
                Roles = ["student"]
            }
        });

        var request = new { phone = "13800138000", code = "123456" };
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.NotNull(result);
        Assert.False(result!.Success);
        Assert.False(result.IsAssistant);
    }

    [Fact]
    public async Task SmsLogin_Success_ReturnsWithStudents()
    {
        GetDbService().AddAssistant("13800138000", [1, 3]);
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            Message = "OK",
            AccessToken = "access-token",
            RefreshToken = "refresh-token",
            ExpiresIn = 3600,
            ExpiresAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            UserInfo = new IdentityUserInfo
            {
                UserId = "user-1",
                Username = "test",
                AuthMethod = "sms",
                Roles = ["assistant"]
            }
        });

        var studentResponse = new StudentListResponse();
        studentResponse.Students.Add(new StudentDto
        {
            Id = "student-1",
            Name = "张三",
            Grade = Grade.Primary1,
            IsDefault = true
        });
        SetupStudentClientSuccess(studentResponse);

        var request = new { phone = "13800138000", code = "123456" };
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.True(result.IsAssistant);
        Assert.Equal("access-token", result.AccessToken);
        Assert.True(result.HasStudent);
        Assert.Single(result.Students!);
    }

    [Fact]
    public async Task SmsLogin_StudentServiceRpcException_ReturnsWithoutStudents()
    {
        GetDbService().AddAssistant("13800138000", [1]);
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            Message = "OK",
            AccessToken = "access-token",
            RefreshToken = "refresh-token",
            ExpiresIn = 3600,
            ExpiresAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            UserInfo = new IdentityUserInfo
            {
                UserId = "user-1",
                Username = "test",
                AuthMethod = "sms",
                Roles = ["assistant"]
            }
        });
        SetupStudentClientRpcException();

        var request = new { phone = "13800138000", code = "123456" };
        var response = await Client.PostAsJsonAsync("/api/auth/sms-login", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.False(result.HasStudent);
        Assert.Empty(result.Students!);
    }

    // ===== POST /api/auth/callback =====

    [Fact]
    public async Task Callback_EmptyUserId_ReturnsEmptyRoles()
    {
        var request = new { user_id = "" };
        var response = await Client.PostAsJsonAsync("/api/auth/callback", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(result.GetProperty("roles").EnumerateArray());
    }

    [Fact]
    public async Task Callback_NotAssistant_ReturnsEmptyRoles()
    {
        var request = new { user_id = "non-assistant-user" };
        var response = await Client.PostAsJsonAsync("/api/auth/callback", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(result.GetProperty("roles").EnumerateArray());
    }

    [Fact]
    public async Task Callback_IsAssistant_ReturnsAssistantRole()
    {
        GetDbService().AddAssistantByUserId("user-1", [1]);
        var request = new { user_id = "user-1" };
        var response = await Client.PostAsJsonAsync("/api/auth/callback", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var roles = result.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ToList();
        Assert.Single(roles);
        Assert.Equal("assistant", roles[0]);
    }

    // ===== POST /api/auth/sso =====

    [Fact]
    public async Task Sso_MissingRefreshToken_ReturnsBadRequest()
    {
        var content = new FormUrlEncodedContent(Enumerable.Empty<KeyValuePair<string, string>>());
        var response = await Client.PostAsync("/api/auth/sso", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Sso_IdentityHttpFailure_ReturnsErrorHtml()
    {
        SetupIdentityHttpFailure(HttpStatusCode.InternalServerError);
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "test-refresh")
        });

        var response = await Client.PostAsync("/api/auth/sso", content);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("sso=error", body);
    }

    [Fact]
    public async Task Sso_IdentityReturnsFailure_ReturnsFailedHtml()
    {
        SetupIdentityHttpSuccess(new IdentityTokenResponse { Success = false, Message = "invalid token" });
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "test-refresh")
        });

        var response = await Client.PostAsync("/api/auth/sso", content);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("sso=failed", body);
    }

    [Fact]
    public async Task Sso_NoAssistantRole_ReturnsNoPermissionHtml()
    {
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            Message = "OK",
            AccessToken = "token",
            RefreshToken = "refresh",
            UserInfo = new IdentityUserInfo { UserId = "u1", Roles = ["student"] }
        });
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "test-refresh")
        });

        var response = await Client.PostAsync("/api/auth/sso", content);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("sso=no_permission", body);
    }

    [Fact]
    public async Task Sso_Success_ReturnsSuccessHtml()
    {
        SetupIdentityHttpSuccess(new IdentityTokenResponse
        {
            Success = true,
            Message = "OK",
            AccessToken = "sso-access-token",
            RefreshToken = "sso-refresh-token",
            UserInfo = new IdentityUserInfo
            {
                UserId = "u1",
                Username = "assistant-user",
                AuthMethod = "refresh",
                Roles = ["assistant"]
            }
        });
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("refreshToken", "test-refresh")
        });

        var response = await Client.PostAsync("/api/auth/sso", content);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("assistantAuthToken", body);
        Assert.Contains("sso-access-token", body);
    }

    // ===== GET /api/auth/check-assistant =====

    [Fact]
    public async Task CheckAssistant_MissingAdminKey_ReturnsUnauthorized()
    {
        var response = await Client.GetAsync("/api/auth/check-assistant?userId=user-1");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CheckAssistant_WrongAdminKey_ReturnsUnauthorized()
    {
        Client.DefaultRequestHeaders.Add("X-Admin-Key", "wrong-key");
        var response = await Client.GetAsync("/api/auth/check-assistant?userId=user-1");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CheckAssistant_ByUserId_IsAssistant_ReturnsTrue()
    {
        AddAdminApiKey();
        GetDbService().AddAssistantByUserId("user-1", [1]);

        var response = await Client.GetAsync("/api/auth/check-assistant?userId=user-1");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("isAssistant").GetBoolean());
    }

    [Fact]
    public async Task CheckAssistant_ByPhone_IsAssistant_ReturnsTrue()
    {
        AddAdminApiKey();
        GetDbService().AddAssistant("13800138000", [1]);

        var response = await Client.GetAsync("/api/auth/check-assistant?phone=13800138000");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("isAssistant").GetBoolean());
    }

    [Fact]
    public async Task CheckAssistant_NotAssistant_ReturnsFalse()
    {
        AddAdminApiKey();
        var response = await Client.GetAsync("/api/auth/check-assistant?userId=non-existent");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("isAssistant").GetBoolean());
    }

    // ===== GET /api/auth/me =====

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        var response = await Client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithAssistantRole_ReturnsUserInfo()
    {
        SetupAuthenticatedClient(roles: ["assistant"]);
        SetupStudentClientSuccess(new StudentListResponse());

        var response = await Client.GetAsync("/api/auth/me");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.NotNull(result);
        Assert.True(result!.Success);
        Assert.True(result.IsAssistant);
        Assert.NotNull(result.UserInfo);
    }

    [Fact]
    public async Task Me_WithoutJwtRole_ButDbIsAssistant_ReturnsIsAssistant()
    {
        GetDbService().AddAssistantByUserId("user-1", [1]);
        SetupAuthenticatedClient(userId: "user-1", roles: null);
        SetupStudentClientSuccess(new StudentListResponse());

        var response = await Client.GetAsync("/api/auth/me");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.NotNull(result);
        Assert.True(result!.IsAssistant);
    }

    [Fact]
    public async Task Me_StudentServiceSuccess_ReturnsWithStudents()
    {
        SetupAuthenticatedClient(roles: ["assistant"]);
        var studentResponse = new StudentListResponse();
        studentResponse.Students.Add(new StudentDto
        {
            Id = "student-1",
            Name = "张三",
            Grade = Grade.Primary1,
            IsDefault = true
        });
        SetupStudentClientSuccess(studentResponse);

        var response = await Client.GetAsync("/api/auth/me");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.NotNull(result);
        Assert.True(result!.HasStudent);
        Assert.Single(result.Students!);
    }

    [Fact]
    public async Task Me_StudentServiceRpcException_ReturnsWithoutStudents()
    {
        SetupAuthenticatedClient(roles: ["assistant"]);
        SetupStudentClientRpcException();

        var response = await Client.GetAsync("/api/auth/me");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.NotNull(result);
        Assert.False(result!.HasStudent);
        Assert.Empty(result.Students!);
    }
}
