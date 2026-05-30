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
}
