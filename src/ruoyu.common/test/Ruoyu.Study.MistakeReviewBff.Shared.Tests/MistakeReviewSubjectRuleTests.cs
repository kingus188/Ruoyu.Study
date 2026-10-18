using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using Moq;
using Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure;
using Ruoyu.Study.MistakeBff.HttpClients;
using Xunit;

namespace Ruoyu.Study.MistakeReviewBff.Shared.Tests;

/// <summary>
/// IKMFVO subject rule for the item-level review endpoints: staff not assigned to the item's
/// subject get 403 MISTAKE_SUBJECT_FORBIDDEN before any write, review-detail leaves out
/// out-of-subject items, and return/reanalyze act on the item's own student. IKMMZ1 adds
/// review-item: the item's current subject and any requested subject must both be in scope.
/// </summary>
public class MistakeReviewSubjectRuleTests : TestBase
{
    private const string ItemPath = "/api/mistake/10000000-0000-0000-0000-000000000001";

    public MistakeReviewSubjectRuleTests(CustomWebApplicationFactory factory) : base(factory)
    {
        SetupAuthenticatedClient();
        Factory.MockMistakeClient.Reset();
        Factory.MockStudentClient.Reset();
        UseSubjects(1, 2);
    }

    // ========== GET /api/mistake/pending-reviews ==========

