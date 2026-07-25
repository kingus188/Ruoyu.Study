using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Moq;
using System.Net;
using System.Text.Json;
using TeacherWebApi.Controllers;
using TeacherWebApi.Database;
using TeacherWebApi.Database.Entity;
using TeacherWebApi.Models;
using Ruoyu.Study.MistakeBff.HttpClients;
using Xunit;

namespace TeacherWebApi.Tests;

public class AdminControllerTests : TestBase
{
    private readonly AdminController _controller;
    private readonly Mock<IHttpClientFactory> _mockHttpClientFactory;
    private readonly Mock<ILogger<AdminController>> _mockAdminLogger;

    public AdminControllerTests()
    {
        _mockHttpClientFactory = new Mock<IHttpClientFactory>();
        _mockAdminLogger = new Mock<ILogger<AdminController>>();

        _controller = new AdminController(
            _mockTeacherDbService.Object,
            _mockHttpClientFactory.Object,
            _mockConfiguration.Object,
            _mockAdminLogger.Object,
            _mockStudentClient.Object
        );

        // Set up HttpContext with an authenticated admin user (role:admin).
        // Admin endpoints now require JWT with the admin role, validated by the
        // JwtBearer handler at runtime. Tests mock the authenticated principal directly.
        SetupAdminControllerContext();
    }

