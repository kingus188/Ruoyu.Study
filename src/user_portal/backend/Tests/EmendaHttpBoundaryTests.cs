using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

public sealed class EmendaHttpBoundaryTests
{
    private const string Student = "student-Alpha_1";

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task QuestionResponsesExposeOneOrderedImageList(bool hasPrimary, bool hasCrops)
    {
        var itemId = Guid.NewGuid();
        var first = new EmendaRegion(Guid.NewGuid(), 0, 0, 1, 1);
        var second = first with { SourceId = Guid.NewGuid() };
        var question = new EmendaQuestion(Guid.NewGuid(), "12", 2, "Question", null, "", "", "unknown", "", [first, second]);
        string ItemImage(int index) => $"/api/mistake/{itemId}/images/{index}?studentId={Student}";
        EmendaDisplayLinks Links(int index) => new(ItemImage(index) + "&size=small", ItemImage(index) + "&size=thumbnail",
            ItemImage(index) + "&size=small", ItemImage(index) + "&size=medium", ItemImage(index));
        var view = new EmendaQuestionView(question, itemId, false, hasCrops ?
            [new("first", 100, 25, first.SourceId, first, 30, "hash") { Links = Links(0) },
             new("second", 80, 35, second.SourceId, second, 40, "hash") { Links = Links(1) }] : [])
        {
            PrimaryImage = hasPrimary ? new("composed", 120, 60, 70, "hash", Links(0)) : null
        };
        var job = new EmendaJob(Guid.NewGuid(), Student, 7, "Succeeded", 1, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, [], [view]);
        var upstream = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        upstream.Setup(c => c.GetJobAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        upstream.Setup(c => c.WithResultSummaryAsync(job, It.IsAny<CancellationToken>(), null)).ReturnsAsync(job);
        upstream.Setup(c => c.ListJobsAsync(Student, 1, It.IsAny<CancellationToken>())).ReturnsAsync([job]);
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = Student }] };
        using var factory = Configure(fixture, upstream, new EmendaServiceOptions { Enabled = true });
        using var client = factory.CreateClient();
        SignIn(client);
        var detail = await client.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/emenda/extractions/{job.Id}?studentId={Student}");
        var list = await client.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/emenda/extractions?studentId={Student}");
        foreach (var result in new[] { detail.GetProperty("data"), list.GetProperty("data")[0] })
        {
            var entry = result.GetProperty("questions")[0];
            Assert.False(entry.TryGetProperty("primaryImage", out _));
            var images = entry.GetProperty("images").EnumerateArray().ToArray();
            int[] expectedWidths = hasPrimary ? [120] : hasCrops ? [100, 80] : [];
            Assert.Equal(expectedWidths, images.Select(image => image.GetProperty("width").GetInt32()));
            Assert.Equal(Enumerable.Range(0, expectedWidths.Length).Select(ItemImage),
                images.Select(image => image.GetProperty("links").GetProperty("originalUrl").GetString()));
        }
    }

    [Fact]
    public async Task AnonymousOptionsAndBusinessRequestsAreUnauthorizedAndUncacheable()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        foreach (var path in new[] { "/api/emenda/options", "/api/emenda/extractions?studentId=" + Student })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("  Check page two  ")]
    public async Task WholeWorksheetForwardsOnlyTheCurrentOptionalHint(string? hint)
    {
        var jobId = Guid.NewGuid();
        var key = Guid.NewGuid();
        var job = new EmendaJob(jobId, Student, 7, "Succeeded", 1, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
            [new(Guid.NewGuid(), "original.png", "image/png", 3, "hash", 10, 10, 1)], []);
        var upstream = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        upstream.Setup(c => c.GetJobAsync(jobId, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        upstream.Setup(c => c.ReanalyzeAsync(job, 1, key, hint == null ? "" : hint.Trim(),
            It.Is<int[]>(s => s.Length == 9), It.IsAny<CancellationToken>())).ReturnsAsync("Queued");
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = Student }] };
        using var factory = Configure(fixture, upstream, new EmendaServiceOptions { Enabled = true, TaskReanalysisEnabled = true });
        using var client = factory.CreateClient();
        SignIn(client);
        var body = new Dictionary<string, object> { ["expectedVersion"] = 1, ["requestKey"] = key };
        if (hint is not null) body.Add("instruction", hint);
        using var response = await client.PostAsJsonAsync($"/api/emenda/extractions/{jobId}/reanalyze?studentId={Student}", body);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        upstream.VerifyAll();
    }

    [Fact]
    public async Task HistoricalExtractionRouteIsAbsent()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        SignIn(client);
        using var response = await client.GetAsync($"/api/emenda/extractions/{Guid.NewGuid()}/versions/1?studentId={Student}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OrderedPageManifestCreatesOneWaitingJobOnlyForMappedStudent()
    {
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = Student }] };
        var pages = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var admitted = new EmendaJob(Guid.NewGuid(), Student, 0, "AwaitingStart", 0, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, [], []);
        var upstream = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        upstream.Setup(c => c.SubmitPagesAsync(Student, pages, It.IsAny<CancellationToken>())).ReturnsAsync(admitted);
        using var factory = Configure(fixture, upstream, signing.Options);
        using var client = factory.CreateClient();
        SignIn(client);
        using var denied = await client.PostAsJsonAsync("/api/emenda/extractions?studentId=foreign", new { pages });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var accepted = await client.PostAsJsonAsync($"/api/emenda/extractions?studentId={Student}", new { pages });
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        upstream.Verify(c => c.SubmitPagesAsync(Student, pages, It.IsAny<CancellationToken>()), Times.Once);
        upstream.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(2, 7)]
    [InlineData(2, 0)]
    [InlineData(2, 99)]
    [InlineData(30, 7)]
    [InlineData(31, 7)]
    public async Task MultipartUploadUsesMappedStudentWithoutGradeAndPreservesAdmission(int count, int grade)
    {
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = Student, Grade = grade }] };
        var upstream = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        var jobId = Guid.NewGuid();
        var admitted = new EmendaJob(jobId, Student, 7, "Queued", 0, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, [], []);
        upstream.Setup(client => client.UploadAsync(Student, It.IsAny<IReadOnlyList<Microsoft.AspNetCore.Http.IFormFile>>(), It.IsAny<CancellationToken>())).ReturnsAsync(admitted);
        using var factory = Configure(fixture, upstream, signing.Options);
        using var client = factory.CreateClient();
        SignIn(client);
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(Student), "studentId");
        var names = Enumerable.Range(1, count).Select(i => $"page-{i}.png").ToArray();
        foreach (var name in names)
        {
            var image = new ByteArrayContent([1, 2, 3]); image.Headers.ContentType = new("image/png"); form.Add(image, "images", name);
        }
        using var response = await client.PostAsync("/api/emenda/extractions", form);
        if (count > 30)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            upstream.VerifyNoOtherCalls();
            return;
        }
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(new[] { "student-account" }, fixture.FetcherRequestedAccountIds);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.False(body.GetProperty("data").TryGetProperty("versions", out _));
        Assert.False(body.GetProperty("data").TryGetProperty("attempt", out _));
        Assert.Equal(jobId, body.GetProperty("data").GetProperty("id").GetGuid());
        Assert.Equal("Queued", body.GetProperty("data").GetProperty("status").GetString());
        upstream.Verify(c => c.UploadAsync(Student, It.Is<IReadOnlyList<Microsoft.AspNetCore.Http.IFormFile>>(files => files.Select(f => f.FileName).SequenceEqual(names)), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static WebApplicationFactory<Program> Configure(CustomWebApplicationFactory fixture, Mock<IEmendaHttpClient> upstream, EmendaServiceOptions options) =>
        fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<EmendaServiceOptions>(); services.AddSingleton(options);
            services.RemoveAll<IEmendaHttpClient>(); services.AddSingleton(upstream.Object);
        }));

    private static void SignIn(HttpClient client) => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", "student-account")])));

    private static MultipartFormDataContent Form(string? student = Student)
    {
        var form = new MultipartFormDataContent();
        if (student != null) form.Add(new StringContent(student), "studentId");
        var image = new ByteArrayContent([1, 2, 3]);
        image.Headers.ContentType = new("image/png");
        form.Add(image, "images", "page.png");
        return form;
    }

    [Theory]
    [InlineData("sourceKey")]
    [InlineData("grade")]
    [InlineData("assertion")]
    [InlineData("studentId")]
    [InlineData("extra")]
    [InlineData("X-Emenda-Student-Assertion")]
    public async Task MultipartUploadRejectsExtraFieldsDuplicateSelectionAndClientAssertion(string field)
    {
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = Student }] };
        var upstream = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        using var factory = Configure(fixture, upstream, signing.Options);
        using var client = factory.CreateClient();
        SignIn(client);
        using var form = Form();
        if (field == "X-Emenda-Student-Assertion") client.DefaultRequestHeaders.Add(field, "client-assertion");
        else form.Add(new StringContent("client-supplied"), field);
        using var response = await client.PostAsync("/api/emenda/extractions", form);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        upstream.VerifyNoOtherCalls();
        Assert.Equal(0, fixture.FetcherCallCount);
    }

    [Theory]
    [InlineData("foreign-student")]
    [InlineData(null)]
    public async Task MultipartUploadRequiresCurrentAccountMappingBeforeUpstream(string? student)
    {
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = Student }] };
        var upstream = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        using var factory = Configure(fixture, upstream, signing.Options);
        using var client = factory.CreateClient();
        SignIn(client);
        using var form = Form(student);
        using var response = await client.PostAsync("/api/emenda/extractions", form);
        Assert.Equal(student == null ? HttpStatusCode.BadRequest : HttpStatusCode.Forbidden, response.StatusCode);
        upstream.VerifyNoOtherCalls();
        if (student != null) Assert.Equal(new[] { "student-account" }, fixture.FetcherRequestedAccountIds);
    }

    [Fact]
    public async Task MissingSigningConfigurationAdvertisesReadOnlyAndRejectsUploadExplicitly()
    {
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = Student }] };
        var upstream = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        using var factory = Configure(fixture, upstream, new EmendaServiceOptions { Enabled = true });
        using var client = factory.CreateClient();
        SignIn(client);
        var options = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/emenda/options");
        Assert.True(options.GetProperty("data").GetProperty("enabled").GetBoolean());
        Assert.False(options.GetProperty("data").GetProperty("canUpload").GetBoolean());
        Assert.True(options.GetProperty("data").GetProperty("canReview").GetBoolean());
        using var form = Form();
        using var response = await client.PostAsync("/api/emenda/extractions", form);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("EMENDA_UNAVAILABLE", body.GetProperty("errorCode").GetString());
        upstream.VerifyNoOtherCalls();
    }
}
