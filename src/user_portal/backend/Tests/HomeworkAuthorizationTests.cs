using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

/// <summary>
/// Authorization and request-normalization tests for User Portal Homework endpoints.
/// Covers associated and unauthorized students, canonical outbound values, duplicate field
/// conflicts, query preservation, and fail-closed student information failures.
/// </summary>
public class HomeworkAuthorizationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public HomeworkAuthorizationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateClient(string userId, List<StudentInfo> allowedStudents)
    {
        // Reset shared fixture state so tests do not depend on execution order.
        _factory.AllowedStudents = allowedStudents;
        _factory.HomeworkHandler.Requests.Clear();
        _factory.HomeworkHandler.Responder = null;
        _factory.HomeworkHandler.NextResponse = new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("{\"success\":true}"),
        };
        _factory.FetcherRequestedAccountIds.Clear();
        _factory.MockStudentClient
            .Setup(client => client.PromoteHomeworkImagesAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeworkImagesResult
            {
                Success = true,
                ImagePaths = new List<string> { "uploads/homework/final.jpg" },
            });
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = GenerateJwtToken(userId);
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static string GenerateJwtToken(string userId)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim("sub", userId),
        };
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes("a-very-long-secret-key-for-testing-purposes-only"));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: "QuantumZhou.Identity",
            audience: "QuantumZhou.microservices",
            claims: claims,
            expires: DateTime.Now.AddHours(24),
            signingCredentials: creds);
        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }

    private static StudentInfo MakeStudent(string id) => new() { Id = id, Name = $"Student-{id[..4]}", Grade = 7, IsDefault = false };

    /// <summary>
    /// Returns the most recent outbound request body, or null when no request was sent.
    /// </summary>
    private static string? GetForwardedBody(FakeHomeworkHandler handler)
    {
        var req = handler.Requests.LastOrDefault();
        return req?.Content?.ReadAsStringAsync().Result;
    }

    [Fact]
    public async Task WorksheetDownloadRequiresTheSelectedLearnerAndPreservesPdfBytes()
    {
        var student = MakeStudent(Guid.NewGuid().ToString());
        using var client = CreateClient("worksheet-account", [student]);
        var id = Guid.NewGuid();
        var denied = await client.GetAsync($"/api/homework/{id}/worksheet?studentId={Guid.NewGuid()}");
        denied.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
        var pdf = Encoding.ASCII.GetBytes("%PDF-1.7 fixture");
        _factory.HomeworkHandler.Responder = _ =>
        {
            var content = new ByteArrayContent(pdf);
            content.Headers.ContentType = new("application/pdf");
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content };
        };
        var allowed = await client.GetAsync($"/api/homework/{id}/worksheet?studentId={student.Id}");
        allowed.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        (await allowed.Content.ReadAsByteArrayAsync()).Should().Equal(pdf);
        _factory.HomeworkHandler.Requests.Single().RequestUri!.PathAndQuery.Should().Be($"/api/homework/worksheets/{id}/download?studentId={student.Id}");
    }

    // Associated-student success paths.

    [Fact]
    public async Task List_AllowedStudent_ForwardedWithVerifiedStudentId()
    {
        var student = MakeStudent("student-allowed");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var response = await client.GetAsync($"/api/homework?studentId={student.Id}&page=1&size=20");

        // Assert the explicit success status.
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);

        // Verify the complete outbound request.
        _factory.HomeworkHandler.Requests.Should().HaveCount(1);
        var req = _factory.HomeworkHandler.Requests[0];
        req.Method.Should().Be(HttpMethod.Get);
        req.RequestUri!.ToString().Should().Contain($"/api/homework?");
        var query = req.RequestUri.Query;
        query.Should().Contain($"studentId={student.Id}");
        query.Should().Contain("page=1");
        query.Should().Contain("size=20");
        // Only one verified studentId may be forwarded.
        var studentIdOccurrenceCount = query.Split("studentId=").Length - 1;
        studentIdOccurrenceCount.Should().Be(1, "only one studentId must be forwarded");
    }

    [Fact]
    public async Task List_PreservesAllQueryParameters()
    {
        var student = MakeStudent("student-q");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var response = await client.GetAsync(
            $"/api/homework?studentId={student.Id}&subject=2&status=1&page=3&size=20");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);

        var req = _factory.HomeworkHandler.Requests[0];
        var query = req.RequestUri!.Query;
        query.Should().Contain($"studentId={student.Id}");
        query.Should().Contain("subject=2");
        query.Should().Contain("status=1");
        query.Should().Contain("page=3");
        query.Should().Contain("size=20");
        // Only one verified studentId may be forwarded.
        var sidCount = query.Split("studentId=").Length - 1;
        sidCount.Should().Be(1);
    }

    [Fact]
    public async Task List_PreservesOffsetDateBoundsWithVerifiedStudentAsync()
    {
        var student = MakeStudent("student-range");
        var client = CreateClient("account-1", new List<StudentInfo> { student });
        var from = "2026-10-04T00:00:00+08:00";
        var before = "2026-10-18T00:00:00+08:00";
        var response = await client.GetAsync($"/api/homework?studentId={student.Id}&subject=3&status=1&page=2&size=20" +
            $"&createdFrom={Uri.EscapeDataString(from)}&createdBefore={Uri.EscapeDataString(before)}");
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(_factory.HomeworkHandler.Requests.Single().RequestUri!.Query);
        query["studentId"].Should().ContainSingle().Which.Should().Be(student.Id);
        query["createdFrom"].ToString().Should().Be(from);
        query["createdBefore"].ToString().Should().Be(before);
        query["subject"].ToString().Should().Be("3");
    }

    [Fact]
    public async Task Detail_AllowedStudent_ForwardedWithVerifiedStudentId()
    {
        var student = MakeStudent("student-allowed-2");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var homeworkId = Guid.NewGuid();
        var response = await client.GetAsync($"/api/homework/{homeworkId}?studentId={student.Id}");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);

        var req = _factory.HomeworkHandler.Requests[0];
        req.Method.Should().Be(HttpMethod.Get);
        req.RequestUri!.ToString().Should().Contain($"/api/homework/{homeworkId}?");
        req.RequestUri.Query.Should().Contain($"studentId={student.Id}");
    }

    [Fact]
    public async Task Submit_AllowedStudent_ForwardedWithVerifiedStudentId()
    {
        var student = MakeStudent("student-allowed-3");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var body = JsonSerializer.Serialize(new { studentId = student.Id, partIds = new[] { "11111111111111111111111111111111" }, comments = "" });
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);

        _factory.HomeworkHandler.Requests.Should().HaveCount(2);
        var req = _factory.HomeworkHandler.Requests[^1];
        req.Method.Should().Be(HttpMethod.Post);
        req.RequestUri!.ToString().Should().Contain("/submit");
        req.Content!.Headers.ContentType!.ToString().Should().Contain("application/json");

        var forwardedBody = GetForwardedBody(_factory.HomeworkHandler);
        forwardedBody.Should().NotBeNull();
        using var doc = JsonDocument.Parse(forwardedBody!);
        var root = doc.RootElement;
        // The outbound body contains one canonical, verified studentId.
        root.GetProperty("studentId").GetString().Should().Be(student.Id);
        root.TryGetProperty("StudentId", out _).Should().BeFalse();
        root.GetProperty("imagePaths").EnumerateArray().Should().ContainSingle();
    }

    [Fact]
    public async Task Calendar_AllowedStudent_ForwardedWithVerifiedStudentId()
    {
        var student = MakeStudent("student-allowed-4");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var response = await client.GetAsync($"/api/student/homework/{Guid.NewGuid()}/calendar?studentId={student.Id}");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);

        var req = _factory.HomeworkHandler.Requests[0];
        req.Method.Should().Be(HttpMethod.Get);
        req.RequestUri!.Query.Should().Contain($"studentId={student.Id}");
    }

    [Fact]
    public async Task DailySubmit_AllowedStudent_ForwardedWithVerifiedStudentId()
    {
        var student = MakeStudent("student-allowed-5");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var body = JsonSerializer.Serialize(new
        {
            studentId = student.Id,
            subDate = "2026-07-01",
            partIds = new[] { "11111111111111111111111111111111" },
            timezoneOffsetMinutes = 480,
        });
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/student/homework/{Guid.NewGuid()}/daily-submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);

        _factory.HomeworkHandler.Requests.Should().HaveCount(2);
        _factory.HomeworkHandler.Requests[0].RequestUri!.Query.Should().Be($"?studentId={student.Id}");
        var req = _factory.HomeworkHandler.Requests[^1];
        req.Method.Should().Be(HttpMethod.Post);
        req.Content!.Headers.ContentType!.ToString().Should().Contain("application/json");

        var forwardedBody = GetForwardedBody(_factory.HomeworkHandler);
        forwardedBody.Should().NotBeNull();
        using var doc = JsonDocument.Parse(forwardedBody!);
        var root = doc.RootElement;
        root.GetProperty("studentId").GetString().Should().Be(student.Id);
        root.GetProperty("subDate").GetString().Should().Be("2026-07-01");
        root.TryGetProperty("StudentId", out _).Should().BeFalse();
    }

    // Multi-student account.

    [Fact]
    public async Task List_MultiStudentAccount_AnyAssociatedStudent_Success()
    {
        var s1 = MakeStudent("multi-s1");
        var s2 = MakeStudent("multi-s2");
        var client = CreateClient("account-multi", new List<StudentInfo> { s1, s2 });

        var response = await client.GetAsync($"/api/homework?studentId={s2.Id}&page=1&size=20");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var req = _factory.HomeworkHandler.Requests[0];
        req.RequestUri!.Query.Should().Contain($"studentId={s2.Id}");
    }

    // Unauthorized student access.

    [Fact]
    public async Task List_UnauthorizedStudent_Returns403()
    {
        var allowed = MakeStudent("student-ok");
        var client = CreateClient("account-1", new List<StudentInfo> { allowed });

        var response = await client.GetAsync($"/api/homework?studentId=student-not-allowed&page=1&size=20");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("HOMEWORK_FORBIDDEN");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Detail_UnauthorizedStudent_Returns403()
    {
        var client = CreateClient("account-1", new List<StudentInfo> { MakeStudent("student-ok") });

        var response = await client.GetAsync($"/api/homework/{Guid.NewGuid()}?studentId=intruder");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_UnauthorizedStudent_Returns403()
    {
        var client = CreateClient("account-1", new List<StudentInfo> { MakeStudent("student-ok") });

        var body = JsonSerializer.Serialize(new { studentId = "intruder", imagePaths = new[] { "img.jpg" } });
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Calendar_UnauthorizedStudent_Returns403()
    {
        var client = CreateClient("account-1", new List<StudentInfo> { MakeStudent("student-ok") });

        var response = await client.GetAsync($"/api/student/homework/{Guid.NewGuid()}/calendar?studentId=intruder");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task DailySubmit_UnauthorizedStudent_Returns403()
    {
        var client = CreateClient("account-1", new List<StudentInfo> { MakeStudent("student-ok") });

        var body = JsonSerializer.Serialize(new
        {
            studentId = "intruder",
            subDate = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            partIds = new[] { "11111111111111111111111111111111" },
            timezoneOffsetMinutes = 480,
        });
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/student/homework/{Guid.NewGuid()}/daily-submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    // Missing studentId must not grant default access.

    [Fact]
    public async Task List_MissingStudentId_Returns403()
    {
        var client = CreateClient("account-1", new List<StudentInfo> { MakeStudent("student-ok") });

        var response = await client.GetAsync("/api/homework?page=1&size=20");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task DailySubmit_MissingStudentId_Returns403()
    {
        var client = CreateClient("account-1", new List<StudentInfo> { MakeStudent("student-ok") });

        var body = JsonSerializer.Serialize(new
        {
            subDate = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            partIds = new[] { "11111111111111111111111111111111" },
            timezoneOffsetMinutes = 480,
        });
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/student/homework/{Guid.NewGuid()}/daily-submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    // JWT account ID propagation.

    [Fact]
    public async Task List_AccountId_FromJwt_PassedToStudentInfoFetcher()
    {
        var student = MakeStudent("acct-check");
        var client = CreateClient("account-specific-123", new List<StudentInfo> { student });

        await client.GetAsync($"/api/homework?studentId={student.Id}&page=1&size=20");

        // Assert the exact account ID received by the fetcher.
        _factory.FetcherCallCount.Should().BeGreaterThan(0, "fetcher must be invoked");
        _factory.FetcherRequestedAccountIds.Should().Contain("account-specific-123",
            "the exact account id from JWT claims must be passed to IStudentInfoFetcher");
    }

    // Student information failures fail closed.

    [Fact]
    public async Task List_StudentFetcherThrowsHttpRequestException_ReturnsForbidden_NoForwarding()
    {
        _factory.StudentFetcherException = new HttpRequestException("Service unavailable");
        try
        {
            var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            var token = GenerateJwtToken("account-throwing");
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync("/api/homework?studentId=any&page=1&size=20");

            response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
            var body = await response.Content.ReadAsStringAsync();
            body.Should().Contain("HOMEWORK_FORBIDDEN");
            _factory.HomeworkHandler.Requests.Should().BeEmpty();
        }
        finally
        {
            _factory.StudentFetcherException = null;
            _factory.AllowedStudents = null;
        }
    }

    [Fact]
    public async Task List_StudentFetcherThrowsTaskCanceledException_ReturnsForbidden_NoForwarding()
    {
        _factory.StudentFetcherException = new TaskCanceledException("Downstream timeout");
        try
        {
            var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            var token = GenerateJwtToken("account-timeout");
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync("/api/homework?studentId=any&page=1&size=20");

            response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
            (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_FORBIDDEN");
            _factory.HomeworkHandler.Requests.Should().BeEmpty();
        }
        finally
        {
            _factory.StudentFetcherException = null;
            _factory.AllowedStudents = null;
        }
    }

    // Duplicate case-variant regression tests.

    [Fact]
    public async Task Submit_ConflictingCaseDuplicateStudentId_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        // Conflicting studentId variants must be rejected before forwarding.
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["StudentId"] = "victim-student",
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
        };
        var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_NullAndNonNullCaseDuplicateStudentId_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = null,
            ["StudentId"] = "victim-student",
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
        };

        var response = await client.PostAsync(
            $"/api/homework/{Guid.NewGuid()}/submit",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_NullStudentId_Returns400_NoForwarding()
    {
        var client = CreateClient(
            "account-1",
            new List<StudentInfo> { MakeStudent("allowed-student") });
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = null,
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
        };

        var response = await client.PostAsync(
            $"/api/homework/{Guid.NewGuid()}/submit",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_DuplicateNullStudentId_Returns400_NoForwarding()
    {
        var client = CreateClient(
            "account-1",
            new List<StudentInfo> { MakeStudent("allowed-student") });
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = null,
            ["StudentId"] = null,
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
        };

        var response = await client.PostAsync(
            $"/api/homework/{Guid.NewGuid()}/submit",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_NullImagePaths_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["partIds"] = null,
        };

        var response = await client.PostAsync(
            $"/api/homework/{Guid.NewGuid()}/submit",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_StudentIdNumericType_Returns400()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        // A numeric studentId is invalid.
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = 12345,
            ["partIds"] = new System.Text.Json.Nodes.JsonArray("11111111111111111111111111111111"),
        };
        var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_MalformedJson_Returns400()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var content = new StringContent("{ not valid json", Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task DailySubmit_ConflictingCaseDuplicateStudentId_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student-2");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["StudentId"] = "victim-student-2",
            ["subDate"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
            ["timezoneOffsetMinutes"] = 480,
        };
        var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/student/homework/{Guid.NewGuid()}/daily-submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task DailySubmit_MalformedJson_Returns400()
    {
        var student = MakeStudent("allowed-student-3");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var content = new StringContent("not json at all", Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/student/homework/{Guid.NewGuid()}/daily-submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("2026/07/01")]
    [InlineData("07/01/2026")]
    [InlineData("2026-02-30")]
    public async Task DailySubmit_InvalidSubDate_ReturnsInvalidDate_NoForwarding(string subDate)
    {
        var student = MakeStudent("date-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["subDate"] = subDate,
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
            ["timezoneOffsetMinutes"] = 480,
        };

        var response = await client.PostAsync(
            $"/api/student/homework/{Guid.NewGuid()}/daily-submit",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_DATE");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task DailySubmit_NonStringSubDate_ReturnsInvalidRequest_NoForwarding()
    {
        var student = MakeStudent("date-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["subDate"] = 20260701,
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
            ["timezoneOffsetMinutes"] = 480,
        };

        var response = await client.PostAsync(
            $"/api/student/homework/{Guid.NewGuid()}/daily-submit",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task DailySubmit_NullSubDate_ReturnsInvalidRequest_NoForwarding()
    {
        var student = MakeStudent("date-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["subDate"] = null,
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
            ["timezoneOffsetMinutes"] = 480,
        };

        var response = await client.PostAsync(
            $"/api/student/homework/{Guid.NewGuid()}/daily-submit",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_EmptyBody_Returns400()
    {
        var student = MakeStudent("allowed-student-4");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var content = new StringContent("", Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    // Equivalent case variants are normalized.

    [Fact]
    public async Task Submit_CaseDuplicateStudentId_SameValue_ForwardedAsVerified()
    {
        var student = MakeStudent("same-value");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        // Equal studentId variants are not a conflict.
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["StudentId"] = student.Id,
            ["partIds"] = new System.Text.Json.Nodes.JsonArray("11111111111111111111111111111111"),
        };
        var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);

        var forwardedBody = GetForwardedBody(_factory.HomeworkHandler);
        forwardedBody.Should().NotBeNull();
        using var doc = JsonDocument.Parse(forwardedBody!);
        var root = doc.RootElement;
        // The outbound body contains one verified studentId.
        root.GetProperty("studentId").GetString().Should().Be(student.Id);
        root.TryGetProperty("StudentId", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Submit_CaseDuplicateImagePaths_SameValues_ForwardedOnce()
    {
        var student = MakeStudent("same-array");
        var client = CreateClient("account-1", new List<StudentInfo> { student });
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["partIds"] = new System.Text.Json.Nodes.JsonArray("11111111111111111111111111111111", "22222222222222222222222222222222"),
            ["PartIds"] = new System.Text.Json.Nodes.JsonArray("11111111111111111111111111111111", "22222222222222222222222222222222"),
        };

        var response = await client.PostAsync(
            $"/api/homework/{Guid.NewGuid()}/submit",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        using var document = JsonDocument.Parse(GetForwardedBody(_factory.HomeworkHandler)!);
        document.RootElement.GetProperty("imagePaths").EnumerateArray()
            .Select(element => element.GetString())
            .Should().ContainSingle("uploads/homework/final.jpg");
        document.RootElement.TryGetProperty("PartIds", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Submit_CaseDuplicateImagePaths_DifferentOrder_Returns400_NoForwarding()
    {
        var student = MakeStudent("array-conflict");
        var client = CreateClient("account-1", new List<StudentInfo> { student });
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["partIds"] = new System.Text.Json.Nodes.JsonArray("11111111111111111111111111111111", "22222222222222222222222222222222"),
            ["PartIds"] = new System.Text.Json.Nodes.JsonArray("22222222222222222222222222222222", "11111111111111111111111111111111"),
        };

        var response = await client.PostAsync(
            $"/api/homework/{Guid.NewGuid()}/submit",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    // Invalid JSON types return HOMEWORK_INVALID_REQUEST without forwarding.

    [Fact]
    public async Task Submit_TopLevelArray_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var content = new StringContent("[{\"studentId\":\"x\"}]", Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_TopLevelString_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var content = new StringContent("\"just a string\"", Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_TopLevelNumber_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var content = new StringContent("12345", Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_TopLevelNull_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        var content = new StringContent("null", Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_StudentIdArray_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        // An array studentId is invalid.
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = new System.Text.Json.Nodes.JsonArray("a", "b"),
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
        };
        var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_StudentIdObject_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        // An object studentId is invalid.
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = new System.Text.Json.Nodes.JsonObject { ["id"] = "x" },
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
        };
        var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_ImagePathsNonStringElement_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        // imagePaths must contain only strings.
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["partIds"] = new System.Text.Json.Nodes.JsonArray("11111111111111111111111111111111", 123),
        };
        var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("HOMEWORK_INVALID_REQUEST");
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task DailySubmit_SubjectNotInt_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        // timezoneOffsetMinutes must be an integer.
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["subDate"] = System.DateTime.UtcNow.ToString("yyyy-MM-dd"),
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
            ["timezoneOffsetMinutes"] = "not-a-number",
        };
        var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/student/homework/{Guid.NewGuid()}/daily-submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_CommentsNotString_Returns400_NoForwarding()
    {
        var student = MakeStudent("allowed-student");
        var client = CreateClient("account-1", new List<StudentInfo> { student });

        // comments must be a string.
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["studentId"] = student.Id,
            ["imagePaths"] = new System.Text.Json.Nodes.JsonArray("img.jpg"),
            ["comments"] = 123,
        };
        var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await client.PostAsync($"/api/homework/{Guid.NewGuid()}/submit", content);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        _factory.HomeworkHandler.Requests.Should().BeEmpty();
    }
}
