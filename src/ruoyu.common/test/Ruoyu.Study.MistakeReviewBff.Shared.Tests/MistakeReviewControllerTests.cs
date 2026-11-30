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
}
