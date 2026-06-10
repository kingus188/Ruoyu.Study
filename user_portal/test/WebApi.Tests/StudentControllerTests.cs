using System.Net.Http.Json;
using FluentAssertions;
using Grpc.Core;
using Moq;
using Ruoyu.Study.Student.Contract.Protos;
using WebApi.Models;
using Xunit;

namespace WebApi.Tests;

public class StudentControllerTests : TestBase
{
    public StudentControllerTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task SetDefault_WithValidData_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new Ruoyu.Study.Student.Contract.Protos.BoolResponse
        {
            Success = true
        };

        Factory.MockStudentManagementClient
            .Setup(x => x.SetDefaultStudentAsync(
                It.IsAny<Ruoyu.Study.Student.Contract.Protos.SetDefaultStudentRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        var request = new WebApi.Models.SetDefaultStudentRequest { StudentId = "student-1" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/student/set-default", request);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        result.GetProperty("success").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task SetDefault_WithoutStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        var request = new WebApi.Models.SetDefaultStudentRequest { StudentId = "" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/student/set-default", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SetDefault_WithoutAuth_ReturnsUnauthorized()
    {
        // Arrange - no auth setup
        var request = new WebApi.Models.SetDefaultStudentRequest { StudentId = "student-1" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/student/set-default", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SetDefault_ServiceUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();

        Factory.MockStudentManagementClient
            .Setup(x => x.SetDefaultStudentAsync(
                It.IsAny<Ruoyu.Study.Student.Contract.Protos.SetDefaultStudentRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));

        var request = new WebApi.Models.SetDefaultStudentRequest { StudentId = "student-1" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/student/set-default", request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task SetDefault_ServiceReturnsFailure_ReturnsErrorMessage()
    {
        // Arrange
        SetupAuthenticatedClient();

        var grpcResponse = new Ruoyu.Study.Student.Contract.Protos.BoolResponse
        {
            Success = false,
            ErrorMessage = "学生不属于该用户"
        };

        Factory.MockStudentManagementClient
            .Setup(x => x.SetDefaultStudentAsync(
                It.IsAny<Ruoyu.Study.Student.Contract.Protos.SetDefaultStudentRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(grpcResponse));

        var request = new WebApi.Models.SetDefaultStudentRequest { StudentId = "student-other" };

        // Act
        var response = await Client.PostAsJsonAsync("/api/student/set-default", request);

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        result.GetProperty("success").GetBoolean().Should().BeFalse();
    }
}
