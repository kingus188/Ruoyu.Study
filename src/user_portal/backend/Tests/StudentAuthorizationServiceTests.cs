using System.Security.Claims;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

public class StudentAuthorizationServiceTests
{
    private readonly Mock<IStudentInfoFetcher> _fetcher = new();
    private readonly StudentAuthorizationService _service;
    private readonly ClaimsPrincipal _user = new(
        new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, "account-1") },
            "Test"));

    public StudentAuthorizationServiceTests()
    {
        _service = new StudentAuthorizationService(
            _fetcher.Object,
            Mock.Of<ILogger<StudentAuthorizationService>>());
    }

    [Fact]
    public async Task ValidateAsync_PassesCancellationTokenToStudentInfoFetcher()
    {
        using var cancellationSource = new CancellationTokenSource();
        var cancellationToken = cancellationSource.Token;
        _fetcher
            .Setup(fetcher => fetcher.FetchAsync("account-1", cancellationToken))
            .ReturnsAsync(new List<StudentInfo> { new() { Id = "student-1" } });

        var result = await _service.ValidateAsync(_user, "student-1", cancellationToken);

        result.Should().Be("student-1");
        _fetcher.Verify(
            fetcher => fetcher.FetchAsync("account-1", cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task ValidateAsync_HttpRequestException_ReturnsNull()
    {
        _fetcher
            .Setup(fetcher => fetcher.FetchAsync("account-1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Student service unavailable"));

        var result = await _service.ValidateAsync(_user, "student-1", CancellationToken.None);

        result.Should().BeNull();
    }

    [Fact]
    public async Task ValidateAsync_DownstreamTaskCanceledException_ReturnsNull()
    {
        _fetcher
            .Setup(fetcher => fetcher.FetchAsync("account-1", CancellationToken.None))
            .ThrowsAsync(new TaskCanceledException("Downstream timeout"));

        var result = await _service.ValidateAsync(
            _user,
            "student-1",
            CancellationToken.None);

        result.Should().BeNull();
    }

    [Fact]
    public async Task ValidateAsync_DownstreamOperationCanceledException_ReturnsNull()
    {
        _fetcher
            .Setup(fetcher => fetcher.FetchAsync("account-1", CancellationToken.None))
            .ThrowsAsync(new OperationCanceledException("Downstream cancellation"));

        var result = await _service.ValidateAsync(
            _user,
            "student-1",
            CancellationToken.None);

        result.Should().BeNull();
    }

    [Fact]
    public async Task ValidateAsync_RequestCancellation_PropagatesOperationCanceledException()
    {
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        _fetcher
            .Setup(fetcher => fetcher.FetchAsync("account-1", cancellationSource.Token))
            .ThrowsAsync(new OperationCanceledException(cancellationSource.Token));

        var action = () => _service.ValidateAsync(
            _user,
            "student-1",
            cancellationSource.Token);

        await action.Should().ThrowAsync<OperationCanceledException>();
    }
}
