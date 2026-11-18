using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Database;
using Xunit;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace TeacherWebApi.Tests;

/// <summary>
/// IKMFVO real-Program tests: on Teacher Portal every action of the shared mistake review and
/// upload controllers (except anonymous GET /api/image) requires an account that the teacher
/// table confirms at request time. A JWT role claim alone is not enough.
/// </summary>
public sealed class SharedMistakeStaffAuthorizationTests
{
    private const string ItemId = "10000000-0000-0000-0000-000000000001";

    private static readonly (string Method, string Path)[] GatedEndpoints =
    {
        // MistakeReviewBff.Shared (12 actions)
        ("GET", "/api/mistake/pending-items"),
        ("GET", "/api/mistake/pending-reviews"),
        ("GET", "/api/mistake/review-detail/source-1"),
        ("POST", "/api/mistake/review-item"),
        ("POST", "/api/mistake/add-item"),
        ("GET", "/api/mistake/list?studentId=student-1"),
        ("GET", $"/api/mistake/{ItemId}"),
        ("GET", $"/api/mistake/{ItemId}/images/0?studentId=student-1"),
        ("POST", $"/api/mistake/{ItemId}/reanalyze?studentId=student-1"),
        ("GET", "/api/mistake/reanalyze/jobs?ids=job-1"),
        ("GET", "/api/mistake/reanalyze/active-jobs"),
        ("POST", $"/api/mistake/{ItemId}/return?studentId=student-1"),
        // MistakeUploadBff.Shared UploadRecordController (8 actions)
        ("GET", "/api/pending/list?studentId=student-1"),
        ("POST", "/api/pending/batch-status"),
        ("GET", "/api/upload-record/list?studentId=student-1"),
        ("GET", "/api/upload-record/record-1?studentId=student-1"),
        ("DELETE", "/api/upload-record/record-1/image/0?studentId=student-1"),
        ("DELETE", "/api/upload-record/record-1?studentId=student-1"),
        ("POST", "/api/upload-record/record-1/append-images"),
        ("POST", "/api/upload-record/record-1/resubmit?studentId=student-1"),
        // MistakeUploadBff.Shared ImageUploadController (all but anonymous GET /api/image)
        ("POST", "/api/image/upload-part"),
        ("POST", "/api/image/upload"),
        ("POST", "/api/image/check-images"),
    };

    [Fact]
    public async Task StudentToken_IsForbiddenWithoutDownstreamCalls()
    {
        using var factory = new StaffFactory();
        using var client = factory.CreateClient(Token("student-account", "student"));

        foreach (var (method, path) in GatedEndpoints)
        {
            var endpoint = $"{method} {path}";
            factory.ClearInvocations();
            using var response = await client.SendAsync(Request(method, path));

            await AssertStaffForbiddenAsync(response, endpoint);
            factory.AssertNoDownstreamCalls(endpoint);
        }
    }

    [Fact]
    public async Task AssistantToken_IsForbiddenOnTeacherPortal()
    {
        using var factory = new StaffFactory();
        using var client = factory.CreateClient(Token("assistant-account", "assistant"));

        foreach (var (method, path) in GatedEndpoints)
        {
            var endpoint = $"{method} {path}";
            factory.ClearInvocations();
            using var response = await client.SendAsync(Request(method, path));

            await AssertStaffForbiddenAsync(response, endpoint);
            factory.AssertNoDownstreamCalls(endpoint);
        }
    }

    [Fact]
    public async Task RemovedTeacherWithTeacherRoleClaim_IsForbidden()
    {
        using var factory = new StaffFactory();
        var teachers = factory.Services.GetRequiredService<TeacherDbService>();
        teachers.AddTeacherByUserId("removed-teacher", new List<int> { 1 });
        teachers.RemoveTeacherByUserId("removed-teacher").Should().BeTrue();
        using var client = factory.CreateClient(Token("removed-teacher", "teacher"));

        foreach (var (method, path) in GatedEndpoints)
        {
            var endpoint = $"{method} {path}";
            factory.ClearInvocations();
            using var response = await client.SendAsync(Request(method, path));

            await AssertStaffForbiddenAsync(response, endpoint);
            factory.AssertNoDownstreamCalls(endpoint);
        }
    }

    [Fact]
    public async Task TokenWithoutAccountId_IsForbidden()
    {
        using var factory = new StaffFactory();
        using var client = factory.CreateClient(Token(null, "teacher"));

        foreach (var (method, path) in GatedEndpoints)
        {
            var endpoint = $"{method} {path}";
            factory.ClearInvocations();
            using var response = await client.SendAsync(Request(method, path));

            await AssertStaffForbiddenAsync(response, endpoint);
            factory.AssertNoDownstreamCalls(endpoint);
        }
    }

