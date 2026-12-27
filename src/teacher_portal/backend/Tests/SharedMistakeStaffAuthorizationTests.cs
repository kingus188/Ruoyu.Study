using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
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
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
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
    private const string Exams = "/api/students/20000000-0000-0000-0000-000000000002/exams";
    private const string ItemId = "10000000-0000-0000-0000-000000000001";

    private static readonly (string Method, string Path)[] GatedEndpoints =
    {
        ("GET", "/api/students/20000000-0000-0000-0000-000000000002/analysis-reports?subject=2"),
        ("GET", Exams),
        ("GET", $"{Exams}/{ItemId}"),
        ("GET", $"{Exams}/{ItemId}/pages/1"),
        ("PUT", $"{Exams}/{ItemId}/score"),
        ("GET", $"{Exams}/{ItemId}/pages/1/annotation"),
        ("PUT", $"{Exams}/{ItemId}/pages/1/annotation"),
        ("GET", $"{Exams}/{ItemId}/annotations/summary"),
        ("GET", $"{Exams}/{ItemId}/corrections"),
        ("GET", $"{Exams}/{ItemId}/report/published"),
        ("GET", $"{Exams}/{ItemId}/report/history"),
        ("GET", $"{Exams}/{ItemId}/report/draft"),
        ("PUT", $"{Exams}/{ItemId}/report/draft"),
        ("GET", $"{Exams}/{ItemId}/report/preview"),
        ("POST", $"{Exams}/{ItemId}/report/publish"),
        // MistakeReviewBff.Shared MistakeReviewController
        ("GET", "/api/mistake/list?studentId=student-1"),
        ("GET", $"/api/mistake/{ItemId}"),
        ("GET", $"/api/mistake/{ItemId}/images/0?studentId=student-1"),
        ("POST", $"/api/mistake/{ItemId}/images/0/print-figures?studentId=student-1&size=medium"),
        // MistakeUploadBff.Shared UploadRecordController
        ("GET", "/api/pending/list?studentId=student-1"),
        ("POST", "/api/pending/batch-status"),
        ("GET", "/api/upload-record/record-1?studentId=student-1"),
        ("DELETE", "/api/upload-record/record-1/image/0?studentId=student-1"),
        ("DELETE", "/api/upload-record/record-1?studentId=student-1"),
        // MistakeUploadBff.Shared ImageUploadController (all but anonymous GET /api/image)
        ("POST", "/api/image/upload-part"),
        ("POST", "/api/image/check-images"),
    };

    [Theory]
    [InlineData("/api/image/upload")]
    [InlineData("/api/upload-record/record-1/append-images")]
    [InlineData("/api/upload-record/record-1/resubmit?studentId=student-1")]
    public async Task StaffCannotUseRetiredUploadWriters(string path)
    {
        using var factory = new StaffFactory();
        using var client = factory.CreateClient(Token("teacher-1", "teacher"));
        using var response = await client.SendAsync(Request("POST", path));
        Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        factory.AssertNoDownstreamCalls(path);
    }

    [Theory]
    [InlineData("/api/mistake/review-item")]
    [InlineData("/api/mistake/add-item")]
    [InlineData("/api/mistake/10000000-0000-0000-0000-000000000001/return?studentId=student-1")]
    [InlineData("/api/mistake/10000000-0000-0000-0000-000000000001/reanalyze?studentId=student-1")]
    public async Task StaffCannotUseRetiredReviewWriters(string path)
    {
        using var factory = new StaffFactory();
        using var client = factory.CreateClient(Token("teacher-1", "teacher"));
        using var response = await client.SendAsync(Request("POST", path));
        Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        factory.AssertNoDownstreamCalls(path);
    }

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
        (await teachers.RemoveTeacherByUserIdAsync("removed-teacher", default)).Should().BeTrue();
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
        factory.Student.Setup(c => c.GetStudentsByIdentityAccountIdStrictAsync("teacher-1", It.IsAny<CancellationToken>())).ReturnsAsync(new StudentsByAccountResult());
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

        using var response = await client.GetAsync("/api/mistake/list?studentId=sample");

        await AssertStaffForbiddenAsync(response);
        factory.AssertNoDownstreamCalls();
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

    [Fact]
    public async Task ExamReadsRequireCurrentStudentAndSubjectAndOnlyExposePaperFieldsAsync()
    {
        using var factory = new StaffFactory();
        factory.Services.GetRequiredService<TeacherDbService>().AddTeacherByUserId("teacher-1", [2, 3]);
        using var client = factory.CreateClient(Token("teacher-1", "teacher"));
        var student = Guid.Parse(Exams.Split('/')[3]);
        var mapping = new StudentsByAccountResult();
        factory.Student.Setup(c => c.GetStudentsByIdentityAccountIdStrictAsync("teacher-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(mapping);
        var reports = $"/api/students/{student}/analysis-reports";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(reports + "?subject=2")).StatusCode);
        var detail = $"{Exams}/{ItemId}";
        var page = $"{detail}/pages/1?size=thumbnail";
        foreach (var path in new[] { Exams, detail, page })
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
        mapping.Students.Add(new() { Id = student.ToString() });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Exams + "?subject=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(reports + "?subject=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(reports)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{reports}/{ItemId}/revisions/1/files/{ItemId}?subject=1")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(reports + "?subject=2")).StatusCode);
        Assert.Empty(factory.Emenda.Invocations);

        object Paper(int? subject) => new { id = ItemId, subject, pageCount = 2, analysisJob = "private-job" };
        static EmendaCollectionResponse Json(object data) =>
            new(JsonSerializer.SerializeToUtf8Bytes(new { success = true, data }), "application/json");
        int? current = 3;
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Get, "exams?page=2&subject=3", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Json(new { items = new[] { Paper(3), Paper(1), Paper(null) }, subjects = new[] { 1, 2, 3 }, hasMore = true }));
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Get, $"exams/{ItemId}", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => Json(Paper(current)));
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Get, $"exams/{ItemId}/pages/1?size=thumbnail", null, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaCollectionResponse([1, 2], "image/jpeg"));
        var list = await client.GetStringAsync(Exams + "?page=2&subject=3");
        using var json = JsonDocument.Parse(list);
        var result = json.RootElement.GetProperty("data");
        Assert.Single(result.GetProperty("items").EnumerateArray());
        Assert.Equal("[2,3]", result.GetProperty("subjects").GetRawText());
        Assert.True(result.GetProperty("hasMore").GetBoolean());
        Assert.DoesNotContain("private-job", list);
        Assert.DoesNotContain("private-job", await client.GetStringAsync(detail));
        using var image = await client.GetAsync(page);
        Assert.True(image.Headers.CacheControl?.NoStore);
        Assert.Equal(new byte[] { 1, 2 }, await image.Content.ReadAsByteArrayAsync());
        foreach (var subject in new int?[] { null, 1 })
        {
            current = subject;
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(detail)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(page)).StatusCode);
        }
        factory.Emenda.Verify(c => c.CollectionAsync(student, HttpMethod.Get, It.IsAny<string>(), null, true, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PutAsync(detail, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(detail + "/analysis", null)).StatusCode);
    }

    [Fact]
    public async Task AnnotationWritesRequireCurrentScopeAndUseAuthenticatedTeacherAsync()
    {
        using var factory = new StaffFactory();
        var actor = Guid.NewGuid().ToString();
        factory.Services.GetRequiredService<TeacherDbService>().AddTeacherByUserId(actor, [2]);
        using var client = factory.CreateClient(Token(actor, "teacher"));
        var student = Guid.Parse(Exams.Split('/')[3]);
        var mapping = new StudentsByAccountResult();
        factory.Student.Setup(c => c.GetStudentsByIdentityAccountIdStrictAsync(actor, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mapping);
        var path = $"{Exams}/{ItemId}/pages/1/annotation";
        var edit = new { teacherId = Guid.NewGuid(), subject = 1, document = new { version = 1, marks = new object[0] } };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(path, edit)).StatusCode);
        mapping.Students.Add(new() { Id = student.ToString() });
        int? subject = 2;
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Get, $"exams/{ItemId}", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new EmendaCollectionResponse(JsonSerializer.SerializeToUtf8Bytes(new
                { success = true, data = new { id = ItemId, subject, pageCount = 1 } }), "application/json"));
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Put, $"exams/{ItemId}/pages/1/annotation",
            It.IsAny<HttpContent>(), false, It.IsAny<CancellationToken>()))
            .Returns(async (Guid _, HttpMethod _, string _, HttpContent content, bool _, CancellationToken ct) =>
            {
                var body = await content.ReadFromJsonAsync<JsonElement>(ct);
                Assert.Equal(actor, body.GetProperty("teacherId").GetString());
                Assert.Equal(2, body.GetProperty("subject").GetInt32());
                return new EmendaCollectionResponse("{}"u8.ToArray(), "application/json");
            });
        (await client.PutAsJsonAsync(path, edit)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(path.Replace("pages/1", "pages/2"), edit)).StatusCode);
        foreach (var changed in new int?[] { 1, null })
        {
            subject = changed;
            Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(path, edit)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        }
    }

    [Fact]
    public async Task ScoreWriteForwardsOnlyScoresWithCurrentSubjectAndMatchingTokenAsync()
    {
        using var factory = new StaffFactory();
        var actor = Guid.NewGuid().ToString();
        factory.Services.GetRequiredService<TeacherDbService>().AddTeacherByUserId(actor, [2]);
        using var client = factory.CreateClient(Token(actor, "teacher"));
        var student = Guid.Parse(Exams.Split('/')[3]);
        var mapping = new StudentsByAccountResult();
        factory.Student.Setup(c => c.GetStudentsByIdentityAccountIdStrictAsync(actor, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mapping);
        var path = $"{Exams}/{ItemId}/score";
        var scoreToken = Guid.NewGuid();
        var edit = new { scoreToken, scoreA = 50.5, scoreB = 0, subject = 1, title = "ignore" };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(path, edit)).StatusCode);
        mapping.Students.Add(new() { Id = student.ToString() });
        int? subject = 2;
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Get, $"exams/{ItemId}", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new EmendaCollectionResponse(JsonSerializer.SerializeToUtf8Bytes(new
                { success = true, data = new { id = ItemId, subject, pageCount = 1, scoreToken } }), "application/json"));
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Put, $"exams/{ItemId}/score?subject=2",
            It.IsAny<HttpContent>(), false, It.IsAny<CancellationToken>()))
            .Returns(async (Guid _, HttpMethod _, string _, HttpContent content, bool _, CancellationToken ct) =>
            {
                var body = await content.ReadFromJsonAsync<JsonElement>(ct);
                Assert.False(body.TryGetProperty("title", out _));
                Assert.False(body.TryGetProperty("subject", out _));
                Assert.Equal(50.5m, body.GetProperty("scoreA").GetDecimal());
                Assert.Equal(0, body.GetProperty("scoreB").GetInt32());
                Assert.Equal(scoreToken, body.GetProperty("scoreToken").GetGuid());
                return new EmendaCollectionResponse("{}"u8.ToArray(), "application/json");
            });
        (await client.PutAsJsonAsync(path, edit)).EnsureSuccessStatusCode();
        scoreToken = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, edit)).StatusCode);
        subject = 1;
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(path, edit)).StatusCode);
    }

    [Fact]
    public async Task ReportUsesCurrentTeacherMappingSubjectAndDraftVersion()
    {
        using var factory = new StaffFactory();
        var teacher = Guid.NewGuid();
        var actor = teacher.ToString();
        factory.Services.GetRequiredService<TeacherDbService>().AddTeacherByUserId(actor, [2]);
        using var client = factory.CreateClient(Token(actor, "teacher"));
        var student = Guid.Parse(Exams.Split('/')[3]);
        var mapping = new StudentsByAccountResult();
        factory.Student.Setup(c => c.GetStudentsByIdentityAccountIdStrictAsync(actor, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mapping);
        var path = $"{Exams}/{ItemId}/report/";
        var edit = new ExamDraftEdit(1, Guid.NewGuid(), 1, "Text", "Reason");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(path + "draft", edit)).StatusCode);
        Assert.Empty(factory.Emenda.Invocations);
        mapping.Students.Add(new() { Id = student.ToString() });
        int? current = 2;
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Get, $"exams/{ItemId}", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new EmendaCollectionResponse(JsonSerializer.SerializeToUtf8Bytes(new { data = new { id = ItemId, subject = current } }), "application/json"));
        var save = new ExamReportCall(student, Guid.Parse(ItemId), 2, teacher, ExamReportAction.Save, Edit: edit);
        factory.Emenda.Setup(c => c.ReportAsync(save, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaCollectionResponse("""{"currentRevision":4}"""u8.ToArray(), "application/json", 409));
        var conflict = await client.PutAsJsonAsync(path + "draft", edit);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains("currentRevision", await conflict.Content.ReadAsStringAsync());
        var preview = save with { Action = ExamReportAction.Preview, Edit = null };
        factory.Emenda.Setup(c => c.ReportAsync(preview, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new EmendaFailureException(503, "EXAM_REPORT_UNSUPPORTED"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(path + "preview")).StatusCode);
        var publish = new ExamPublish(4, null, new string('f', 64), Guid.NewGuid());
        var publication = save with { Action = ExamReportAction.Publish, Edit = null, Publication = publish };
        factory.Emenda.Setup(c => c.ReportAsync(publication,
            It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaCollectionResponse("{}"u8.ToArray(), "application/json"));
        (await client.PostAsJsonAsync(path + "publish", publish)).EnsureSuccessStatusCode();
        var job = Guid.NewGuid();
        factory.Emenda.Setup(c => c.ReportAsync(It.Is<ExamReportCall>(q => q.Teacher == teacher && q.Export != null &&
            q.Export.Job == job && q.Export.Binding != Guid.Empty), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => { current = 3; return new EmendaCollectionResponse("%PDF"u8.ToArray(), "application/pdf"); });
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Exams}/{ItemId}/exports/{job}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(path + "publish", publish)).StatusCode);
        current = null;
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path + "published")).StatusCode);
        mapping.Students.Clear();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path + "history")).StatusCode);
        factory.Emenda.Verify(c => c.ReportAsync(It.IsAny<ExamReportCall>(), It.IsAny<CancellationToken>()), Times.Exactly(4));
    }

    [Fact]
    public async Task ExamCorrectionsUseExactFilterForEachPageAndOmitPrivateFields()
    {
        using var factory = new StaffFactory();
        var actor = Guid.NewGuid().ToString();
        factory.Services.GetRequiredService<TeacherDbService>().AddTeacherByUserId(actor, [2]);
        using var client = factory.CreateClient(Token(actor, "teacher"));
        var student = Guid.Parse(Exams.Split('/')[3]);
        var mapping = new StudentsByAccountResult();
        mapping.Students.Add(new() { Id = student.ToString() });
        factory.Student.Setup(c => c.GetStudentsByIdentityAccountIdStrictAsync(actor, It.IsAny<CancellationToken>()))
            .ReturnsAsync(mapping);
        var first = Guid.Parse(ItemId);
        var second = Guid.NewGuid();
        foreach (var exam in new[] { first, second })
        {
            factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Get, $"exams/{exam}", null, false, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new EmendaCollectionResponse(JsonSerializer.SerializeToUtf8Bytes(new { data = new { id = exam, subject = 2 } }), "application/json"));
            var result = new MistakeItemPageResult
            {
                ExamId = exam, PageMeta = new() { Page = 2, Size = 20, TotalCount = 21, TotalPages = 2 },
                Items = [new() { StudentId = student.ToString(), Subject = 2, ReviewStatus = MistakeReviewStatus.Confirmed,
                    Id = Guid.NewGuid().ToString(), SourceUploadId = "private-job", Content = new()
                    { Statement = exam == first ? "first paper" : "second paper", Evidence = "private-evidence" } }]
            };
            factory.Mistake.Setup(c => c.GetMistakeItemListAsync(student.ToString(), 2, 0, MistakeReviewStatus.Confirmed, 2, 20,
                It.IsAny<CancellationToken>(), exam)).ReturnsAsync(result);
            var path = $"{Exams}/{exam}/corrections?page=2";
            var body = await client.GetStringAsync(path);
            Assert.Contains(exam == first ? "first paper" : "second paper", body);
            Assert.DoesNotContain("private-", body);
            Assert.Contains("\"hasMore\":false", body);
            result.Items[0].ReviewStatus = MistakeReviewStatus.PendingReview;
            Assert.Equal(HttpStatusCode.BadGateway, (await client.GetAsync(path)).StatusCode);
            result.ExamId = exam == first ? second : null;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(path)).StatusCode);
        }
    }

    private static HttpRequestMessage Request(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT")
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

        public Mock<IEmendaHttpClient> Emenda { get; } = new();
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
            Emenda.Invocations.Should().BeEmpty(because);
            Mistake.Invocations.Should().BeEmpty(because);
            Student.Invocations.Should().BeEmpty(because);
        }

        public void ClearInvocations()
        {
            Emenda.Invocations.Clear();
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
                services.AddSingleton(Emenda.Object);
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
