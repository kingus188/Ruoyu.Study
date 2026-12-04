using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Controllers;
using WebApi.Models;
using Xunit;

namespace WebApi.Tests;

public class LoginMethodsTests : TestBase
{
    public LoginMethodsTests(CustomWebApplicationFactory factory) : base(factory)
    {
        Factory.MockIdentityHttpHandler.Reset();
        Factory.MockStudentClient.Reset();
        Factory.FetcherRequestedAccountIds.Clear();
        Factory.AllowedStudents = null;
        Factory.StudentFetcherException = null;
    }

    private static object Credentials(string method) => method == "password"
        ? new { username = "login-name", password = " password with spaces ", userId = "injected-user", role = "teacher", phone = "13900000000" }
        : (object)new { phone = "13800138000", code = "123456", userId = "injected-user" };

    private static IdentityTokenResponse Success(string method = "password") => new()
    {
        Success = true,
        Message = "Success",
        AccessToken = "test-access-token",
        RefreshToken = "test-refresh-token",
        ExpiresIn = 3600,
        ExpiresAt = 1234567890,
        UserInfo = new IdentityUserInfo { UserId = "identity-account-id", Username = "display-name", AuthMethod = method }
    };

    private void SetupIdentity(IdentityTokenResponse response) => SetupIdentity(() => new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(response)
    });

    private void SetupIdentity(Func<HttpResponseMessage> response) => Factory.MockIdentityHttpHandler.Protected()
        .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
        .ReturnsAsync(response);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task BothMethods_ReturnSameBusinessIdentityAndStudents(int studentCount)
    {
        var studentResponse = new StudentsByAccountResult();
        for (var i = 0; i < studentCount; i++)
        {
            studentResponse.Students.Add(new StudentInfoDto
            {
                Id = $"student-{i}", Name = $"Student {i}", Grade = i + 1, IsDefault = i == studentCount - 1
            });
        }
        Factory.MockStudentClient.Setup(x => x.GetStudentsByIdentityAccountIdStrictAsync("identity-account-id", It.IsAny<CancellationToken>()))
            .ReturnsAsync(studentResponse);

        var results = new List<LoginResponse>();
        foreach (var method in new[] { "password", "sms" })
        {
            SetupIdentity(Success(method));
            var response = await Client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            json.GetProperty("accessToken").GetString().Should().Be("test-access-token");
            json.GetProperty("userInfo").GetProperty("userId").GetString().Should().Be("identity-account-id");
            var result = json.Deserialize<LoginResponse>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            result.Success.Should().BeTrue();
            result.StudentLookupConfirmed.Should().BeTrue();
            result.HasStudent.Should().Be(studentCount > 0);
            result.Students.Should().HaveCount(studentCount);
            result.UserInfo!.AuthMethod.Should().Be(method);
            results.Add(result);
        }
        results[0].Students.Should().BeEquivalentTo(results[1].Students, options => options.WithStrictOrdering());
        results[0].UserInfo!.Username.Should().Be(results[1].UserInfo!.Username);
        results[0].UserInfo!.UserId.Should().Be(results[1].UserInfo!.UserId);
        results[0].Students.Should().BeEquivalentTo(studentResponse.Students.Select(s => new
        {
            s.Id, s.Name, s.Grade, s.IsDefault
        }), options => options.ExcludingMissingMembers().WithStrictOrdering());
        Factory.FetcherRequestedAccountIds.Should().Equal("identity-account-id", "identity-account-id");
        Factory.MockStudentClient.Verify(x => x.GetStudentsByIdentityAccountIdStrictAsync("identity-account-id", It.IsAny<CancellationToken>()), Times.Exactly(2));
        Factory.MockStudentClient.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("password")]
    [InlineData("sms")]
    public async Task Login_UsesOnlyItsGrantCredentialsAndApplicationHeaders(string method)
    {
        JsonElement sent = default;
        Factory.MockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Returns(async (HttpRequestMessage request, CancellationToken ct) =>
            {
                request.Method.Should().Be(HttpMethod.Post);
                request.RequestUri!.AbsolutePath.Should().Be("/api/auth/token");
                request.Headers.GetValues("X-Admin-AppId").Should().ContainSingle().Which.Should().Be("test-app-id");
                request.Headers.GetValues("X-Admin-AppSecret").Should().ContainSingle().Which.Should().Be("test-app-secret");
                sent = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)).RootElement.Clone();
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Success(method)) };
            });
        Factory.MockStudentClient.Setup(x => x.GetStudentsByIdentityAccountIdStrictAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StudentsByAccountResult());

        var response = await Client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        response.EnsureSuccessStatusCode();
        sent.GetProperty("grantType").GetString().Should().Be(method);
        sent.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(method == "password"
            ? new[] { "grantType", "username", "password" } : new[] { "grantType", "phone", "code" });
        if (method == "password")
        {
            sent.GetProperty("username").GetString().Should().Be("login-name");
            sent.GetProperty("password").GetString().Should().Be(" password with spaces ");
        }
        else
        {
            sent.GetProperty("phone").GetString().Should().Be("13800138000");
            sent.GetProperty("code").GetString().Should().Be("123456");
        }
        Factory.MockIdentityHttpHandler.Protected().Verify("SendAsync", Times.Once(), ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
    }

    [Theory]
    [InlineData(null, "password")]
    [InlineData("", "password")]
    [InlineData(" ", "password")]
    [InlineData("login-name", null)]
    [InlineData("login-name", "")]
    [InlineData("login-name", " ")]
    public async Task PasswordLogin_EmptyCredentials_Returns400WithoutDownstreamCalls(string? username, string? password)
    {
        var response = await Client.PostAsJsonAsync("/api/auth/password-login", new { username, password });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        VerifyNoDownstreamCalls();
    }

    [Theory]
    [InlineData("password")]
    [InlineData("sms")]
    public async Task Login_BusinessFailure_ReturnsNoTokensOrStudents(string method)
    {
        SetupIdentity(Success() with { Success = false, Message = "Credentials rejected" });
        var response = await Client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
        result!.Success.Should().BeFalse();
        result.Message.Should().Be("Credentials rejected");
        result.AccessToken.Should().BeNull();
        result.RefreshToken.Should().BeNull();
        result.UserInfo.Should().BeNull();
        Factory.FetcherCallCount.Should().Be(0);
        Factory.MockStudentClient.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("password", "missing-user")]
    [InlineData("password", "empty-id")]
    [InlineData("password", "blank-id")]
    [InlineData("password", "missing-token")]
    [InlineData("password", "blank-token")]
    [InlineData("sms", "missing-user")]
    [InlineData("sms", "empty-id")]
    [InlineData("sms", "blank-id")]
    [InlineData("sms", "missing-token")]
    [InlineData("sms", "blank-token")]
    public async Task Login_IncompleteSuccess_Returns502WithoutStudents(string method, string defect)
    {
        var token = Success(method);
        token = defect switch
        {
            "missing-user" => token with { UserInfo = null },
            "empty-id" => token with { UserInfo = new IdentityUserInfo { UserId = "" } },
            "blank-id" => token with { UserInfo = new IdentityUserInfo { UserId = " " } },
            "missing-token" => token with { AccessToken = null },
            _ => token with { AccessToken = " " }
        };
        SetupIdentity(token);
        var response = await Client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("test-refresh-token");
        Factory.FetcherCallCount.Should().Be(0);
        Factory.MockStudentClient.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("password", "http")]
    [InlineData("password", "transport")]
    [InlineData("password", "empty")]
    [InlineData("password", "invalid-json")]
    [InlineData("password", "null")]
    [InlineData("sms", "http")]
    [InlineData("sms", "transport")]
    [InlineData("sms", "empty")]
    [InlineData("sms", "invalid-json")]
    [InlineData("sms", "null")]
    public async Task Login_UpstreamFailure_Returns502WithoutStudents(string method, string failure)
    {
        if (failure == "transport")
        {
            Factory.MockIdentityHttpHandler.Protected()
                .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
                .ThrowsAsync(new HttpRequestException("Simulated failure"));
        }
        else
        {
            SetupIdentity(() => new HttpResponseMessage(failure == "http" ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK)
            {
                Content = new StringContent(failure switch { "empty" => "", "null" => "null", _ => "invalid JSON" })
            });
        }
        var response = await Client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        Factory.FetcherCallCount.Should().Be(0);
        Factory.MockStudentClient.VerifyNoOtherCalls();
        Factory.MockIdentityHttpHandler.Protected().Verify("SendAsync", Times.Once(), ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
    }

    [Theory]
    [InlineData("password")]
    [InlineData("sms")]
    public async Task Login_StudentServiceFailure_StillReturnsAuthenticatedUser(string method)
    {
        SetupIdentity(Success(method));
        Factory.MockStudentClient.Setup(x => x.GetStudentsByIdentityAccountIdStrictAsync("identity-account-id", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Simulated student failure"));
        var response = await Client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        result!.Success.Should().BeTrue();
        result.UserInfo!.UserId.Should().Be("identity-account-id");
        result.StudentLookupConfirmed.Should().BeFalse();
        result.HasStudent.Should().BeFalse();
        result.Students.Should().BeEmpty();
        Factory.FetcherRequestedAccountIds.Should().ContainSingle().Which.Should().Be("identity-account-id");
    }

    [Theory]
    [InlineData("password", false)]
    [InlineData("password", true)]
    [InlineData("sms", false)]
    [InlineData("sms", true)]
    public async Task Login_Cancellation_PropagatesWithoutRetry(string method, bool cancelStudent)
    {
        using var cts = new CancellationTokenSource();
        var exchange = new Mock<IIdentityTokenExchange>();
        var fetcher = new Mock<IStudentInfoFetcher>();
        exchange.Setup(x => x.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), cts.Token))
            .Returns<IdentityTokenRequest, CancellationToken>((_, _) =>
            {
                if (!cancelStudent)
                {
                    cts.Cancel();
                    return Task.FromCanceled<IdentityTokenResponse>(cts.Token);
                }
                return Task.FromResult(Success(method));
            });
        fetcher.Setup(x => x.FetchStrictAsync("identity-account-id", cts.Token))
            .Returns<string, CancellationToken>((_, _) =>
            {
                cts.Cancel();
                return Task.FromCanceled<List<Ruoyu.Study.PortalAuthBff.Shared.Models.StudentInfo>>(cts.Token);
            });
        var controller = new AuthController(fetcher.Object, Mock.Of<IIdentitySmsService>(), exchange.Object,
            Factory.Services.GetRequiredService<IHttpClientFactory>(), NullLogger<AuthController>.Instance);
        Func<Task> act = () => method == "password"
            ? controller.PasswordLogin(new PasswordLoginRequest { Username = "login-name", Password = "password" }, cts.Token)
            : controller.SmsLogin(new SmsLoginRequest { Phone = "13800138000", Code = "123456" }, cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
        exchange.Verify(x => x.ExchangeAsync(It.Is<IdentityTokenRequest>(r => r.ClientType == "user"), cts.Token), Times.Once());
        fetcher.Verify(x => x.FetchStrictAsync("identity-account-id", cts.Token), cancelStudent ? Times.Once() : Times.Never());
    }

    [Theory]
    [InlineData("password", false)]
    [InlineData("sms", false)]
    [InlineData("password", true)]
    [InlineData("sms", true)]
    public async Task TeacherLoginReturnsLearnerProfilesOnlyWithExplicitGrant(string method, bool enabled)
    {
        Factory.AllowedStudents = [new() { Id = "mapped-learner", Name = "Learner" }];
        Factory.MockTeacherHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { isTeacher = true, studentPortalEnabled = enabled }) });
        SetupIdentity(Success(method));
        using var response = await Client.PostAsJsonAsync("/api/auth/" + method + "-login", Credentials(method));
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        login!.IsTeacher.Should().BeTrue();
        login.StudentPortalEnabled.Should().Be(enabled);
        login.HasStudent.Should().Be(enabled);
        login.Students.Should().HaveCount(enabled ? 1 : 0);
        login.RefreshToken.Should().NotBeNullOrEmpty();
        Factory.FetcherCallCount.Should().Be(enabled ? 1 : 0);
    }

    [Theory]
    [InlineData(true, 403)]
    [InlineData(null, 503)]
    public async Task ProtectedStudentOperationsAndInboundSsoCheckLiveMembership(bool? teacher, int status)
    {
        SetupAuthenticatedClient();
        Factory.MockTeacherHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => teacher.HasValue
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { isTeacher = teacher }) }
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var sso = await Client.PostAsJsonAsync("/api/auth/sso", new { refreshToken = "synthetic" });
        using var homework = await Client.GetAsync("/api/homework?studentId=mapped-learner");
        ((int)sso.StatusCode).Should().Be(status);
        ((int)homework.StatusCode).Should().Be(status);
        VerifyNoDownstreamCalls();
    }

    private void VerifyNoDownstreamCalls()
    {
        Factory.MockIdentityHttpHandler.Protected().Verify("SendAsync", Times.Never(), ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
        Factory.FetcherCallCount.Should().Be(0);
        Factory.MockStudentClient.VerifyNoOtherCalls();
    }
}