    [Fact]
    public async Task RoleStoreFailure_Returns503WithoutDownstreamCalls()
    {
        using var factory = new StaffFactory(new ThrowingRoleStore());
        using var client = factory.CreateClient(Token("teacher-1", "teacher"));

        foreach (var (method, path) in GatedEndpoints)
        {
            var endpoint = $"{method} {path}";
            factory.ClearInvocations();
            using var response = await client.SendAsync(Request(method, path));

            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, endpoint);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            json.RootElement.GetProperty("success").GetBoolean().Should().BeFalse();
            json.RootElement.GetProperty("errorCode").GetString().Should().Be("STAFF_CHECK_UNAVAILABLE", endpoint);
            json.RootElement.GetProperty("message").GetString().Should().Be("权限校验暂不可用，请稍后重试", endpoint);
            factory.AssertNoDownstreamCalls(endpoint);
        }
    }

    [Fact]
    public async Task NoToken_StaysUnauthorized()
    {
        using var factory = new StaffFactory();
        using var client = factory.CreateClient();

        foreach (var (method, path) in GatedEndpoints)
        {
            var endpoint = $"{method} {path}";
            factory.ClearInvocations();
            using var response = await client.SendAsync(Request(method, path));

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, endpoint);
            factory.AssertNoDownstreamCalls(endpoint);
        }
    }

    [Fact]
    public async Task VerifiedTeacher_PassesTheStaffCheck()
    {
        using var factory = new StaffFactory();
        factory.Services.GetRequiredService<TeacherDbService>().AddTeacherByUserId("teacher-1", new List<int> { 1, 2 });
        using var client = factory.CreateClient(Token("teacher-1", "teacher"));

        foreach (var (method, path) in GatedEndpoints)
        {
            var endpoint = $"{method} {path}";
            factory.ClearInvocations();
            using var response = await client.SendAsync(Request(method, path));

            response.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized, endpoint);
            response.StatusCode.Should().NotBe(HttpStatusCode.ServiceUnavailable, endpoint);
            (await response.Content.ReadAsStringAsync()).Should().NotContain("STAFF_FORBIDDEN", endpoint);
        }
    }

    [Fact]
    public async Task TeacherKnownOnlyByPhone_IsForbiddenUntilTheUserIdIsLinked()
    {
        using var factory = new StaffFactory();
        factory.Services.GetRequiredService<TeacherDbService>().AddTeacher("13800000000", new List<int> { 1 });
        using var client = factory.CreateClient(Token("teacher-not-linked", "teacher"));

        using var response = await client.GetAsync("/api/mistake/pending-reviews");

        await AssertStaffForbiddenAsync(response);
        factory.AssertNoDownstreamCalls();
    }

    [Fact]
    public async Task VerifiedTeacher_KeepsTheExistingPendingReviewsResponse()
    {
        using var factory = new StaffFactory();
        factory.Services.GetRequiredService<TeacherDbService>().AddTeacherByUserId("teacher-1", new List<int> { 1 });
        factory.Mistake
            .Setup(c => c.GetPendingReviewUploadsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<IReadOnlyList<int>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PendingReviewUploadListResult());
        using var client = factory.CreateClient(Token("teacher-1", "teacher"));

        using var response = await client.GetAsync("/api/mistake/pending-reviews");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("\"success\":true");
        factory.Mistake.Verify(c => c.GetPendingReviewUploadsAsync(
            It.IsAny<int>(), It.IsAny<int>(), It.Is<IReadOnlyList<int>?>(s => s != null && s.SequenceEqual(new[] { 1 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task VerifiedTeacherOutsideTheItemSubject_GetsSubjectForbidden()
    {
        using var factory = new StaffFactory();
        factory.Services.GetRequiredService<TeacherDbService>().AddTeacherByUserId("teacher-1", new List<int> { 1, 2 });
        factory.Mistake
            .Setup(c => c.GetMistakeItemAsync(ItemId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakeItemDto { Id = ItemId, StudentId = "student-1", Subject = 3, SourceUploadId = "upload-1" });
        using var client = factory.CreateClient(Token("teacher-1", "teacher"));

        using var response = await client.GetAsync($"/api/mistake/{ItemId}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("errorCode").GetString().Should().Be("MISTAKE_SUBJECT_FORBIDDEN");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("student")]
    public async Task AnonymousImageProxy_StaysOpen(string? role)
    {
        using var factory = new StaffFactory();
        factory.Mistake
            .Setup(c => c.GetPresignedUrlAsync("mistakes/safe.png", It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakePresignedUrlResult { Url = "https://oss.example.invalid/safe" });
        using var client = role == null ? factory.CreateClient() : factory.CreateClient(Token("student-account", role));

        using var response = await client.GetAsync("/api/image?path=mistakes/safe.png");

        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.AbsoluteUri.Should().Be("https://oss.example.invalid/safe");
    }

    private static HttpRequestMessage Request(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST")
        {
            if (path == "/api/image/upload-part")
            {
                var form = new MultipartFormDataContent();
                var image = new ByteArrayContent(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 });
                image.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                form.Add(image, "image", "part.jpg");
                request.Content = form;
            }
            else
            {
                request.Content = new StringContent(
                    "{\"id\":\"" + ItemId + "\",\"reviewStatus\":2,\"subject\":1,\"grade\":7,\"studentId\":\"student-1\",\"sourceUploadId\":\"upload-1\",\"sourceRegions\":[],\"ids\":[\"record-1\"],\"partIds\":[\"part-1\"],\"imageHashes\":[\"hash\"]}",
                    Encoding.UTF8,
                    "application/json");
            }
        }
        return request;
    }

    private static async Task AssertStaffForbiddenAsync(HttpResponseMessage response, string because = "")
    {
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, because);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("success").GetBoolean().Should().BeFalse(because);
        json.RootElement.GetProperty("errorCode").GetString().Should().Be("STAFF_FORBIDDEN", because);
        json.RootElement.GetProperty("message").GetString().Should().Be("当前账号不具备该门户的教职权限", because);
    }

    private static string Token(string? accountId, string role)
    {
        var claims = new List<Claim> { new("role", role) };
        if (accountId != null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, accountId));
            claims.Add(new Claim("sub", accountId));
        }
        var token = new JwtSecurityToken("QuantumZhou.Identity", "QuantumZhou.microservices", claims, expires: DateTime.UtcNow.AddMinutes(5));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class ThrowingRoleStore : IRoleStore
    {
        public Task<bool> IsRoleByUserIdAsync(string userId, CancellationToken ct = default)
            => throw new InvalidOperationException("staff table unavailable");

        public Task<bool> IsRoleByPhoneAsync(string phone, CancellationToken ct = default)
            => throw new InvalidOperationException("staff table unavailable");

        public Task UpdateUserIdAsync(string phone, string userId, CancellationToken ct = default)
            => throw new InvalidOperationException("staff table unavailable");
    }

    private sealed class StaffFactory : WebApplicationFactory<Program>
    {
        private readonly IRoleStore? _roleStore;

        public StaffFactory(IRoleStore? roleStore = null)
        {
            _roleStore = roleStore;
            Environment.SetEnvironmentVariable("IdentityService__AppId", "test-app-id");
            Environment.SetEnvironmentVariable("IdentityService__AppSecret", "test-app-secret");
            Environment.SetEnvironmentVariable("PostgreSql__Host", "localhost");
            Environment.SetEnvironmentVariable("PostgreSql__Port", "5432");
            Environment.SetEnvironmentVariable("PostgreSql__Username", "postgres");
            Environment.SetEnvironmentVariable("PostgreSql__Password", "postgres");
            Environment.SetEnvironmentVariable("Database__Name", "staff-authorization-inmemory");
        }

        public Mock<IMistakeHttpClient> Mistake { get; } = new();
        public Mock<IStudentHttpClient> Student { get; } = new();

        public HttpClient CreateClient(string token)
        {
            var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        public new HttpClient CreateClient()
            => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        public void AssertNoDownstreamCalls(string because = "")
        {
            Mistake.Invocations.Should().BeEmpty(because);
            Student.Invocations.Should().BeEmpty(because);
        }

        public void ClearInvocations()
        {
            Mistake.Invocations.Clear();
            Student.Invocations.Clear();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            var databaseName = "staff-authorization-" + Guid.NewGuid();
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<TeacherDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TeacherDbContext>>();
                services.AddDbContext<TeacherDbContext>(o => o.UseInMemoryDatabase(databaseName));
                services.RemoveAll<IMistakeHttpClient>();
                services.AddSingleton(Mistake.Object);
                services.RemoveAll<IStudentHttpClient>();
                services.AddSingleton(Student.Object);
                if (_roleStore != null)
                {
                    services.RemoveAll<IRoleStore>();
                    services.AddSingleton(_roleStore);
                }
                services.AddAuthentication(BoundaryTestAuthHandler.AuthenticationScheme)
                    .AddScheme<AuthenticationSchemeOptions, BoundaryTestAuthHandler>(BoundaryTestAuthHandler.AuthenticationScheme, null);
            });
        }
    }
}
