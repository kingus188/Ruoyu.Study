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
/// IKMFVO subject rule for the item-level endpoints: staff not assigned to the item's
/// subject get 403 MISTAKE_SUBJECT_FORBIDDEN before any read result is returned.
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

    [Theory]
    [InlineData("3")]
    [InlineData("invalid")]
    public async Task ArchiveRejectsAnUnassignedOrInvalidSubjectBeforeQuerying(string subject)
    {
        using var response = await Client.GetAsync("/api/mistake/list?studentId=student-1&subject=" + subject);

        await AssertSubjectForbiddenAsync(response);
        Factory.MockMistakeClient.Invocations.Should().BeEmpty();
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

    private void UseSubjects(params int[] subjects)
    {
        Factory.MockSubjectResolver.Reset();
        Factory.MockSubjectResolver
            .Setup(r => r.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(subjects.ToList());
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
