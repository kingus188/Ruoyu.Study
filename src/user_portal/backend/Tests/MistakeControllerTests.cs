using FluentAssertions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

public class MistakeControllerTests : TestBase
{
    private const string OwnStudentId = "student-1";

    public MistakeControllerTests(CustomWebApplicationFactory factory) : base(factory)
    {
        // The test account owns student-1; ownership is now checked on every endpoint.
        Factory.StudentFetcherException = null;
        Factory.AllowedStudents = new List<StudentInfo> { new() { Id = OwnStudentId, Name = "Own" } };
        Factory.MockMistakeClient.Invocations.Clear();
    }

    [Theory]
    [InlineData("", 1, "a-1,b-1", 3)]
    [InlineData("", 2, "b-2", 3)]
    [InlineData("b", 1, "b-1,b-2", 2)]
    public async Task PendingItemsPagesAcrossLinkedStudents(string student, int page, string expectedIds, int total)
    {
        SetupAuthenticatedClient();
        Factory.MockStudentClient.Setup(c => c.GetStudentsByIdentityAccountIdStrictAsync(
            "test-user-id", It.IsAny<CancellationToken>())).ReturnsAsync(new StudentsByAccountResult
            { Students = [new() { Id = "b" }, new() { Id = "a" }] });
        foreach (var id in new[] { "a", "b" })
        {
            int count = id == "a" ? 1 : 2;
            var result = new MistakeItemPageResult { PageMeta = new MistakePageMetaDto { TotalCount = count } };
            for (int n = 1; n <= count; n++)
                result.Items.Add(new MistakeItemDto { Id = $"{id}-{n}", StudentId = id, ReviewStatus = MistakeReviewStatus.PendingReview });
            Factory.MockMistakeClient.Setup(c => c.GetMistakeItemListAsync(id, 0, 0, MistakeReviewStatus.PendingReview,
                1, 2, It.IsAny<CancellationToken>())).ReturnsAsync(result);
        }

        var response = await Client.GetAsync($"/api/mistake/pending-items?studentId={student}&page={page}&pageSize=2");
        response.EnsureSuccessStatusCode();
        using var body = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("total").GetInt32().Should().Be(total);
        body.RootElement.GetProperty("data").EnumerateArray().Select(item => item.GetProperty("id").GetString())
            .Should().Equal(expectedIds.Split(','));
    }

