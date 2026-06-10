using System.Net.Http.Json;
using FluentAssertions;
using WebApi.Models;
using Xunit;

namespace WebApi.Tests;

public class EnumOptionsControllerTests : TestBase
{
    public EnumOptionsControllerTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task GetAll_ReturnsAllEnumOptions()
    {
        // Act
        var response = await Client.GetAsync("/api/enum-options");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<EnumOptionsResponse>();
        result.Should().NotBeNull();
        result!.UploadStatuses.Should().NotBeNullOrEmpty();
        result.Grades.Should().NotBeNullOrEmpty();
        result.Subjects.Should().NotBeNullOrEmpty();
        result.Classifications.Should().NotBeNullOrEmpty();
        result.ReviewStatuses.Should().NotBeNullOrEmpty();
        result.MistakeTypes.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetAll_ReturnsUploadStatusesWithCorrectStructure()
    {
        // Act
        var response = await Client.GetAsync("/api/enum-options");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<EnumOptionsResponse>();
        result.Should().NotBeNull();
        var uploadStatus = result!.UploadStatuses.First();
        uploadStatus.Value.Should().BeGreaterThan(0);
        uploadStatus.Name.Should().NotBeNullOrEmpty();
        uploadStatus.DisplayName.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetAll_AllowsAnonymousAccess()
    {
        // Act - no auth header needed
        var response = await Client.GetAsync("/api/enum-options");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task GetAll_GradesHasExpectedCount()
    {
        // Act
        var response = await Client.GetAsync("/api/enum-options");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<EnumOptionsResponse>();
        result.Should().NotBeNull();
        result!.Grades.Should().HaveCount(12, "Grade enum has 12 values (Primary1-6 + Middle1-3 + High1-3)");
    }

    [Fact]
    public async Task GetAll_SubjectsHasExpectedCount()
    {
        // Act
        var response = await Client.GetAsync("/api/enum-options");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<EnumOptionsResponse>();
        result.Should().NotBeNull();
        result!.Subjects.Should().HaveCount(9, "Subject enum has 9 values (Chinese, Math, English, Physics, Chemistry, Biology, History, Geography, Politics)");
    }

    [Fact]
    public async Task GetAll_EachEnumItemHasThreeFields()
    {
        // Act
        var response = await Client.GetAsync("/api/enum-options");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<EnumOptionsResponse>();
        result.Should().NotBeNull();

        foreach (var grade in result!.Grades)
        {
            grade.Value.Should().BeGreaterThan(0);
            grade.Name.Should().NotBeNullOrEmpty();
            grade.DisplayName.Should().NotBeNullOrEmpty();
        }
    }
}
