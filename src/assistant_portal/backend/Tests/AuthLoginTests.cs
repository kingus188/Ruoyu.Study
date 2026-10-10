using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssistantWebApi.Controllers;
using AssistantWebApi.Database;
using AssistantWebApi.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

namespace AssistantWebApi.Tests;

public class AuthLoginTests : TestBase
{
    private const string UserId = "authenticated-id";
    private const string Phone = "13800138000";
    private const string Password = "  synthetic-password  ";

    public AuthLoginTests(CustomWebApplicationFactory factory) : base(factory) { }

    private Task<HttpResponseMessage> LoginAsync(bool password) => Client.PostAsJsonAsync(
        $"/api/auth/{(password ? "password" : "sms")}-login",
        password ? (object)new { username = "request-account", password = Password,
            userId = "forged-id", role = "assistant", phone = "13900000000" }
            : new { phone = Phone, code = "123456", userId = "forged-id" });

    private static IdentityTokenResponse IdentitySuccess(bool password) => new()
    {
        Success = true, Message = "OK", AccessToken = "access", RefreshToken = "refresh",
        ExpiresIn = 3600, ExpiresAt = 123456789,
        UserInfo = new IdentityUserInfo
        {
            UserId = UserId, Username = "authenticated-account", AuthMethod = password ? "password" : "sms",
            Roles = ["assistant", "student"]
        }
    };

    private void VerifyNoStudents() => Factory.MockStudentClient.Verify(
        x => x.GetStudentsByIdentityAccountIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);

    private void VerifyIdentityCalls(int count) => Factory.MockIdentityHttpHandler.Protected().Verify(
        "SendAsync", Times.Exactly(count), ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());

