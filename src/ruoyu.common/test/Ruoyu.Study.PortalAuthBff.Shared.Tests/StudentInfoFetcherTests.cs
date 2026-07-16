using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

/// <summary>
/// UT for <c>StudentInfoFetcher</c> (P0). Verifies the HTTP success path, the
/// HttpRequestException fallback (returns empty list), and the empty-userId path.
/// </summary>
public class StudentInfoFetcherTests
{
    private readonly Mock<IStudentHttpClient> _studentClient = new();
    private readonly NullLogger<StudentInfoFetcher> _logger = new();

    private StudentInfoFetcher CreateFetcher() => new(_studentClient.Object, _logger);

    [Fact]
    public async Task FetchAsync_WithValidUserId_ReturnsStudentList()
    {
        // Arrange
        var response = new StudentsByAccountResult();
        response.Students.Add(new StudentInfoDto
        {
            Id = "student-1",
            Name = "张三",
            Grade = 1,
            IsDefault = true
        });
        response.Students.Add(new StudentInfoDto
        {
            Id = "student-2",
            Name = "李四",
            Grade = 7,
            IsDefault = false
        });

        _studentClient
            .Setup(c => c.GetStudentsByIdentityAccountIdAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

        // Act
        var result = await CreateFetcher().FetchAsync("user-1");

        // Assert — list mapped with GradeName from DisplayNames
        result.Should().HaveCount(2);
        result[0].Id.Should().Be("student-1");
        result[0].Name.Should().Be("张三");
        result[0].Grade.Should().Be(1);
        result[0].GradeName.Should().Be("一年级");
        result[0].IsDefault.Should().BeTrue();

        result[1].Id.Should().Be("student-2");
        result[1].GradeName.Should().Be("初一");
        result[1].IsDefault.Should().BeFalse();
    }

    [Fact]
    public async Task FetchAsync_WithRpcException_ReturnsEmptyList()
    {
        // Arrange — HTTP client throws
        _studentClient
            .Setup(c => c.GetStudentsByIdentityAccountIdAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service unavailable"));

        // Act
        var result = await CreateFetcher().FetchAsync("user-1");

        // Assert — exception is swallowed and an empty list returned
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task FetchAsync_WithEmptyUserId_ReturnsEmptyList()
    {
        // Arrange — returns an empty student list for an empty AccountId
        _studentClient
            .Setup(c => c.GetStudentsByIdentityAccountIdAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StudentsByAccountResult());

        // Act
        var result = await CreateFetcher().FetchAsync("");

        // Assert
        result.Should().BeEmpty();
    }
}
