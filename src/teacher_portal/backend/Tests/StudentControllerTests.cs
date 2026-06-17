using FluentAssertions;
using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Moq;
using System.Security.Claims;
using TeacherWebApi.Controllers;
using TeacherWebApi.Models;
using Xunit;
using StudentProto = Ruoyu.Study.Student.Contract.Protos;

namespace TeacherWebApi.Tests;

public class StudentControllerTests : TestBase
{
    private readonly StudentController _controller;
    private readonly Mock<ILogger<StudentController>> _mockLogger;

    public StudentControllerTests()
    {
        _mockLogger = new Mock<ILogger<StudentController>>();
        _controller = new StudentController(
            _mockStudentClient.Object,
            _mockLogger.Object
        );
        SetupControllerContext();
    }

    private void SetupControllerContext(string? userId = "teacher-123")
    {
        var claims = new List<Claim>();
        if (userId != null)
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
        };

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    [Fact]
    public async Task SetDefault_WithNoUserId_ShouldReturnUnauthorized()
    {
        // Arrange - no NameIdentifier claim
        SetupControllerContext(userId: null);
        var request = new SetDefaultStudentRequest { StudentId = "student-1" };

        // Act
        var result = await _controller.SetDefault(request, CancellationToken.None) as UnauthorizedResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task SetDefault_WithEmptyStudentId_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new SetDefaultStudentRequest { StudentId = "" };

        // Act
        var result = await _controller.SetDefault(request, CancellationToken.None) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task SetDefault_WithValidRequest_ShouldReturnSuccess()
    {
        // Arrange
        var request = new SetDefaultStudentRequest { StudentId = "student-1" };

        _mockStudentClient
            .Setup(c => c.SetDefaultStudentAsync(
                It.IsAny<StudentProto.SetDefaultStudentRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(new AsyncUnaryCall<StudentProto.BoolResponse>(
                Task.FromResult(new StudentProto.BoolResponse { Success = true }),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }));

        // Act
        var result = await _controller.SetDefault(request, CancellationToken.None) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(200);
    }

    [Fact]
    public async Task SetDefault_WithGrpcFailure_ShouldReturn502()
    {
        // Arrange
        var request = new SetDefaultStudentRequest { StudentId = "student-1" };

        _mockStudentClient
            .Setup(c => c.SetDefaultStudentAsync(
                It.IsAny<StudentProto.SetDefaultStudentRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        // Act
        var result = await _controller.SetDefault(request, CancellationToken.None) as StatusCodeResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(502);
    }
}
