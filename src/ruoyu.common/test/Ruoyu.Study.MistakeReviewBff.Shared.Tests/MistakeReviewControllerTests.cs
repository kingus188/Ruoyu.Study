using FluentAssertions;
using Moq;
using ImageMagick;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.PortalBoundary.Tests;
using Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure;
using Ruoyu.Study.MistakeBff.HttpClients;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ruoyu.Study.MistakeReviewBff.Shared.Tests;

public class MistakeReviewControllerTests : TestBase
{
    public MistakeReviewControllerTests(CustomWebApplicationFactory factory) : base(factory) { }

    private void ResetMistakeMock()
    {
        Factory.MockMistakeClient.Reset();
        Factory.MockSubjectResolver.Reset();
        Factory.MockSubjectResolver
            .Setup(r => r.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestSubjectResolver.DefaultSubjects);
    }

    // ========== GET /api/mistake/list ==========

    [Theory]
    [InlineData("", 0)]
    [InlineData("&grade=8", 8)]
    public async Task MistakeList_WithStudentId_PassesGradeBeforePagination(string gradeQuery, int expectedGrade)
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 11 },
        };
        grpcResponse.Items.Add(new MistakeItemDto
        {
            Id = "item-1",
            StudentId = "student-1",
            Subject = 2,
            Grade = 8,
            SourceUploadId = "upload-1",
            ReviewStatus = MistakeReviewStatus.Confirmed,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                "student-1", 2, expectedGrade, MistakeReviewStatus.Confirmed, 2, 10,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(grpcResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&subject=2&page=2&pageSize=10" + gradeQuery);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
        body.Should().Contain("\"success\":true");
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("13")]
    [InlineData("invalid")]
    public async Task MistakeList_InvalidGrade_RejectsBeforeQuery(string grade)
    {
        SetupAuthenticatedClient();
        ResetMistakeMock();
        using var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&grade=" + grade);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task MistakeList_WithoutStudentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        // Act
        var response = await Client.GetAsync("/api/mistake/list");

        // Assert — controller returns Ok with Success=false
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":false");
        body.Should().Contain("缺少学生ID");
    }

    // ========== GET /api/mistake/{id} ==========

    [Fact]
    public async Task GetMistake_ReturnsDetail()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakeItemDto
            {
                Id = "item-1",
                StudentId = "student-1",
                Subject = 1,
                Grade = 1,
                SourceUploadId = "upload-1",
                ReviewStatus = MistakeReviewStatus.Confirmed,
                RootCause = "test cause",
                Content = new() { Statement = "question", StudentAnswer = "attempt", ReferenceAnswer = "answer",
                    Explanation = "solution", Evidence = "judgment", KnowledgePoints = ["algebra"] },
                CreatedAt = "2024-01-01",
            });

        // Act
        var response = await Client.GetAsync("/api/mistake/item-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        var data = System.Text.Json.JsonDocument.Parse(body).RootElement.GetProperty("data");
        data.GetProperty("questionText").GetString().Should().Be("question");
        data.GetProperty("studentAnswer").GetString().Should().Be("attempt");
        data.GetProperty("referenceAnswer").GetString().Should().Be("answer");
        data.GetProperty("evidence").GetString().Should().Be("judgment");
        data.GetProperty("explanation").GetString().Should().Be("solution");
        data.GetProperty("knowledgePoints")[0].GetString().Should().Be("algebra");
        body.Should().Contain("\"success\":true");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("locator_uncertain")]
    [InlineData("review_uncertain")]
    [InlineData("review_clipped_content")]
    [InlineData("review_evidence_outside_crop")]
    public async Task PrintFiguresKeepTextOnlyAndUncertainOutcomesPrivateAsync(string? reason)
    {
        using var factory = new CustomWebApplicationFactory();
        const string item = "22222222-2222-4222-8222-222222222222";
        const string student = "11111111-1111-4111-8111-111111111111";
        const string path = "mistakes/extractions/job/versions/key/crop.png";
        factory.MockMistakeClient.Setup(m => m.GetMistakeItemAsync(item, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakeItemDto
            {
                Id = item, StudentId = student, Subject = 2, SourceKind = MistakeSourceKind.Extraction,
                ReviewStatus = MistakeReviewStatus.Confirmed, Content = new() { Statement = "statement-canary" },
                SourceRegions = [new() { SourceImagePath = path }],
            });
        factory.MockStudentClient.Setup(s => s.GetStudentsByIdentityAccountIdStrictAsync("test-user-id", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StudentsByAccountResult { Students = [new() { Id = student }] });
        using var source = new MagickImage(MagickColors.Green, 8, 8);
        var png = source.ToByteArray(MagickFormat.Png);
        var emenda = new Mock<Ruoyu.Study.MistakeBff.HttpClients.Emenda.IEmendaHttpClient>(MockBehavior.Strict);
        emenda.Setup(e => e.ReadMistakeImageAsync(Guid.Parse(item), 0, "medium", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaImage(png, "image/png"));
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["WorksheetPrint:BaseUrl"] = "https://provider.invalid/v1",
            ["WorksheetPrint:ApiKey"] = "key-canary",
            ["WorksheetPrint:VisionModel"] = "locator-model",
        }).Build();
        using var handler = new PrintProviderHandler(reason);
        using var http = new HttpClient(handler);
        var logs = new BoundaryLogCapture();
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<Ruoyu.Study.MistakeBff.HttpClients.Emenda.IEmendaHttpClient>();
            services.AddSingleton(emenda.Object);
            services.AddSingleton(new WorksheetPrintImageClient(http, settings));
            services.AddLogging(logging => logging.AddProvider(logs));
        }));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", GenerateJwtToken());
        using var response = await client.PostAsync($"/api/mistake/{item}/images/0/print-figures?studentId={student}&size=medium", null);
        Assert.Equal(reason is null ? HttpStatusCode.NoContent : HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var body = await response.Content.ReadAsStringAsync();
        if (reason is null) Assert.Empty(body);
        else
        {
            Assert.DoesNotContain("figures", body);
            Assert.DoesNotContain(reason, body);
            var warning = Assert.Single(logs.Entries.Where(message => message.StartsWith("Worksheet print image unavailable.", StringComparison.Ordinal)));
            Assert.Contains(reason, warning);
            Assert.Contains("422", warning);
            foreach (var canary in new[] { "statement-canary", "provider-payload-canary", "key-canary", item, student, path, Convert.ToBase64String(png) })
            {
                Assert.DoesNotContain(canary, body);
                Assert.DoesNotContain(canary, warning);
            }
        }
        Assert.Empty(logs.Exceptions);
        Assert.Equal(reason == "locator_uncertain" ? 1 : 2, handler.Calls);
    }

    private sealed class PrintProviderHandler(string? reason) : HttpMessageHandler
    {
        internal int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var location = reason switch
            {
                "locator_uncertain" => """{"status":"uncertain","regions":[]}""",
                "review_evidence_outside_crop" => """{"status":"figures","regions":[{"bounds":[2,2,6,6],"labels":[]}]}""",
                _ => """{"status":"none","regions":[]}""",
            };
            var verdict = reason switch
            {
                "review_uncertain" => """{"status":"uncertain","reason":"uncertain","regions":[]}""",
                "review_clipped_content" => """{"status":"uncertain","reason":"clipped_content","regions":[]}""",
                "review_evidence_outside_crop" => """{"status":"verified","reason":"none","regions":[{"bounds":[1,2,6,6],"labels":[]}]}""",
                _ => """{"status":"verified","reason":"none","regions":[]}""",
            };
            var content = Calls++ == 0 ? location : verdict;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { provider_canary = "provider-payload-canary", choices = new[] { new { finish_reason = "stop", message = new { content } } } }),
            });
        }
    }
}
