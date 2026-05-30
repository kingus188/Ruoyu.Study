using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Xunit;
using Moq;
using TeacherWebApi.Controllers;
using TeacherWebApi.Models;
using QuantumZhou.Identity.Contract.Protos;
using Grpc.Core;

namespace TeacherWebApi.Tests;

public class AuthControllerTests : TestBase
{
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        _controller = new AuthController(
            _mockAuthClient.Object,
            _mockStudentClient.Object,
            _mockTeacherDbService.Object,
            _mockConfiguration.Object,
            _mockAuthLogger.Object
        );
    }

    [Fact]
    public void SendSmsCode_WithValidPhone_ShouldReturnSuccess()
    {
        // Arrange
        var request = new SmsSendCodeRequest { Phone = "13800138000" };

        // Act
        var result = _controller.SendSmsCode(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(200);
    }

    [Fact]
    public void SendSmsCode_WithInvalidPhone_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new SmsSendCodeRequest { Phone = "" };

        // Act
        var result = _controller.SendSmsCode(request) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task SmsLogin_WithEmptyPhoneOrCode_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new SmsLoginRequest { Phone = "", Code = "" };

        // Act
        var result = await _controller.SmsLogin(request, CancellationToken.None) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }
}