    private void SetupAdminControllerContext()
    {
        var claims = new List<System.Security.Claims.Claim>
        {
            new(System.Security.Claims.ClaimTypes.NameIdentifier, "admin-user-id"),
            new(System.Security.Claims.ClaimTypes.Role, "admin"),
            new("role", "admin")
        };
        var identity = new System.Security.Claims.ClaimsIdentity(claims, "TestAuth");
        var principal = new System.Security.Claims.ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext
        {
            User = principal
        };
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    #region TeacherManagement

    [Fact]
    public void GetTeachers_WithValidAdminKey_ShouldReturnTeachers()
    {
        // Arrange
        var teachers = new List<TeacherAccount>
        {
            new TeacherAccount
            {
                Id = 1, Phone = "13800138001", Username = "Teacher1", UserId = "user1",
                Subjects = new List<TeacherSubject> { new() { Subject = 1 } },
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            }
        };
        _mockTeacherDbService.Setup(s => s.GetAllTeachers()).Returns(teachers);

        // Act
        var result = _controller.GetTeachers() as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public void AddTeacher_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var request = new AddTeacherRequest
        {
            Phone = "13800138001",
            Username = "TestTeacher",
            Subjects = new List<int> { 1, 2 }
        };
        var teacher = new TeacherAccount
        {
            Id = 1, Phone = request.Phone, Username = request.Username,
            Subjects = request.Subjects.Select(s => new TeacherSubject { Subject = s }).ToList(),
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };

        _mockTeacherDbService.Setup(s => s.GetByPhone(request.Phone)).Returns((TeacherAccount?)null);
        _mockTeacherDbService.Setup(s => s.AddTeacher(request.Phone, request.Subjects, request.Username)).Returns(teacher);

        // Act
        var result = _controller.AddTeacher(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public void AddTeacher_WithDuplicatePhone_ShouldReturnError()
    {
        // Arrange
        var request = new AddTeacherRequest
        {
            Phone = "13800138001",
            Username = "TestTeacher",
            Subjects = new List<int> { 1 }
        };
        var existing = new TeacherAccount
        {
            Id = 1, Phone = request.Phone, Username = "Existing"
        };
        _mockTeacherDbService.Setup(s => s.GetByPhone(request.Phone)).Returns(existing);

        // Act
        var result = _controller.AddTeacher(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeFalse();
    }

    [Fact]
    public void AddTeacher_WithInvalidSubject_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new AddTeacherRequest
        {
            Phone = "13800138001",
            Username = "TestTeacher",
            Subjects = new List<int> { 99 }
        };

        // Act
        var result = _controller.AddTeacher(request) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(400);
    }

    [Fact]
    public void AddTeacher_WithInvalidPhone_ShouldReturnBadRequest()
    {
        // Arrange
        var request = new AddTeacherRequest
        {
            Phone = "123",
            Username = "TestTeacher",
            Subjects = new List<int> { 1 }
        };

        // Act
        var result = _controller.AddTeacher(request) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(400);
    }

    [Fact]
    public void RemoveTeacher_WithExistingPhone_ShouldReturnSuccess()
    {
        // Arrange
        var phone = "13800138001";
        _mockTeacherDbService.Setup(s => s.RemoveTeacher(phone)).Returns(true);

        // Act
        var result = _controller.RemoveTeacher(phone) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public void RemoveTeacher_WithNonExistingPhone_ShouldReturnError()
    {
        // Arrange
        var phone = "13800138999";
        _mockTeacherDbService.Setup(s => s.RemoveTeacher(phone)).Returns(false);

        // Act
        var result = _controller.RemoveTeacher(phone) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeFalse();
    }

    [Fact]
    public void AddTeacherByUserId_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var request = new AddTeacherByUserIdRequest
        {
            UserId = "user123",
            Phone = "13800138001",
            Username = "TestTeacher",
            Subjects = new List<int> { 1, 2 }
        };
        var teacher = new TeacherAccount
        {
            Id = 1, UserId = request.UserId, Phone = request.Phone!, Username = request.Username,
            Subjects = request.Subjects.Select(s => new TeacherSubject { Subject = s }).ToList(),
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };

        _mockTeacherDbService.Setup(s => s.GetByUserId(request.UserId)).Returns((TeacherAccount?)null);
        _mockTeacherDbService.Setup(s => s.GetByPhone(request.Phone!)).Returns((TeacherAccount?)null);
        _mockTeacherDbService.Setup(s => s.AddTeacherByUserId(request.UserId, request.Subjects, request.Phone, request.Username)).Returns(teacher);

        // Act
        var result = _controller.AddTeacherByUserId(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public void AddTeacherByUserId_WithDuplicateUserId_ShouldReturnError()
    {
        // Arrange
        var request = new AddTeacherByUserIdRequest
        {
            UserId = "user123",
            Subjects = new List<int> { 1 }
        };
        var existing = new TeacherAccount { Id = 1, UserId = request.UserId };
        _mockTeacherDbService.Setup(s => s.GetByUserId(request.UserId)).Returns(existing);

        // Act
        var result = _controller.AddTeacherByUserId(request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeFalse();
    }

    [Fact]
    public void RemoveTeacherByUserId_WithExistingUserId_ShouldReturnSuccess()
    {
        // Arrange
        var userId = "user123";
        _mockTeacherDbService.Setup(s => s.RemoveTeacherByUserId(userId)).Returns(true);

        // Act
        var result = _controller.RemoveTeacherByUserId(userId) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    #endregion

    #region SubjectManagement

    [Fact]
    public void GetTeacherSubjects_WithValidAdminKey_ShouldReturnSubjects()
    {
        // Arrange
        var userId = "user123";
        var subjects = new List<int> { 1, 2, 3 };
        _mockTeacherDbService.Setup(s => s.GetSubjectsByUserId(userId)).Returns(subjects);

        // Act
        var result = _controller.GetTeacherSubjects(userId) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public void SetTeacherSubjects_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var userId = "user123";
        var request = new SetSubjectsRequest { Subjects = new List<int> { 1, 2 } };
        var account = new TeacherAccount
        {
            Id = 1, UserId = userId,
            Subjects = request.Subjects.Select(s => new TeacherSubject { Subject = s }).ToList()
        };
        _mockTeacherDbService.Setup(s => s.SetSubjectsByUserId(userId, request.Subjects)).Returns(account);

        // Act
        var result = _controller.SetTeacherSubjects(userId, request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public void SetTeacherSubjects_WithInvalidSubject_ShouldReturnBadRequest()
    {
        // Arrange
        var userId = "user123";
        var request = new SetSubjectsRequest { Subjects = new List<int> { 99 } };

        // Act
        var result = _controller.SetTeacherSubjects(userId, request) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(400);
    }

    [Fact]
    public void SetTeacherSubjects_WithEmptySubjects_ShouldReturnBadRequest()
    {
        // Arrange
        var userId = "user123";
        var request = new SetSubjectsRequest { Subjects = new List<int>() };

        // Act
        var result = _controller.SetTeacherSubjects(userId, request) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(400);
    }

    [Fact]
    public void AddTeacherSubject_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var userId = "user123";
        var subject = 3;
        var account = new TeacherAccount
        {
            Id = 1, UserId = userId,
            Subjects = new List<TeacherSubject>
            {
                new() { Subject = 1 },
                new() { Subject = 3 }
            }
        };
        _mockTeacherDbService.Setup(s => s.AddSubjectByUserId(userId, subject)).Returns(account);

        // Act
        var result = _controller.AddTeacherSubject(userId, subject) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public void AddTeacherSubject_WithInvalidSubject_ShouldReturnBadRequest()
    {
        // Arrange
        var userId = "user123";
        var subject = 99;

        // Act
        var result = _controller.AddTeacherSubject(userId, subject) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(400);
    }

    [Fact]
    public void RemoveTeacherSubject_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var userId = "user123";
        var subject = 1;
        var account = new TeacherAccount
        {
            Id = 1, UserId = userId,
            Subjects = new List<TeacherSubject>()
        };
        _mockTeacherDbService.Setup(s => s.RemoveSubjectByUserId(userId, subject)).Returns(account);

        // Act
        var result = _controller.RemoveTeacherSubject(userId, subject) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public void GetAvailableSubjects_ShouldReturnAllSubjects()
    {
        // Act
        var result = _controller.GetAvailableSubjects() as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    #endregion

    #region IdentityUserManagement

    [Fact]
    public async Task SearchIdentityUsers_WithValidAdminKey_ShouldReturnUsers()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["IdentityService:Authority"]).Returns("https://identity.test");
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");

        var gatewayResponse = new GatewaySearchResponse(
            new List<GatewayUserItem>
            {
                new("user1", "username1", "13800138001", "Display1", true)
            },
            Total: 1, Page: 1, PageSize: 20
        );

        var json = JsonSerializer.Serialize(gatewayResponse);
        var httpResponse = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };

        var mockHandler = new MockHttpMessageHandler(httpResponse);
        var httpClient = new HttpClient(mockHandler);
        _mockHttpClientFactory.Setup(f => f.CreateClient("IdentityService")).Returns(httpClient);

        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId("user1")).Returns(true);

        // Act
        var result = await _controller.SearchIdentityUsers("test", 1, 20) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public async Task SearchIdentityUsers_WithUnconfiguredIdentity_ShouldReturnEmpty()
    {
        // Arrange - Identity service not configured (empty strings)
        _mockConfiguration.Setup(c => c["IdentityService:Authority"]).Returns("");
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("");

        // Act
        var result = await _controller.SearchIdentityUsers("test", 1, 20) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public async Task GrantTeacherRole_WithValidData_ShouldReturnSuccess()
    {
        // Arrange
        var userId = "user123";
        var request = new GrantTeacherRequest { Subjects = new List<int> { 1, 2 } };

        _mockConfiguration.Setup(c => c["IdentityService:Authority"]).Returns("https://identity.test");
        _mockConfiguration.Setup(c => c["IdentityService:AppId"]).Returns("test-app-id");
        _mockConfiguration.Setup(c => c["IdentityService:AppSecret"]).Returns("test-app-secret");

        var batchResponse = new List<GatewayUserItem>
        {
            new(userId, "username1", "13800138001", "Display1", true)
        };

        var json = JsonSerializer.Serialize(batchResponse);
        var httpResponse = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };

        var mockHandler = new MockHttpMessageHandler(httpResponse);
        var httpClient = new HttpClient(mockHandler);
        _mockHttpClientFactory.Setup(f => f.CreateClient("IdentityService")).Returns(httpClient);

        _mockTeacherDbService.Setup(s => s.GetByUserId(userId)).Returns((TeacherAccount?)null);

        var teacher = new TeacherAccount
        {
            Id = 1, UserId = userId, Phone = "13800138001", Username = "Display1",
            Subjects = request.Subjects.Select(s => new TeacherSubject { Subject = s }).ToList()
        };
        _mockTeacherDbService.Setup(s => s.AddTeacherByUserId(userId, request.Subjects, "13800138001", "Display1")).Returns(teacher);

        // Act
        var result = await _controller.GrantTeacherRole(userId, request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public async Task GrantTeacherRole_WithEmptySubjects_ShouldReturnBadRequest()
    {
        // Arrange
        var userId = "user123";
        var request = new GrantTeacherRequest { Subjects = new List<int>() };

        // Act
        var result = await _controller.GrantTeacherRole(userId, request) as BadRequestObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task GrantTeacherRole_WithAlreadyTeacher_ShouldReturnError()
    {
        // Arrange
        var userId = "user123";
        var request = new GrantTeacherRequest { Subjects = new List<int> { 1 } };
        var existing = new TeacherAccount { Id = 1, UserId = userId };
        _mockTeacherDbService.Setup(s => s.GetByUserId(userId)).Returns(existing);

        // Act
        var result = await _controller.GrantTeacherRole(userId, request) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeFalse();
    }

    [Fact]
    public void RevokeTeacherRole_WithExistingTeacher_ShouldReturnSuccess()
    {
        // Arrange
        var userId = "user123";
        _mockTeacherDbService.Setup(s => s.RemoveTeacherByUserId(userId)).Returns(true);

        // Act
        var result = _controller.RevokeTeacherRole(userId) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
    }

    [Fact]
    public void RevokeTeacherRole_WithNonTeacher_ShouldReturnError()
    {
        // Arrange
        var userId = "nonteacher";
        _mockTeacherDbService.Setup(s => s.RemoveTeacherByUserId(userId)).Returns(false);

        // Act
        var result = _controller.RevokeTeacherRole(userId) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeFalse();
    }

    #endregion

    #region StudentAssociations

    [Fact]
    public async Task GetTeacherStudents_NotATeacher_ShouldReturnFailure()
    {
        // Arrange
        var userId = "nonteacher";
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId(userId)).Returns(false);

        // Act
        var result = await _controller.GetTeacherStudents(userId) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeFalse();
    }

    [Fact]
    public async Task GetTeacherStudents_HappyPath_ShouldReturnStudentList()
    {
        // Arrange
        var userId = "user123";
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId(userId)).Returns(true);
        var studentsResult = new StudentsByAccountResult
        {
            Students = new List<StudentInfoDto>
            {
                new() { Id = "student1" },
                new() { Id = "student2" }
            }
        };
        _mockStudentClient.Setup(s => s.GetStudentsByIdentityAccountIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(studentsResult);

        // Act
        var result = await _controller.GetTeacherStudents(userId) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
        _mockStudentClient.Verify(s => s.GetStudentsByIdentityAccountIdAsync(userId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddTeacherStudent_NotATeacher_ShouldReturnFailure()
    {
        // Arrange
        var userId = "nonteacher";
        var studentId = "student1";
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId(userId)).Returns(false);

        // Act
        var result = await _controller.AddTeacherStudent(userId, studentId) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeFalse();
        _mockStudentClient.Verify(s => s.LinkIdentityAccountToStudentAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AddTeacherStudent_HappyPath_ShouldLinkAndReturnSuccess()
    {
        // Arrange
        var userId = "user123";
        var studentId = "student1";
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId(userId)).Returns(true);
        _mockStudentClient.Setup(s => s.LinkIdentityAccountToStudentAsync(studentId, userId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _controller.AddTeacherStudent(userId, studentId) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
        _mockStudentClient.Verify(s => s.LinkIdentityAccountToStudentAsync(studentId, userId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RemoveTeacherStudent_NotATeacher_ShouldReturnFailure()
    {
        // Arrange
        var userId = "nonteacher";
        var studentId = "student1";
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId(userId)).Returns(false);

        // Act
        var result = await _controller.RemoveTeacherStudent(userId, studentId) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeFalse();
        _mockStudentClient.Verify(s => s.UnlinkIdentityAccountFromStudentAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveTeacherStudent_HappyPath_ShouldUnlinkAndReturnSuccess()
    {
        // Arrange
        var userId = "user123";
        var studentId = "student1";
        _mockTeacherDbService.Setup(s => s.IsTeacherByUserId(userId)).Returns(true);
        _mockStudentClient.Setup(s => s.UnlinkIdentityAccountFromStudentAsync(studentId, userId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _controller.RemoveTeacherStudent(userId, studentId) as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);
        dynamic data = result.Value!;
        ((bool)data.GetType().GetProperty("success")!.GetValue(data)!).Should().BeTrue();
        _mockStudentClient.Verify(s => s.UnlinkIdentityAccountFromStudentAsync(studentId, userId, It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    /// <summary>
    /// Helper HttpMessageHandler to mock HTTP responses for IHttpClientFactory
    /// </summary>
    private class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response;

        public MockHttpMessageHandler(HttpResponseMessage response)
        {
            _response = response;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_response);
        }
    }
}