    [Fact]
    public async Task PendingReviews_ReviewerWithoutSubjects_ReturnsEmptyWithoutMistakeCall()
    {
        UseSubjects();

        using var response = await Client.GetAsync("/api/mistake/pending-reviews");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("success").GetBoolean().Should().BeTrue();
        json.RootElement.GetProperty("total").GetInt32().Should().Be(0);
        json.RootElement.GetProperty("data").GetArrayLength().Should().Be(0);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task PendingReviews_PassesOnlyTheReviewerSubjectsToMistake()
    {
        Factory.MockMistakeClient
            .Setup(c => c.GetPendingReviewUploadsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<IReadOnlyList<int>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PendingReviewUploadListResult());

        using var response = await Client.GetAsync("/api/mistake/pending-reviews");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Factory.MockMistakeClient.Verify(c => c.GetPendingReviewUploadsAsync(
            It.IsAny<int>(), It.IsAny<int>(), It.Is<IReadOnlyList<int>?>(s => s != null && s.SequenceEqual(new[] { 1, 2 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ========== GET /api/mistake/{id} ==========

    [Fact]
    public async Task GetMistake_OutOfSubject_Returns403()
    {
        SetupItem(subject: 3, studentId: "student-1");

        using var response = await Client.GetAsync(ItemPath);

        await AssertSubjectForbiddenAsync(response);
    }

    [Fact]
    public async Task GetMistake_InSubject_KeepsExistingResponse()
    {
        SetupItem(subject: 2, studentId: "student-1");

        using var response = await Client.GetAsync(ItemPath);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("\"success\":true");
    }

    [Fact]
    public async Task GetMistake_ReviewerWithoutSubjects_Returns403WithoutMistakeCall()
    {
        UseSubjects();

        using var response = await Client.GetAsync(ItemPath);

        await AssertSubjectForbiddenAsync(response);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    // ========== GET /api/mistake/review-detail/{sourceUploadId} ==========

    [Fact]
    public async Task ReviewDetail_LeavesOutItemsOutsideTheReviewerSubjects()
    {
        var result = new MistakeItemsByUploadResult();
        result.Items.Add(new MistakeItemDto { Id = "in-subject", StudentId = "student-1", Subject = 1, SourceUploadId = "upload-1" });
        result.Items.Add(new MistakeItemDto { Id = "out-of-subject", StudentId = "student-1", Subject = 5, SourceUploadId = "upload-1" });
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemsByUploadAsync("upload-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

        using var response = await Client.GetAsync("/api/mistake/review-detail/upload-1");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetString())
            .Should().Equal("in-subject");
    }

    [Fact]
    public async Task ReviewDetail_ReviewerWithoutSubjects_Returns403WithoutMistakeCall()
    {
        UseSubjects();

        using var response = await Client.GetAsync("/api/mistake/review-detail/upload-1");

        await AssertSubjectForbiddenAsync(response);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    // ========== POST /api/mistake/review-item ==========

    [Fact]
    public async Task ReviewItem_ItemOutOfSubjectWithInSubjectRequestedSubject_Returns403WithoutReview()
    {
        SetupItem(subject: 3, studentId: "student-1");

        using var response = await PostReviewItemAsync(subject: 1);

        await AssertSubjectForbiddenAsync(response);
        VerifyNoReviewWrite();
    }

    [Fact]
    public async Task ReviewItem_ItemOutOfSubjectWithoutRequestedSubject_Returns403WithoutReview()
    {
        SetupItem(subject: 3, studentId: "student-1");

        using var response = await PostReviewItemAsync(subject: null);

        await AssertSubjectForbiddenAsync(response);
        VerifyNoReviewWrite();
    }

    [Fact]
    public async Task ReviewItem_RequestedSubjectOutOfScope_Returns403WithoutMistakeCall()
    {
        SetupItem(subject: 1, studentId: "student-1");

        using var response = await PostReviewItemAsync(subject: 3);

        await AssertSubjectForbiddenAsync(response);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task ReviewItem_ReviewerWithoutSubjects_Returns403WithoutMistakeCall()
    {
        UseSubjects();

        using var response = await PostReviewItemAsync(subject: 1);

        await AssertSubjectForbiddenAsync(response);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task ReviewItem_ItemNotFound_Returns404WithoutReview()
    {
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((MistakeItemDto?)null);

        using var response = await PostReviewItemAsync(subject: 1);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        VerifyNoReviewWrite();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ReviewItem_InSubjectItemWithInSubjectRequestedSubject_ForwardsTheReview(int requestedSubject)
    {
        SetupItem(subject: 1, studentId: "student-1");
        SetupReviewSuccess();

        using var response = await PostReviewItemAsync(subject: requestedSubject);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("\"success\":true");
        Factory.MockMistakeClient.Verify(c => c.ReviewMistakeItemAsync(
            "10000000-0000-0000-0000-000000000001", MistakeReviewStatus.Confirmed, It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<int>(), requestedSubject, It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReviewItem_InSubjectItemWithoutRequestedSubject_ForwardsTheReview()
    {
        SetupItem(subject: 2, studentId: "student-1");
        SetupReviewSuccess();

        using var response = await PostReviewItemAsync(subject: null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("\"success\":true");
        Factory.MockMistakeClient.Verify(c => c.ReviewMistakeItemAsync(
            "10000000-0000-0000-0000-000000000001", MistakeReviewStatus.Confirmed, It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<int>(), 0, It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ========== POST /api/mistake/add-item ==========

    [Fact]
    public async Task AddItem_OutOfSubject_Returns403WithoutMistakeCall()
    {
        using var response = await Client.PostAsJsonAsync("/api/mistake/add-item", new
        {
            studentId = "student-1",
            subject = 3,
            grade = 7,
            sourceUploadId = "upload-1",
            sourceRegions = Array.Empty<object>(),
        });

        await AssertSubjectForbiddenAsync(response);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    // ========== POST /api/mistake/{id}/return ==========

    [Fact]
    public async Task Return_OutOfSubject_Returns403WithoutDeleteOrStudentMark()
    {
        SetupItem(subject: 3, studentId: "student-1");

        using var response = await Client.PostAsJsonAsync(ItemPath + "/return?studentId=student-1", new { returnReason = "Reason" });

        await AssertSubjectForbiddenAsync(response);
        Factory.MockMistakeClient.Verify(c => c.DeleteMistakeItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Factory.MockStudentClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task Return_ReviewerWithoutSubjects_Returns403WithoutMistakeCall()
    {
        UseSubjects();

        using var response = await Client.PostAsJsonAsync(ItemPath + "/return?studentId=student-1", new { returnReason = "Reason" });

        await AssertSubjectForbiddenAsync(response);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
        Factory.MockStudentClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task Return_MarksTheItemsOwnStudentEvenWhenTheQueryNamesAnother()
    {
        SetupItem(subject: 1, studentId: "item-owner");
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteMistakeItemResult { Success = true });

        using var response = await Client.PostAsJsonAsync(ItemPath + "/return?studentId=someone-else", new { returnReason = "Reason" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("\"success\":true");
        Factory.MockStudentClient.Verify(c => c.MarkUploadRecordAsReturnedAsync(
            "item-owner", "upload-1", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
        Factory.MockStudentClient.Verify(c => c.MarkUploadRecordAsReturnedAsync(
            "someone-else", It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Return_ItemWithoutStudent_Returns400WithoutDelete()
    {
        SetupItem(subject: 1, studentId: "");

        using var response = await Client.PostAsJsonAsync(ItemPath + "/return?studentId=student-1", new { returnReason = "Reason" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Factory.MockMistakeClient.Verify(c => c.DeleteMistakeItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Factory.MockStudentClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task Return_StillRequiresTheQueryStudentId()
    {
        using var response = await Client.PostAsJsonAsync(ItemPath + "/return", new { returnReason = "Reason" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    // ========== POST /api/mistake/{id}/reanalyze ==========

    [Fact]
    public async Task Reanalyze_ForwardsTheItemsOwnStudentEvenWhenTheQueryNamesAnother()
    {
        SetupItem(subject: 1, studentId: "item-owner");
        Factory.MockMistakeClient
            .Setup(c => c.ReanalyzeMistakeItemAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReanalyzeMistakeItemResult { Success = true, JobId = "job-1" });

        using var response = await Client.PostAsJsonAsync(ItemPath + "/reanalyze?studentId=someone-else", new { teacherDescription = "note" });

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        Factory.MockMistakeClient.Verify(c => c.ReanalyzeMistakeItemAsync(
            It.IsAny<string>(), It.IsAny<string>(), "item-owner", It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
        Factory.MockMistakeClient.Verify(c => c.ReanalyzeMistakeItemAsync(
            It.IsAny<string>(), It.IsAny<string>(), "someone-else", It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Reanalyze_OutOfSubject_KeepsTheExistingResponseWithoutStartingAJob()
    {
        SetupItem(subject: 3, studentId: "item-owner");

        using var response = await Client.PostAsJsonAsync(ItemPath + "/reanalyze?studentId=item-owner", new { teacherDescription = "note" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("您没有该科目的操作权限");
        Factory.MockMistakeClient.Verify(c => c.ReanalyzeMistakeItemAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private Task<HttpResponseMessage> PostReviewItemAsync(int? subject)
        => subject.HasValue
            ? Client.PostAsJsonAsync("/api/mistake/review-item", new { id = "10000000-0000-0000-0000-000000000001", reviewStatus = 2, subject = subject.Value })
            : Client.PostAsJsonAsync("/api/mistake/review-item", new { id = "10000000-0000-0000-0000-000000000001", reviewStatus = 2 });

    private void SetupReviewSuccess()
    {
        Factory.MockMistakeClient
            .Setup(c => c.ReviewMistakeItemAsync(It.IsAny<string>(), It.IsAny<MistakeReviewStatus>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReviewMistakeItemResult { Success = true });
    }

    private void VerifyNoReviewWrite()
        => Factory.MockMistakeClient.Verify(c => c.ReviewMistakeItemAsync(It.IsAny<string>(), It.IsAny<MistakeReviewStatus>(), It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);

    private void UseSubjects(params int[] subjects)
    {
        Factory.MockSubjectResolver.Reset();
        Factory.MockSubjectResolver
            .Setup(r => r.GetSubjectIds(It.IsAny<ClaimsPrincipal>()))
            .Returns(subjects.ToList());
    }

    private void SetupItem(int subject, string studentId)
    {
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakeItemDto
            {
                Id = "10000000-0000-0000-0000-000000000001",
                StudentId = studentId,
                Subject = subject,
                Grade = 7,
                SourceUploadId = "upload-1",
                ReviewStatus = MistakeReviewStatus.PendingReview,
            });
    }

    private static async Task AssertSubjectForbiddenAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("success").GetBoolean().Should().BeFalse();
        json.RootElement.GetProperty("errorCode").GetString().Should().Be("MISTAKE_SUBJECT_FORBIDDEN");
        json.RootElement.GetProperty("message").GetString().Should().Be("您没有该科目的查看权限");
    }
}