    [Theory]
    [InlineData("", "value")]
    [InlineData("account", "")]
    [InlineData(" ", "value")]
    [InlineData("account", " ")]
    [InlineData(null, "value")]
    [InlineData("account", null)]
    public async Task PasswordLogin_EmptyCredentials_DoesNotCallIdentity(string? username, string? password)
    {
        var response = await Client.PostAsJsonAsync("/api/auth/password-login", new { username, password });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        VerifyIdentityCalls(0);
        VerifyNoStudents();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task BothGrants_SameAccount_ReturnSameBusinessDataAndUseAuthenticatedId(int count)
    {
        GetDbService().AddAssistantByUserId(UserId, [1, 3], Phone);
        var students = new StudentsByAccountResult
        {
            Students = Enumerable.Range(0, count).Select(i => new StudentInfoDto
            { Id = $"student-{i}", Name = $"Student {i}", Grade = 1, IsDefault = i == 1 }).ToList()
        };
        SetupStudentClientSuccess(students);
        AssistantLoginResponse? previous = null;
        foreach (var password in new[] { false, true })
        {
            JsonElement sent = default;
            Factory.MockIdentityHttpHandler.Protected()
                .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
                .Returns(async (HttpRequestMessage request, CancellationToken ct) =>
                {
                    Assert.EndsWith("/api/auth/token", request.RequestUri!.AbsolutePath);
                    sent = JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(ct));
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(IdentitySuccess(password)) };
                });
            var response = await LoginAsync(password);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var result = (await response.Content.ReadFromJsonAsync<AssistantLoginResponse>())!;
            Assert.True(result.Success);
            Assert.True(result.IsAssistant);
            Assert.Equal(count > 0, result.HasStudent);
            Assert.Equal(count, result.Students!.Count);
            Assert.Equal(students.Students.Select(x => x.IsDefault), result.Students.Select(x => x.IsDefault));
            Assert.All(result.Students, s => Assert.False(string.IsNullOrEmpty(s.GradeName)));
            Assert.Equal(UserId, result.UserInfo!.UserId);
            Assert.Equal("authenticated-account", result.UserInfo.Username);
            Assert.Equal(Phone, result.UserInfo.Phone);
            Assert.Equal(new[] { 1, 3 }, result.UserInfo.Subjects.OrderBy(x => x));
            Assert.False(string.IsNullOrEmpty(result.UserInfo.SubjectsName));
            Assert.Equal("access", result.AccessToken);
            Assert.Equal("refresh", result.RefreshToken);
            Assert.Equal(123456789, result.ExpiresAt);
            Assert.Equal(password ? "password" : "sms", sent.GetProperty("grantType").GetString());
            if (password)
            {
                Assert.Equal(Password, sent.GetProperty("password").GetString());
                Assert.Equal("request-account", sent.GetProperty("username").GetString());
                Assert.Equal(3, sent.EnumerateObject().Count());
            }
            else
            {
                Assert.Equal(Phone, sent.GetProperty("phone").GetString());
                Assert.Equal("123456", sent.GetProperty("code").GetString());
            }
            if (previous != null)
            {
                result.UserInfo.AuthMethod = previous.UserInfo!.AuthMethod;
                Assert.Equal(JsonSerializer.Serialize(previous), JsonSerializer.Serialize(result));
            }
            previous = result;
        }
        Factory.MockStudentClient.Verify(x => x.GetStudentsByIdentityAccountIdAsync(UserId, It.IsAny<CancellationToken>()), Times.Exactly(2));
        Factory.MockStudentClient.Verify(x => x.GetStudentsByIdentityAccountIdAsync(It.Is<string>(id => id != UserId), It.IsAny<CancellationToken>()), Times.Never);
        VerifyIdentityCalls(2);
        Assert.Equal(Phone, GetDbService().GetByUserId(UserId)!.Phone);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothGrants_StudentServiceFailure_ReturnsSuccessfulEmptyList(bool password)
    {
        GetDbService().AddAssistantByUserId(UserId, [1], Phone);
        SetupIdentityHttpSuccess(IdentitySuccess(password));
        SetupStudentClientRpcException();
        var result = await (await LoginAsync(password)).Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.True(result!.Success);
        Assert.False(result.HasStudent);
        Assert.Empty(result.Students!);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public async Task BothGrants_MissingMembershipOrRole_DeniesWithoutTokensOrMutation(bool password, bool membership, bool role)
    {
        if (membership) GetDbService().AddAssistantByUserId(UserId, [1], "old-phone");
        var identity = IdentitySuccess(password);
        if (!role) identity.UserInfo!.Roles = ["student"];
        SetupIdentityHttpSuccess(identity);
        var response = await LoginAsync(password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<AssistantLoginResponse>())!;
        Assert.False(result.Success);
        Assert.False(result.IsAssistant);
        Assert.Null(result.AccessToken);
        Assert.Null(result.RefreshToken);
        VerifyNoStudents();
        if (membership) Assert.Equal("old-phone", GetDbService().GetByUserId(UserId)!.Phone);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothGrants_NullRoles_DeniesWithoutBackfill(bool password)
    {
        GetDbService().AddAssistantByUserId(UserId, [1]);
        var identity = IdentitySuccess(password);
        identity.UserInfo!.Roles = null!;
        SetupIdentityHttpSuccess(identity);
        var result = await (await LoginAsync(password)).Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.False(result!.Success);
        Assert.False(result.IsAssistant);
        Assert.Null(result.AccessToken);
        Assert.Equal(string.Empty, GetDbService().GetByUserId(UserId)!.Phone);
        VerifyNoStudents();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothGrants_IdentityBusinessFailure_DoesNotLeakTokens(bool password)
    {
        var identity = IdentitySuccess(password) with { Success = false };
        SetupIdentityHttpSuccess(identity);
        var response = await LoginAsync(password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.False(result!.Success);
        Assert.Null(result.AccessToken);
        Assert.Null(result.RefreshToken);
        VerifyNoStudents();
        VerifyIdentityCalls(1);
    }

    [Theory]
    [InlineData(false, "userinfo")]
    [InlineData(true, "userinfo")]
    [InlineData(false, "userid")]
    [InlineData(true, "userid")]
    [InlineData(false, "token")]
    [InlineData(true, "token")]
    public async Task BothGrants_IncompleteSuccess_Returns502WithoutStudentQuery(bool password, string missing)
    {
        var identity = IdentitySuccess(password);
        if (missing == "userinfo") identity = identity with { UserInfo = null };
        if (missing == "userid") identity.UserInfo!.UserId = " ";
        if (missing == "token") identity = identity with { AccessToken = " " };
        SetupIdentityHttpSuccess(identity);
        var response = await LoginAsync(password);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.DoesNotContain("access", await response.Content.ReadAsStringAsync());
        VerifyNoStudents();
        VerifyIdentityCalls(1);
    }

    [Theory]
    [InlineData(false, "network")]
    [InlineData(true, "network")]
    [InlineData(false, "status")]
    [InlineData(true, "status")]
    [InlineData(false, "empty")]
    [InlineData(true, "empty")]
    [InlineData(false, "invalid")]
    [InlineData(true, "invalid")]
    [InlineData(false, "null")]
    [InlineData(true, "null")]
    public async Task BothGrants_IdentityTransportOrBodyFailure_Returns502(bool password, string failure)
    {
        if (failure == "network") SetupIdentityHttpException(new HttpRequestException("synthetic failure"));
        else if (failure == "status") SetupIdentityHttpFailure(HttpStatusCode.ServiceUnavailable);
        else Factory.MockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(failure == "empty" ? "" : failure == "null" ? "null" : "{invalid", Encoding.UTF8, "application/json") });
        var response = await LoginAsync(password);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        VerifyNoStudents();
        VerifyIdentityCalls(1);
    }

    [Fact]
    public async Task PasswordLogin_WithoutPhoneOrSubjects_SucceedsAndPreservesMeNotice()
    {
        GetDbService().AddAssistantByUserId(UserId, []);
        SetupIdentityHttpSuccess(IdentitySuccess(true));
        SetupStudentClientSuccess(new StudentsByAccountResult());
        var result = await (await LoginAsync(true)).Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.True(result!.Success);
        Assert.Equal(string.Empty, result.UserInfo!.Phone);
        Assert.Empty(result.UserInfo.Subjects);
        SetupAuthenticatedClient(UserId, roles: ["assistant"]);
        var me = await (await Client.GetAsync("/api/auth/me")).Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.True(me!.Success);
        Assert.Contains("尚未分配科目", me.Message);
    }

    [Fact]
    public async Task SmsLogin_LegacyPhoneMembership_BackfillsOnlyAfterAuthorization()
    {
        GetDbService().AddAssistant(Phone, [1, 3]);
        SetupIdentityHttpSuccess(IdentitySuccess(false));
        SetupStudentClientSuccess(new StudentsByAccountResult());
        var result = await (await LoginAsync(false)).Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.True(result!.Success);
        Assert.Equal(new[] { 1, 3 }, result.UserInfo!.Subjects.OrderBy(x => x));
        Assert.Equal(UserId, GetDbService().GetByPhone(Phone)!.UserId);
    }

    [Fact]
    public async Task SmsLogin_LegacyPhoneWithWrongRole_DoesNotBackfillId()
    {
        GetDbService().AddAssistant(Phone, [1]);
        var identity = IdentitySuccess(false); identity.UserInfo!.Roles = [];
        SetupIdentityHttpSuccess(identity);
        var result = await (await LoginAsync(false)).Content.ReadFromJsonAsync<AssistantLoginResponse>();
        Assert.False(result!.Success);
        Assert.Null(GetDbService().GetByPhone(Phone)!.UserId);
        VerifyNoStudents();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task BothGrants_Cancellation_PropagatesToEachDependencyWithoutRetry(bool password, bool atStudents)
    {
        using var cts = new CancellationTokenSource();
        var tokenExchange = new Mock<IIdentityTokenExchange>();
        var students = new Mock<IStudentInfoFetcher>();
        var db = new Mock<AssistantDbService>(Factory.Services, NullLogger<AssistantDbService>.Instance);
        db.Setup(x => x.IsAssistantByUserId(UserId)).Returns(true);
        db.Setup(x => x.GetSubjectsByUserId(UserId)).Returns([1]);
        if (atStudents)
        {
            tokenExchange.Setup(x => x.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), cts.Token)).ReturnsAsync(IdentitySuccess(password));
            students.Setup(x => x.FetchAsync(UserId, cts.Token)).Returns((string id, CancellationToken ct) =>
            { cts.Cancel(); return Task.FromCanceled<List<StudentInfo>>(ct); });
        }
        else tokenExchange.Setup(x => x.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), cts.Token))
            .Returns((IdentityTokenRequest request, CancellationToken ct) =>
            { cts.Cancel(); return Task.FromCanceled<IdentityTokenResponse>(ct); });
        var controller = new AuthController(Mock.Of<IIdentitySmsService>(), tokenExchange.Object,
            Mock.Of<IRoleStore>(), students.Object, db.Object, NullLogger<AuthController>.Instance);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => password
            ? controller.PasswordLogin(new PasswordLoginRequest { Username = "account", Password = Password }, cts.Token)
            : controller.SmsLogin(new SmsLoginRequest { Phone = Phone, Code = "123456" }, cts.Token));
        tokenExchange.Verify(x => x.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), cts.Token), Times.Once);
        students.Verify(x => x.FetchAsync(UserId, cts.Token), atStudents ? Times.Once() : Times.Never());
        if (password) db.Verify(x => x.UpdateUserId(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }
}
