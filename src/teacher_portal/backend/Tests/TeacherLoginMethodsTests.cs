using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Controllers;
using TeacherWebApi.Database;
using TeacherWebApi.Models;
using Xunit;

namespace TeacherWebApi.Tests;

public class TeacherLoginMethodsTests
{
    private const string UserId = "authenticated-identity-id";
    private const string Phone = "13800138000";
    private static object Credentials(string method) => method == "password"
        ? new { username = "login-name", password = " password with spaces ", userId = "injected-id", role = "teacher", phone = "13900000000" }
        : (object)new { phone = Phone, code = "123456", userId = "injected-id" };

    private static IdentityTokenResponse Success(string method = "password") => new()
    {
        Success = true, Message = "Success", AccessToken = "test-access", RefreshToken = "test-refresh",
        ExpiresIn = 3600, ExpiresAt = 1234567890,
        UserInfo = new IdentityUserInfo { UserId = UserId, Username = "display-name", AuthMethod = method, Roles = ["teacher"] }
    };

    private static void Identity(TeacherLoginWebApplicationFactory factory, IdentityTokenResponse response) =>
        factory.IdentityResponse = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(response) });

    private static TeacherDbService Database(TeacherLoginWebApplicationFactory factory) => factory.Services.GetRequiredService<TeacherDbService>();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task BothMethods_ReturnSameBusinessIdentitySubjectsAndStudents(int count)
    {
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        var db = Database(factory);
        db.AddTeacherByUserId(UserId, [1, 2], Phone, "Existing teacher");
        var students = new StudentsByAccountResult();
        for (var i = 0; i < count; i++)
            students.Students.Add(new StudentInfoDto { Id = $"student-{i}", Name = $"Student {i}", Grade = i + 1, IsDefault = i == count - 1 });
        factory.Students.Setup(x => x.GetStudentsByIdentityAccountIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(students);
        var results = new List<TeacherLoginResponse>();
        foreach (var method in new[] { "password", "sms" })
        {
            Identity(factory, Success(method));
            var response = await client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            json.GetProperty("accessToken").GetString().Should().Be("test-access");
            var result = json.Deserialize<TeacherLoginResponse>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            result.Success.Should().BeTrue();
            result.IsTeacher.Should().BeTrue();
            result.HasStudent.Should().Be(count > 0);
            result.UserInfo!.UserId.Should().Be(UserId);
            result.UserInfo.AuthMethod.Should().Be(method);
            result.UserInfo.DisplayName.Should().Be("Existing teacher");
            result.UserInfo.Subjects.Should().Equal(1, 2);
            result.UserInfo.SubjectsName.Should().NotBeEmpty();
            result.Students.Should().HaveCount(count);
            results.Add(result);
        }
        results[0].UserInfo.Should().BeEquivalentTo(results[1].UserInfo, options => options.Excluding(x => x!.AuthMethod));
        results[0].Students.Should().BeEquivalentTo(results[1].Students, options => options.WithStrictOrdering());
        results[0].Students.Should().BeEquivalentTo(students.Students.Select(x => new { x.Id, x.Name, x.Grade, x.IsDefault }), options => options.ExcludingMissingMembers().WithStrictOrdering());
        factory.Students.Verify(x => x.GetStudentsByIdentityAccountIdAsync(UserId, It.IsAny<CancellationToken>()), Times.Exactly(2));
        factory.Students.VerifyNoOtherCalls();
        factory.IdentityCalls.Should().Be(2);
    }

    [Theory]
    [InlineData("password")]
    [InlineData("sms")]
    public async Task Login_UsesOnlyGrantCredentialsAndRealAnonymousRoute(string method)
    {
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        Database(factory).AddTeacherByUserId(UserId, [], Phone);
        factory.Students.Setup(x => x.GetStudentsByIdentityAccountIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(new StudentsByAccountResult());
        JsonElement body = default;
        factory.IdentityResponse = async (request, ct) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.AbsolutePath.Should().Be("/api/auth/token");
            body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)).RootElement.Clone();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Success(method)) };
        };
        var response = await client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.GetProperty("grantType").GetString().Should().Be(method);
        body.EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo(method == "password"
            ? new[] { "grantType", "username", "password" } : new[] { "grantType", "phone", "code" });
        if (method == "password")
        {
            body.GetProperty("password").GetString().Should().Be(" password with spaces ");
            body.GetProperty("username").GetString().Should().Be("login-name");
        }
        factory.IdentityCalls.Should().Be(1);
    }

    [Theory]
    [InlineData(null, "password")]
    [InlineData("", "password")]
    [InlineData(" ", "password")]
    [InlineData("login-name", null)]
    [InlineData("login-name", "")]
    [InlineData("login-name", " ")]
    public async Task PasswordLogin_EmptyCredentials_Returns400WithoutDownstream(string? username, string? password)
    {
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/password-login", new { username, password });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.IdentityCalls.Should().Be(0);
        factory.Students.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("password")]
    [InlineData("sms")]
    public async Task Login_BusinessFailure_ReturnsNoTokensOrStudents(string method)
    {
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        Identity(factory, Success() with { Success = false, Message = "Rejected" });
        var response = await client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<TeacherLoginResponse>();
        result!.Success.Should().BeFalse();
        result.Message.Should().Be("Rejected");
        result.AccessToken.Should().BeNull();
        result.RefreshToken.Should().BeNull();
        result.UserInfo.Should().BeNull();
        factory.Students.VerifyNoOtherCalls();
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
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        var token = Success(method);
        token = defect switch
        {
            "missing-user" => token with { UserInfo = null },
            "empty-id" => token with { UserInfo = new IdentityUserInfo { UserId = "" } },
            "blank-id" => token with { UserInfo = new IdentityUserInfo { UserId = " " } },
            "missing-token" => token with { AccessToken = null },
            _ => token with { AccessToken = " " }
        };
        Identity(factory, token);
        var response = await client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("test-refresh");
        factory.IdentityCalls.Should().Be(1);
        factory.Students.VerifyNoOtherCalls();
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
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        factory.IdentityResponse = (_, _) => failure == "transport"
            ? Task.FromException<HttpResponseMessage>(new HttpRequestException("Simulated transport failure"))
            : Task.FromResult(new HttpResponseMessage(failure == "http" ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK)
            { Content = new StringContent(failure switch { "empty" => "", "null" => "null", _ => "invalid JSON" }) });
        var response = await client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("test-refresh");
        factory.IdentityCalls.Should().Be(1);
        factory.Students.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("password", false, "teacher")]
    [InlineData("sms", false, "teacher")]
    [InlineData("password", true, "student")]
    [InlineData("sms", true, "student")]
    [InlineData("password", true, null)]
    [InlineData("sms", true, null)]
    public async Task Login_RequiresLocalMembershipAndTeacherRoleWithoutBackfill(string method, bool localTeacher, string? role)
    {
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        var db = Database(factory);
        if (localTeacher) db.AddTeacherByUserId(UserId, [1], "existing-phone");
        var token = Success(method);
        token.UserInfo!.Roles = role == null ? null! : [role];
        Identity(factory, token);
        var response = await client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<TeacherLoginResponse>();
        result!.Success.Should().BeFalse();
        result.IsTeacher.Should().BeFalse();
        result.AccessToken.Should().BeNull();
        result.RefreshToken.Should().BeNull();
        factory.Students.VerifyNoOtherCalls();
        if (localTeacher) db.GetByUserId(UserId)!.Phone.Should().Be("existing-phone");
    }

    [Theory]
    [InlineData("")]
    [InlineData("existing-phone")]
    public async Task PasswordLogin_PreservesExistingMappingPhoneAndSubjects(string phone)
    {
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        var db = Database(factory);
        var before = db.AddTeacherByUserId(UserId, [1, 2], phone, "Stored name");
        Identity(factory, Success());
        factory.Students.Setup(x => x.GetStudentsByIdentityAccountIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(new StudentsByAccountResult());
        var response = await client.PostAsJsonAsync("/api/auth/password-login", Credentials("password"));
        var result = await response.Content.ReadFromJsonAsync<TeacherLoginResponse>();
        result!.Success.Should().BeTrue();
        result.UserInfo!.Phone.Should().Be(phone);
        var after = db.GetByUserId(UserId)!;
        new { after.Id, after.UserId, after.Phone, after.Username, after.CreatedAt, after.UpdatedAt }
            .Should().BeEquivalentTo(new { before.Id, before.UserId, before.Phone, before.Username, before.CreatedAt, before.UpdatedAt });
        after.Subjects.Select(x => new { x.Id, x.Subject, x.TeacherId, x.CreatedAt }).Should().BeEquivalentTo(
            before.Subjects.Select(x => new { x.Id, x.Subject, x.TeacherId, x.CreatedAt }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SmsLogin_PreservesVerifiedPhoneCompatibilityAndBackfills(bool initiallyBound)
    {
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        var db = Database(factory);
        if (initiallyBound) db.AddTeacherByUserId(UserId, [1], "");
        else db.AddTeacher(Phone, [1]);
        Identity(factory, Success("sms"));
        factory.Students.Setup(x => x.GetStudentsByIdentityAccountIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(new StudentsByAccountResult());
        var response = await client.PostAsJsonAsync("/api/auth/sms-login", Credentials("sms"));
        var result = await response.Content.ReadFromJsonAsync<TeacherLoginResponse>();
        result!.Success.Should().BeTrue();
        db.GetByUserId(UserId)!.Phone.Should().Be(Phone);
        db.GetSubjectsByUserId(UserId).Should().Equal(1);
    }

    [Theory]
    [InlineData("password")]
    [InlineData("sms")]
    public async Task Login_NoSubjectsRemainsSuccessful(string method)
    {
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        Database(factory).AddTeacherByUserId(UserId, [], Phone);
        Identity(factory, Success(method));
        factory.Students.Setup(x => x.GetStudentsByIdentityAccountIdAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(new StudentsByAccountResult());
        var response = await client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        var result = await response.Content.ReadFromJsonAsync<TeacherLoginResponse>();
        result!.Success.Should().BeTrue();
        result.UserInfo!.HasSubjects.Should().BeFalse();
        result.UserInfo.SubjectsName.Should().BeEmpty();
    }

    [Theory]
    [InlineData("password")]
    [InlineData("sms")]
    public async Task Login_StudentServiceFailureUsesSharedDegradation(string method)
    {
        using var factory = new TeacherLoginWebApplicationFactory();
        using var client = factory.CreateClient();
        Database(factory).AddTeacherByUserId(UserId, [1], Phone);
        Identity(factory, Success(method));
        factory.Students.Setup(x => x.GetStudentsByIdentityAccountIdAsync(UserId, It.IsAny<CancellationToken>())).ThrowsAsync(new HttpRequestException("Simulated student failure"));
        var response = await client.PostAsJsonAsync($"/api/auth/{method}-login", Credentials(method));
        var result = await response.Content.ReadFromJsonAsync<TeacherLoginResponse>();
        result!.Success.Should().BeTrue();
        result.HasStudent.Should().BeFalse();
        result.Students.Should().BeEmpty();
        factory.Students.Verify(x => x.GetStudentsByIdentityAccountIdAsync(UserId, It.IsAny<CancellationToken>()), Times.Once());
    }

    [Theory]
    [InlineData("password", false)]
    [InlineData("password", true)]
    [InlineData("sms", false)]
    [InlineData("sms", true)]
    public async Task Login_CancellationPropagatesWithoutRetry(string method, bool cancelStudent)
    {
        using var cts = new CancellationTokenSource();
        var exchange = new Mock<IIdentityTokenExchange>();
        var fetcher = new Mock<IStudentInfoFetcher>();
        var db = new Mock<TeacherDbService>(Mock.Of<IServiceProvider>(), NullLogger<TeacherDbService>.Instance);
        db.Setup(x => x.IsTeacherByUserId(UserId)).Returns(true);
        exchange.Setup(x => x.ExchangeAsync(It.IsAny<IdentityTokenRequest>(), cts.Token))
            .Returns<IdentityTokenRequest, CancellationToken>((_, _) =>
            {
                if (!cancelStudent) { cts.Cancel(); return Task.FromCanceled<IdentityTokenResponse>(cts.Token); }
                return Task.FromResult(Success(method));
            });
        fetcher.Setup(x => x.FetchAsync(UserId, cts.Token)).Returns<string, CancellationToken>((_, _) =>
        { cts.Cancel(); return Task.FromCanceled<List<StudentInfo>>(cts.Token); });
        var controller = new AuthController(Mock.Of<IIdentitySmsService>(), exchange.Object, Mock.Of<IRoleStore>(), fetcher.Object, db.Object, NullLogger<AuthController>.Instance);
        Func<Task> action = () => method == "password"
            ? controller.PasswordLogin(new PasswordLoginRequest { Username = "login-name", Password = "password" }, cts.Token)
            : controller.SmsLogin(new SmsLoginRequest { Phone = Phone, Code = "123456" }, cts.Token);
        await action.Should().ThrowAsync<OperationCanceledException>();
        exchange.Verify(x => x.ExchangeAsync(It.Is<IdentityTokenRequest>(r => r.ClientType == "teacher" && r.Grant == (method == "password" ? IdentityTokenGrant.Password : IdentityTokenGrant.Sms)), cts.Token), Times.Once());
        fetcher.Verify(x => x.FetchAsync(UserId, cts.Token), cancelStudent ? Times.Once() : Times.Never());
    }
}
