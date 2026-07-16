using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Ruoyu.Study.MistakeBff.HttpClients;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

/// <summary>
/// UT for <c>SetDefaultStudentController</c> (P0). Covers the success / 400 / 401 /
/// 502 / business-failure paths of <c>POST api/student/set-default</c>.
/// </summary>
public class SetDefaultStudentControllerTests : TestBase
{
    public SetDefaultStudentControllerTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task WithValidRequest_ReturnsSuccess()
    {
        // Arrange
        SetupAuthenticatedClient();
        SetupSetDefaultStudentSuccess(new SetDefaultResult { Success = true, ErrorMessage = "" });

        // Act
        var response = await Client.PostAsJsonAsync("/api/student/set-default", new { studentId = "student-1" });

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.GetProperty("success").GetBoolean().Should().BeTrue();
        result.GetProperty("message").GetString().Should().Be("设置成功");
    }

    [Fact]
    public async Task WithMissingStudentId_ReturnsBadRequest()
    {
        // Arrange
        SetupAuthenticatedClient();

        // Act — request body without studentId
        var response = await Client.PostAsJsonAsync("/api/student/set-default", new { studentId = "" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.GetProperty("success").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task WithoutAuth_Returns401()
    {
        // Arrange — no Authorization header

        // Act
        var response = await Client.PostAsJsonAsync("/api/student/set-default", new { studentId = "student-1" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WithGrpcUnavailable_Returns502()
    {
        // Arrange
        SetupAuthenticatedClient();
        SetupSetDefaultStudentRpcException();

        // Act
        var response = await Client.PostAsJsonAsync("/api/student/set-default", new { studentId = "student-1" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task WithGrpcFailure_ReturnsFailureResponse()
    {
        // Arrange — gRPC returns Success=false with an error message
        SetupAuthenticatedClient();
        SetupSetDefaultStudentSuccess(new SetDefaultResult { Success = false, ErrorMessage = "学生不存在" });

        // Act
        var response = await Client.PostAsJsonAsync("/api/student/set-default", new { studentId = "student-1" });

        // Assert — 200 with success=false and the error message passthrough
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.GetProperty("success").GetBoolean().Should().BeFalse();
        result.GetProperty("message").GetString().Should().Be("学生不存在");
    }
}
