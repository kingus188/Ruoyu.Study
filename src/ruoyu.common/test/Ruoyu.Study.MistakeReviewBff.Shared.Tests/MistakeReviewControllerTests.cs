using FluentAssertions;
using Moq;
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
            .Setup(r => r.GetSubjectIds(It.IsAny<ClaimsPrincipal>()))
            .Returns(TestSubjectResolver.DefaultSubjects);
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReviewItem_ActualHttpClientPreservesManagedPendingUntilCompleted(bool completed)
    {
        SetupAuthenticatedClient(); ResetMistakeMock();
        using var upstream = new HttpClient(new ManagedReviewHandler(completed)) { BaseAddress = new Uri("https://mistake.fixture") };
        var actual = new MistakeHttpClient(upstream, Microsoft.Extensions.Logging.Abstractions.NullLogger<MistakeHttpClient>.Instance);
        using var concreteFactory = Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IMistakeHttpClient>();
            services.AddSingleton<IMistakeHttpClient>(actual);
        }));
        using var concreteClient = concreteFactory.CreateClient();
        concreteClient.DefaultRequestHeaders.Authorization = Client.DefaultRequestHeaders.Authorization;
        using var response = await concreteClient.PostAsJsonAsync("/api/mistake/review-item", new {id="item-1",reviewStatus=3,subject=1,returnReason="Reason"});
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("success").GetBoolean().Should().Be(completed);
        if (!completed) json.RootElement.GetProperty("message").GetString().Should().Be("退回处理中，请稍后重试");
        var output = Environment.GetEnvironmentVariable("MANAGED_RETURN_BFF_EVIDENCE");
        if (!string.IsNullOrEmpty(output)) { Directory.CreateDirectory(output); await File.WriteAllTextAsync(Path.Combine(output,completed ? "completed.json" : "pending.json"),json.RootElement.GetRawText()); }
    }
    private sealed class ManagedReviewHandler(bool completed) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            // review-item reads the item's current subject before the review write (IKMMZ1).
            if (request.Method == HttpMethod.Get)
            {
                request.RequestUri!.AbsolutePath.Should().Be("/api/mistakes/item-1");
                using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures/mistake-http-v1-consumer.json"), ct));
                var item = fixture.RootElement.GetProperty("item").GetRawText(); // subject 1, inside the test reviewer's subjects
                return new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage=request, Content=new StringContent("{\"success\":true,\"data\":" + item + "}", Encoding.UTF8, "application/json") };
            }
            request.Method.Should().Be(HttpMethod.Post); request.RequestUri!.AbsolutePath.Should().Be("/api/mistakes/item-1/review");
            using var payload=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)); payload.RootElement.GetProperty("reviewStatus").GetInt32().Should().Be(3);
            return new HttpResponseMessage(completed ? HttpStatusCode.OK : HttpStatusCode.Accepted) { RequestMessage=request, Content=JsonContent.Create(new {success=true,data=new {success=completed,errorMessage=completed ? "" : "退回处理中，请稍后重试",errorKind=completed ? null : "return_pending",operationId="mistake-return:00000000-0000-0000-0000-000000000001",returnState=completed ? "Completed" : "Sending",sourceUploadId="synthetic-source",studentId="synthetic-student",removedImagePaths=Array.Empty<string>()}}) };
        }
    }

    // ========== GET /api/mistake/pending-items ==========

    [Fact]
    public async Task PendingItems_ReturnsAuthorizedSubjectCountsFromTheSameTraversal()
    {
        SetupAuthenticatedClient(); ResetMistakeMock();
        Factory.MockSubjectResolver.Setup(resolver => resolver.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns(new List<int> { 1, 2 });
        var uploads = new PendingReviewUploadListResult();
        uploads.Uploads.AddRange(new[]
        {
            new PendingReviewUploadDto { SourceUploadId = "one", StudentId = "student", Subject = 1, Grade = 1, PendingCount = 2 },
            new PendingReviewUploadDto { SourceUploadId = "two", StudentId = "student", Subject = 2, Grade = 1, PendingCount = 3 },
            new PendingReviewUploadDto { SourceUploadId = "foreign", StudentId = "student", Subject = 3, Grade = 1, PendingCount = 50 },
        });
        Factory.MockMistakeClient.Setup(client => client.GetPendingReviewUploadsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<IReadOnlyList<int>?>(), It.IsAny<CancellationToken>())).ReturnsAsync(uploads);
        Factory.MockMistakeClient.Setup(client => client.GetMistakeItemsByUploadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new MistakeItemsByUploadResult());
        using var response = await Client.GetAsync("/api/mistake/pending-items?subjects=2");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var body = document.RootElement;
        body.GetProperty("total").GetInt32().Should().Be(3);
        body.GetProperty("allSubjectsTotal").GetInt32().Should().Be(5);
        body.GetProperty("subjectCounts").GetProperty("1").GetInt32().Should().Be(2);
        body.GetProperty("subjectCounts").GetProperty("2").GetInt32().Should().Be(3);
        body.GetProperty("subjectCounts").TryGetProperty("3", out _).Should().BeFalse();
        Factory.MockMistakeClient.Verify(client => client.GetMistakeItemsByUploadAsync("foreign", It.IsAny<CancellationToken>()), Times.Never);
        Factory.MockMistakeClient.Verify(client => client.GetPendingReviewUploadsAsync(It.IsAny<int>(), It.IsAny<int>(), It.Is<IReadOnlyList<int>?>(subjects => subjects != null && subjects.SequenceEqual(new[] { 1, 2 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PendingItems_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var uploadsResponse = new PendingReviewUploadListResult();
        uploadsResponse.Uploads.Add(new PendingReviewUploadDto
        {
            SourceUploadId = "upload-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            PendingCount = 1,
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<IReadOnlyList<int>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(uploadsResponse);

        var itemsResponse = new MistakeItemsByUploadResult();
        itemsResponse.Items.Add(new MistakeItemDto
        {
            Id = "item-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            SourceUploadId = "upload-1",
            ReviewStatus = MistakeReviewStatus.PendingReview,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(itemsResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/pending-items");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
        body.Should().Contain("\"success\":true");
    }

    [Fact]
    public async Task PendingItems_WithSubjectFilter_ReturnsFilteredList()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var uploadsResponse = new PendingReviewUploadListResult();
        uploadsResponse.Uploads.Add(new PendingReviewUploadDto
        {
            SourceUploadId = "upload-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            PendingCount = 1,
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<IReadOnlyList<int>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(uploadsResponse);

        var itemsResponse = new MistakeItemsByUploadResult();
        itemsResponse.Items.Add(new MistakeItemDto
        {
            Id = "item-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            SourceUploadId = "upload-1",
            ReviewStatus = MistakeReviewStatus.PendingReview,
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(itemsResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/pending-items?subjects=1,2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
    }

    [Fact]
    public async Task PendingItems_NoSubjects_ReturnsEmpty()
    {
        // Arrange — reviewer has no subjects assigned
        SetupAuthenticatedClient();
        ResetMistakeMock();
        Factory.MockSubjectResolver.Reset();
        Factory.MockSubjectResolver
            .Setup(r => r.GetSubjectIds(It.IsAny<ClaimsPrincipal>()))
            .Returns(new List<int>());

        // Act
        var response = await Client.GetAsync("/api/mistake/pending-items");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"total\":0");
    }

    // ========== GET /api/mistake/pending-reviews ==========

    [Fact]
    public async Task PendingReviews_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new PendingReviewUploadListResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 1 },
        };
        grpcResponse.Uploads.Add(new PendingReviewUploadDto
        {
            SourceUploadId = "upload-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            PendingCount = 2,
            TotalCount = 5,
            EarliestCreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<IReadOnlyList<int>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(grpcResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/pending-reviews");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("upload-1");
        body.Should().Contain("\"total\":1");
    }

    // ========== GET /api/mistake/review-detail/{sourceUploadId} ==========

    [Fact]
    public async Task ReviewDetail_ReturnsDetail()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new MistakeItemsByUploadResult();
        grpcResponse.Items.Add(new MistakeItemDto
        {
            Id = "item-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            SourceUploadId = "upload-1",
            ReviewStatus = MistakeReviewStatus.PendingReview,
            RootCause = "test cause",
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(grpcResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/review-detail/upload-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
        body.Should().Contain("upload-1");
    }

    // ========== POST /api/mistake/review-item ==========

    [Fact]
    public async Task ReviewItem_ConfirmsMistake()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        Factory.MockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReviewMistakeItemResult { Success = true });
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync("item-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakeItemDto { Id = "item-1", StudentId = "student-1", Subject = 1, SourceUploadId = "upload-1" });

        var body = JsonContent.Create(new { id = "item-1", reviewStatus = 2, subject = 1 });

        // Act
        var response = await Client.PostAsync("/api/mistake/review-item", body);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseBody = await response.Content.ReadAsStringAsync();
        responseBody.Should().Contain("\"success\":true");
    }

    // ========== POST /api/mistake/add-item ==========

    [Fact]
    public async Task AddItem_CreatesMistake()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        Factory.MockMistakeClient
            .Setup(c => c.AddMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<IReadOnlyList<MistakeSourceRegionDto>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AddMistakeItemResult { Id = "new-item-1" });

        var body = JsonContent.Create(new
        {
            studentId = "student-1",
            subject = 1,
            grade = 1,
            sourceUploadId = "upload-1",
            sourceRegions = new[] { new { sourceImagePath = "uploads/img.jpg" } }
        });

        // Act
        var response = await Client.PostAsync("/api/mistake/add-item", body);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseBody = await response.Content.ReadAsStringAsync();
        responseBody.Should().Contain("new-item-1");
        responseBody.Should().Contain("\"success\":true");
    }

    // ========== GET /api/mistake/list ==========

    [Fact]
    public async Task MistakeList_WithStudentId_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 1 },
        };
        grpcResponse.Items.Add(new MistakeItemDto
        {
            Id = "item-1",
            StudentId = "student-1",
            Subject = 1,
            Grade = 1,
            SourceUploadId = "upload-1",
            ReviewStatus = MistakeReviewStatus.Confirmed,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(grpcResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
        body.Should().Contain("\"success\":true");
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
                CreatedAt = "2024-01-01",
            });

        // Act
        var response = await Client.GetAsync("/api/mistake/item-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("item-1");
        body.Should().Contain("\"success\":true");
    }

    // ========== POST /api/mistake/{id}/reanalyze ==========

    [Fact]
    public async Task Reanalyze_WithStudentId_Returns202()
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
                SourceUploadId = "upload-1",
            });

        Factory.MockMistakeClient
            .Setup(c => c.ReanalyzeMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReanalyzeMistakeItemResult
            {
                Success = true,
                JobId = "job-1",
            });

        var body = JsonContent.Create(new { teacherDescription = "test" });

        // Act
        var response = await Client.PostAsync("/api/mistake/item-1/reanalyze?studentId=student-1", body);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var responseBody = await response.Content.ReadAsStringAsync();
        responseBody.Should().Contain("job-1");
    }

    [Fact]
    public async Task Reanalyze_WithoutStudentId_Returns400()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var body = JsonContent.Create(new { teacherDescription = "test" });

        // Act
        var response = await Client.PostAsync("/api/mistake/item-1/reanalyze", body);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var responseBody = await response.Content.ReadAsStringAsync();
        responseBody.Should().Contain("缺少学生ID");
    }

    // ========== GET /api/mistake/reanalyze/jobs ==========

    [Fact]
    public async Task GetReanalyzeJobs_ReturnsJobs()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new GetReanalyzeJobsResult { Success = true };
        grpcResponse.Jobs.Add(new ReanalyzeJobDto
        {
            JobId = "job-1",
            ItemId = "item-1",
            StudentId = "student-1",
            Status = MistakeReanalyzeJobStatus.Completed,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetReanalyzeJobsAsync(
                It.IsAny<string>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(grpcResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/reanalyze/jobs?ids=job-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("job-1");
        body.Should().Contain("\"success\":true");
    }

    // ========== GET /api/mistake/reanalyze/active-jobs ==========

    [Fact]
    public async Task GetActiveReanalyzeJobs_ReturnsJobs()
    {
        // Arrange
        SetupAuthenticatedClient();
        ResetMistakeMock();

        var grpcResponse = new GetActiveReanalyzeJobsResult { Success = true };
        grpcResponse.Jobs.Add(new ReanalyzeJobDto
        {
            JobId = "job-1",
            ItemId = "item-1",
            StudentId = "student-1",
            Status = MistakeReanalyzeJobStatus.Running,
            CreatedAt = "2024-01-01",
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetActiveReanalyzeJobsAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(grpcResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/reanalyze/active-jobs");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("job-1");
        body.Should().Contain("\"success\":true");
    }

    // ========== POST /api/mistake/{id}/return ==========

    [Fact]
    public async Task ReturnMistake_ReturnsSuccess()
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
                SourceUploadId = "upload-1",
            });

        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteMistakeItemResult { Success = true });

        Factory.MockStudentClient
            .Setup(c => c.MarkUploadRecordAsReturnedAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var body = JsonContent.Create(new { returnReason = "test reason" });

        // Act
        var response = await Client.PostAsync("/api/mistake/item-1/return?studentId=student-1", body);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseBody = await response.Content.ReadAsStringAsync();
        responseBody.Should().Contain("\"success\":true");
        responseBody.Should().Contain("退回成功");
    }
}