    [Fact]
    public async Task PendingItemsRejectsUnlinkedStudentBeforeQueryingMistakes()
    {
        SetupAuthenticatedClient();
        Factory.MockStudentClient.Setup(c => c.GetStudentsByIdentityAccountIdStrictAsync(
            "test-user-id", It.IsAny<CancellationToken>())).ReturnsAsync(new StudentsByAccountResult
            { Students = [new() { Id = OwnStudentId }] });
        var response = await Client.GetAsync("/api/mistake/pending-items?studentId=unlinked");
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task MistakeList_WithValidStudentId_ReturnsList()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 1 },
        };
        mockResponse.Items.Add(new MistakeItemDto
        {
            Id = "mistake-1",
            StudentId = OwnStudentId,
            ReviewStatus = MistakeReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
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
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Fact]
    public async Task MistakeList_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act
        var response = await Client.GetAsync("/api/mistake/list");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task MistakeList_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task GetMistake_ExistingId_ReturnsDetail()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            StudentId = OwnStudentId,
            ReviewStatus = MistakeReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        // Regression: ErrorType 已下线，errorTypeName 不应出现在响应中
        body.Should().NotContain("errorTypeName");
    }

    [Fact]
    public async Task GetMistake_WorksheetContent_ProjectsAnalysisIndependentlyOfReviewerCause()
    {
        SetupAuthenticatedClient();
        var item = new MistakeItemDto
        {
            Id = "worksheet-item", StudentId = OwnStudentId,
            ReviewStatus = MistakeReviewStatus.Confirmed, SourceKind = MistakeSourceKind.Extraction,
            Content = new MistakeContentDto
            {
                Version = 1, Statement = "Expand", StudentAnswer = "3x+2", ReferenceAnswer = "3x+6",
                Explanation = "Distribute the factor.", Evidence = "The constant was not multiplied."
            },
            RootCause = "Reviewer note"
        };
        Factory.MockMistakeClient.Setup(c => c.GetMistakeItemAsync(item.Id, It.IsAny<CancellationToken>())).ReturnsAsync(item);
        using var response = await Client.GetAsync($"/api/mistake/{item.Id}");
        response.EnsureSuccessStatusCode();
        using var payload = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var detail = payload.RootElement.GetProperty("data");
        detail.GetProperty("questionText").GetString().Should().Be("Expand");
        detail.GetProperty("studentAnswer").GetString().Should().Be("3x+2");
        detail.GetProperty("referenceAnswer").GetString().Should().Be("3x+6");
        detail.GetProperty("explanation").GetString().Should().Be("Distribute the factor.");
        detail.GetProperty("evidence").GetString().Should().Be("The constant was not multiplied.");
        detail.GetProperty("description").GetString().Should().Be("Reviewer note");
    }

    [Fact]
    public async Task GetMistake_NonExistentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((MistakeItemDto?)null);

        // Act
        var response = await Client.GetAsync("/api/mistake/nonexistent");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("错题不存在或无权操作");
    }

    [Fact]
    public async Task DeleteMistake_Unconfirmed_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            StudentId = OwnStudentId,
            ReviewStatus = MistakeReviewStatus.PendingReview,
        };
        var deleteResponse = new DeleteMistakeItemResult { Success = true };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(deleteResponse);

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("删除成功");
    }

    [Fact]
    public async Task DeleteMistake_Confirmed_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            StudentId = OwnStudentId,
            ReviewStatus = MistakeReviewStatus.Confirmed,
        };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("该错题已确认，无法删除");
    }

    [Fact]
    public async Task DeleteMistake_NonExistentId_ReturnsError()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((MistakeItemDto?)null);

        // Act
        var response = await Client.DeleteAsync("/api/mistake/nonexistent");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("错题不存在或无权操作");
    }

    [Fact]
    public async Task DeleteMistake_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task MistakeList_PageSizeOver50_CappedTo50()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 0 },
        };

        int capturedSize = 0;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, int, int, MistakeReviewStatus, int, int, CancellationToken>((_, _, _, _, _, size, _) => capturedSize = size)
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&pageSize=100");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedSize.Should().Be(50);
    }

    // ========== Additional tests ==========

    [Fact]
    public async Task MistakeList_WithSubjectFilter_PassesSubjectToGrpc()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 0 },
        };

        int capturedSubject = 0;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, int, int, MistakeReviewStatus, int, int, CancellationToken>((_, subject, _, _, _, _, _) => capturedSubject = subject)
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&subject=2");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedSubject.Should().Be(2);
    }

    [Fact]
    public async Task MistakeList_WithGradeFilter_PassesGradeToGrpc()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 0 },
        };

        int capturedGrade = 0;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, int, int, MistakeReviewStatus, int, int, CancellationToken>((_, _, grade, _, _, _, _) => capturedGrade = grade)
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&grade=7");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedGrade.Should().Be(7);
    }

    [Fact]
    public async Task MistakeList_WithSourceRegions_ReturnsImageUrls()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 1 },
        };
        var item = new MistakeItemDto
        {
            Id = "mistake-1",
            StudentId = OwnStudentId,
            ReviewStatus = MistakeReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        };
        item.SourceRegions.Add(new MistakeSourceRegionDto
        {
            SourceImagePath = "uploads/student-1/img1.jpg"
        });
        mockResponse.Items.Add(item);

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("thumbnailUrl");
        body.Should().Contain("imageUrl");
    }

    [Fact]
    public async Task GetMistake_WithSourceRegions_ReturnsImageUrls()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            StudentId = OwnStudentId,
            ReviewStatus = MistakeReviewStatus.Confirmed,
            Subject = 1,
            Grade = 7,
            CreatedAt = "2024-01-01",
        };
        mockResponse.SourceRegions.Add(new MistakeSourceRegionDto
        {
            SourceImagePath = "uploads/student-1/img1.jpg"
        });
        mockResponse.SourceRegions.Add(new MistakeSourceRegionDto
        {
            SourceImagePath = "uploads/student-1/img2.jpg"
        });

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("imageUrls");
        body.Should().Contain("thumbnailUrls");
    }

    [Fact]
    public async Task GetMistake_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var response = await Client.GetAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task DeleteMistake_WithRejectedStatus_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            StudentId = OwnStudentId,
            ReviewStatus = MistakeReviewStatus.Rejected,
        };
        var deleteResponse = new DeleteMistakeItemResult { Success = true };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(deleteResponse);

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("删除成功");
    }

    [Fact]
    public async Task DeleteMistake_DeleteStepFails_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        var getResponse = new MistakeItemDto
        {
            Id = "mistake-1",
            StudentId = OwnStudentId,
            ReviewStatus = MistakeReviewStatus.PendingReview,
        };

        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(getResponse);
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task MistakeList_WithPagination_ReturnsCorrectPage()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new MistakeItemPageResult
        {
            PageMeta = new MistakePageMetaDto { TotalCount = 10 },
        };

        int capturedPage = 0;
        int capturedSize = 0;
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, int, int, MistakeReviewStatus, int, int, CancellationToken>((_, _, _, _, page, size, _) =>
            {
                capturedPage = page;
                capturedSize = size;
            })
            .ReturnsAsync(mockResponse);

        // Act
        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&page=3&pageSize=5");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        capturedPage.Should().Be(3);
        capturedSize.Should().Be(5);
    }

    // ========== Student ownership (IKMFVN) ==========

    private void SetupMistakeList(Action<string>? capture = null)
    {
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemListAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<MistakeReviewStatus>(),
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<string, int, int, MistakeReviewStatus, int, int, CancellationToken>((studentId, _, _, _, _, _, _) => capture?.Invoke(studentId))
            .ReturnsAsync(new MistakeItemPageResult { PageMeta = new MistakePageMetaDto { TotalCount = 0 } });
    }

    private void SetupMistakeItem(string ownerStudentId, MistakeReviewStatus status)
    {
        Factory.MockMistakeClient
            .Setup(c => c.GetMistakeItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakeItemDto { Id = "mistake-1", StudentId = ownerStudentId, ReviewStatus = status });
        Factory.MockMistakeClient
            .Setup(c => c.DeleteMistakeItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteMistakeItemResult { Success = true });
    }

    private static async Task AssertStudentForbiddenAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":false").And.Contain("\"errorCode\":\"STUDENT_FORBIDDEN\"");
    }

    [Fact]
    public async Task MistakeList_OtherStudent_Returns403WithoutCallingMistake()
    {
        SetupAuthenticatedClient();
        SetupMistakeList();

        var response = await Client.GetAsync("/api/mistake/list?studentId=other-student");

        await AssertStudentForbiddenAsync(response);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task MistakeList_OwnStudentWithDifferentCasing_ForwardsCanonicalId()
    {
        SetupAuthenticatedClient();
        string? forwarded = null;
        SetupMistakeList(id => forwarded = id);

        var response = await Client.GetAsync("/api/mistake/list?studentId=STUDENT-1");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        forwarded.Should().Be(OwnStudentId);
    }

    [Fact]
    public async Task MistakeList_StudentInfoFailure_FailsClosed()
    {
        SetupAuthenticatedClient();
        SetupMistakeList();
        Factory.StudentFetcherException = new HttpRequestException("student info unavailable");

        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        await AssertStudentForbiddenAsync(response);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task MistakeList_MissingAccountId_Returns403()
    {
        SetupMistakeList();
        Client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", OwnershipRequests.TokenWithoutAccountId());

        var response = await Client.GetAsync("/api/mistake/list?studentId=student-1");

        await AssertStudentForbiddenAsync(response);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
    }

    [Fact]
    public async Task GetMistake_OtherStudentsItem_Returns403WithoutDetail()
    {
        SetupAuthenticatedClient();
        SetupMistakeItem("other-student", MistakeReviewStatus.Confirmed);

        var response = await Client.GetAsync("/api/mistake/mistake-1");

        await AssertStudentForbiddenAsync(response);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("mistake-1");
    }

    [Fact]
    public async Task GetMistake_StudentInfoFailure_FailsClosed()
    {
        SetupAuthenticatedClient();
        SetupMistakeItem(OwnStudentId, MistakeReviewStatus.Confirmed);
        Factory.StudentFetcherException = new HttpRequestException("student info unavailable");

        var response = await Client.GetAsync("/api/mistake/mistake-1");

        await AssertStudentForbiddenAsync(response);
    }

    [Fact]
    public async Task DeleteMistake_OtherStudentsItem_Returns403AndNeverDeletes()
    {
        SetupAuthenticatedClient();
        SetupMistakeItem("other-student", MistakeReviewStatus.PendingReview);

        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        await AssertStudentForbiddenAsync(response);
        Factory.MockMistakeClient.Verify(
            c => c.DeleteMistakeItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteMistake_OtherStudentsConfirmedItem_DoesNotRevealStatus()
    {
        SetupAuthenticatedClient();
        SetupMistakeItem("other-student", MistakeReviewStatus.Confirmed);

        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        await AssertStudentForbiddenAsync(response);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("该错题已确认");
    }

    [Fact]
    public async Task DeleteMistake_StudentInfoFailure_FailsClosedAndNeverDeletes()
    {
        SetupAuthenticatedClient();
        SetupMistakeItem(OwnStudentId, MistakeReviewStatus.PendingReview);
        Factory.StudentFetcherException = new HttpRequestException("student info unavailable");

        var response = await Client.DeleteAsync("/api/mistake/mistake-1");

        await AssertStudentForbiddenAsync(response);
        Factory.MockMistakeClient.Verify(
            c => c.DeleteMistakeItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
