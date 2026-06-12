using FluentAssertions;
using Grpc.Core;
using Moq;
using Ruoyu.Study.Student.Contract.Protos;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace WebApi.Tests;

public class StudentControllerTests : TestBase
{
    public StudentControllerTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task SetDefault_WithValidData_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new BoolResponse { Success = true };

        Factory.MockStudentManagementClient
            .Setup(c => c.SetDefaultStudentAsync(
                It.IsAny<SetDefaultStudentRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1" }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/student/set-default", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("设置成功");
    }

    [Fact]
    public async Task SetDefault_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();
        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "" }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/student/set-default", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SetDefault_WithoutAuth_ReturnsUnauthorized()
    {
        // Arrange - no auth setup
        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1" }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/student/set-default", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SetDefault_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        Factory.MockStudentManagementClient
            .Setup(c => c.SetDefaultStudentAsync(
                It.IsAny<SetDefaultStudentRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1" }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/student/set-default", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task SetDefault_ServiceReturnsFailure_ReturnsErrorMessage()
    {
        // Arrange
        SetupAuthenticatedClient();
        var mockResponse = new BoolResponse { Success = false, ErrorMessage = "学生不存在" };

        Factory.MockStudentManagementClient
            .Setup(c => c.SetDefaultStudentAsync(
                It.IsAny<SetDefaultStudentRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(mockResponse));

        var content = new StringContent(
            JsonSerializer.Serialize(new { studentId = "student-1" }),
            Encoding.UTF8,
            "application/json");

        // Act
        var response = await Client.PostAsync("/api/student/set-default", content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("学生不存在");
    }
}
