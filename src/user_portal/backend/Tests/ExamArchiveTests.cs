using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ruoyu.Study.MistakeBff.HttpClients;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class ExamArchiveTests
{
    [Fact]
    public async Task FamiliesCanOnlyReadPublishedRevisionsOfCurrentlyLinkedPapers()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        var exam = Guid.NewGuid();
        var root = $"/api/students/{student}/exams/{exam}";
        var path = root + "/report/";
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path + "published")).StatusCode);
        Assert.Empty(factory.Emenda.Invocations);
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        int? subject = 3;
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Get, $"exams/{exam}", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new EmendaCollectionResponse(JsonSerializer.SerializeToUtf8Bytes(new { data = new { id = exam, subject } }), "application/json"));
        var read = new ExamReportCall(student, exam, 3, null, ExamReportAction.Published, 2);
        factory.Emenda.Setup(c => c.ReportAsync(read, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaCollectionResponse("""{"data":{"publication":{"revision":2}}}"""u8.ToArray(), "application/json"));
        var report = await client.GetAsync(path + "published?revision=2&teacher=spoofed");
        report.EnsureSuccessStatusCode();
        Assert.True(report.Headers.CacheControl?.NoStore);
        Assert.Contains("publication", await report.Content.ReadAsStringAsync());
        var history = read with { Action = ExamReportAction.History, Revision = null };
        foreach (var code in new[] { "EMENDA_UNAVAILABLE", "EXAM_REPORT_UNSUPPORTED" })
        {
            factory.Emenda.Setup(c => c.ReportAsync(history, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new EmendaFailureException(503, code));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(path + "history")).StatusCode);
        }
        foreach (var action in new[] { "draft", "preview" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path + action)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(path + "publish", new { })).StatusCode);
        factory.Mistakes.Setup(c => c.GetMistakeItemListAsync(student.ToString(), 3, 0, MistakeReviewStatus.Confirmed,
            1, 20, It.IsAny<CancellationToken>(), exam)).ReturnsAsync(new MistakeItemPageResult { ExamId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(root + "/corrections")).StatusCode);
        var job = Guid.NewGuid();
        var file = root + "/exports/" + job + "/file";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(root + "/exports",
            new ExamExportRequest("draft", 1, Guid.NewGuid()))).StatusCode);
        factory.Emenda.Setup(c => c.ReportAsync(It.Is<ExamReportCall>(q => q.Teacher == null && q.Export != null &&
            q.Export.Job == job && q.Export.Binding != Guid.Empty), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => { factory.Students.Clear(); return new EmendaCollectionResponse("%PDF"u8.ToArray(), "application/pdf"); });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(file)).StatusCode);
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        subject = null;
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path + "published?revision=2")).StatusCode);
        factory.Students.Clear();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path + "history")).StatusCode);
        factory.Emenda.Verify(c => c.ReportAsync(It.IsAny<ExamReportCall>(), It.IsAny<CancellationToken>()), Times.Exactly(4));
    }

    [Fact]
    public async Task AnnotationsAreReadOnlyAndRequireStudentMapping()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        foreach (var suffix in new[] { "pages/1/annotation", "annotations/summary" })
        {
            var resource = $"exams/{Guid.NewGuid()}/{suffix}";
            var path = $"/api/students/{student}/{resource}";
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{Guid.NewGuid()}/{resource}")).StatusCode);
            Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PutAsJsonAsync(path, new { })).StatusCode);
            factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Get, resource, null, false, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new EmendaCollectionResponse("{}"u8.ToArray(), "application/json"));
            (await client.GetAsync(path)).EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task WorksheetArchiveSignsOnlyMappedRequestsAndCannotStartAnalysis()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        var id = Guid.NewGuid();
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        var relative = $"worksheets/{id:D}";
        var root = $"/api/students/{student}/";
        var manifest = new { pages = new[] { Guid.NewGuid(), Guid.NewGuid() } };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/students/{Guid.NewGuid()}/{relative}", manifest)).StatusCode);
        foreach (var resource in new[] { relative, $"exams/{id}" })
            Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PostAsync(root + resource + "/analysis", null)).StatusCode);
        Assert.Empty(factory.Emenda.Invocations);
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Put, relative, It.IsAny<HttpContent>(), false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaCollectionResponse("{}"u8.ToArray(), "application/json"));
        (await client.PutAsJsonAsync(root + relative, manifest)).EnsureSuccessStatusCode();
        Assert.Single(factory.Emenda.Invocations);
    }

    [Fact]
    public async Task PageCheckRequiresMappingAndSavePreservesConflict()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        var query = new { destination = "exam", hashes = new[] { new string('a', 64) } };
        const string check = "worksheet-pages/check";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/students/{Guid.NewGuid()}/{check}", query)).StatusCode);
        Assert.Empty(factory.Emenda.Invocations);
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Post, check, It.IsAny<HttpContent>(), false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaCollectionResponse("{}"u8.ToArray(), "application/json"));
        (await client.PostAsJsonAsync($"/api/students/{student}/{check}", query)).EnsureSuccessStatusCode();
        var resource = $"exams/{Guid.NewGuid()}";
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Put, resource, It.IsAny<HttpContent>(), false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaCollectionResponse("""{"errorCode":"DUPLICATE_PAGES"}"""u8.ToArray(), "application/json", 409));
        var conflict = await client.PutAsJsonAsync($"/api/students/{student}/{resource}", new { pages = new[] { Guid.NewGuid() } });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains("DUPLICATE_PAGES", await conflict.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DetailsEditRequiresStudentMappingAndForwardsMetadata()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        var id = Guid.NewGuid();
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        var details = new { title = "Quiz", score = 0 };
        var resource = $"exams/{id:D}/details";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/students/{Guid.NewGuid()}/{resource}", details)).StatusCode);
        Assert.Empty(factory.Emenda.Invocations);
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Put, resource, It.IsAny<HttpContent>(),
            false, It.IsAny<CancellationToken>())).Returns(async (Guid _, HttpMethod _, string _, HttpContent body, bool _, CancellationToken ct) =>
        {
            var fields = await body.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
            Assert.Equal("Quiz", fields.GetProperty("title").GetString());
            Assert.Equal(0, fields.GetProperty("score").GetInt32());
            return new EmendaCollectionResponse("{}"u8.ToArray(), "application/json");
        });
        (await client.PutAsJsonAsync($"/api/students/{student}/{resource}", details)).EnsureSuccessStatusCode();
        Assert.Single(factory.Emenda.Invocations);
    }

    [Theory]
    [InlineData(1024, 1024)]
    [InlineData(20000000, 15 * 1024 * 1024)]
    public async Task PagePolicyIsStudentAuthorizedAndCapsTheAdvertisedBodySize(int upstream, int expected)
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        const string path = "worksheet-pages/policy";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{Guid.NewGuid()}/{path}")).StatusCode);
        Assert.Empty(factory.Emenda.Invocations);
        var policy = new { maxUploadBytes = upstream, maxInputEdge = 16384, maxInputPixels = 48000000, targetEdge = 8192, targetPixels = 16000000 };
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { success = true, data = policy });
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Get, path, null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaCollectionResponse(bytes, "application/json"));
        var response = await client.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/students/{student}/{path}");
        Assert.Equal(expected, response.GetProperty("data").GetProperty("maxUploadBytes").GetInt32());
    }

    [Fact]
    public async Task DeniesForeignStudentAndForwardsOnePageToEmenda()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        using var bytes = new ByteArrayContent([1, 2, 3]);
        bytes.Headers.ContentType = new("image/png");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsync($"/api/students/{Guid.NewGuid()}/worksheet-pages", bytes)).StatusCode);
        Assert.Empty(factory.Emenda.Invocations);
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Put, "worksheet-pages", It.IsAny<HttpContent>(),
            false, It.IsAny<CancellationToken>())).Returns(async (Guid _, HttpMethod _, string _, HttpContent body, bool _, CancellationToken ct) =>
        {
            Assert.Equal("image/png", body.Headers.ContentType?.MediaType);
            Assert.Equal(new byte[] { 1, 2, 3 }, await body.ReadAsByteArrayAsync(ct));
            return new EmendaCollectionResponse("{}"u8.ToArray(), "application/json");
        });
        (await client.PutAsync($"/api/students/{student}/worksheet-pages", bytes)).EnsureSuccessStatusCode();
        Assert.Single(factory.Emenda.Invocations);
        Assert.Empty(factory.Originals.Calls);
    }
}
