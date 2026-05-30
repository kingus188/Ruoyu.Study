using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Xunit;
using Moq;
using TeacherWebApi.Controllers;
using TeacherWebApi.Models;
using Ruoyu.Study.Mistake.Contract.Protos;
using Grpc.Core;

namespace TeacherWebApi.Tests;

public class MistakeControllerTests : TestBase
{
    private readonly MistakeController _controller;

    public MistakeControllerTests()
    {
        _controller = new MistakeController(
            _mockMistakeClient.Object,
            _mockStudentLearningClient.Object,
            _mockTeacherDbService.Object,
            _mockMistakeLogger.Object
        );
    }

    [Fact]
    public async Task ReviewItem_WithInvalidId_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new Models.ReviewMistakeItemRequest { Id = "", ReviewStatus = 2 };

        // Act
        var result = await _controller.ReviewItem(request, CancellationToken.None) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task ReviewItem_WithInvalidReviewStatus_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new Models.ReviewMistakeItemRequest { Id = "test-id", ReviewStatus = 1 };

        // Act
        var result = await _controller.ReviewItem(request, CancellationToken.None) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }
}
