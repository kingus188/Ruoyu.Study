using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssistantWebApi.Models;
using Xunit;

namespace AssistantWebApi.Tests;

public class AdminControllerTests : TestBase
{
    public AdminControllerTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    // ===== GET /api/admin/assistants =====

    [Fact]
    public async Task GetAssistants_MissingAdminKey_ReturnsUnauthorized()
    {
        var response = await Client.GetAsync("/api/admin/assistants");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAssistants_Empty_ReturnsEmptyList()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.GetAsync("/api/admin/assistants");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
        Assert.Empty(result.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task GetAssistants_WithAssistants_ReturnsList()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistant("13800138000", [1, 2], "user1");
        GetDbService().AddAssistant("13800138001", [3], "user2");

        var response = await Client.GetAsync("/api/admin/assistants");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
        Assert.Equal(2, result.GetProperty("data").GetArrayLength());
    }

    // ===== POST /api/admin/assistants =====

    [Fact]
    public async Task AddAssistant_InvalidPhone_ReturnsBadRequest()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { phone = "123", subjects = new[] { 1 } };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AddAssistant_EmptySubjects_ReturnsBadRequest()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { phone = "13800138000", subjects = Array.Empty<int>() };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AddAssistant_InvalidSubject_ReturnsBadRequest()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { phone = "13800138000", subjects = new[] { 10 } };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AddAssistant_ExistingPhone_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistant("13800138000", [1]);

        var request = new { phone = "13800138000", subjects = new[] { 1 } };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task AddAssistant_Success_ReturnsCreated()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { phone = "13800138000", subjects = new[] { 1, 2 }, username = "test" };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
        Assert.True(result.TryGetProperty("data", out _));
    }

    // ===== POST /api/admin/assistants/by-user =====

    [Fact]
    public async Task AddAssistantByUserId_EmptyUserId_ReturnsBadRequest()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { userId = "", subjects = new[] { 1 } };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants/by-user", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AddAssistantByUserId_ExistingUserId_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);

        var request = new { userId = "user-1", subjects = new[] { 1 } };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants/by-user", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task AddAssistantByUserId_ExistingPhoneNoUserId_LinksAndReturns()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistant("13800138000", [1]);

        var request = new { userId = "user-1", phone = "13800138000", subjects = new[] { 1 } };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants/by-user", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task AddAssistantByUserId_ExistingPhoneWithUserId_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1], "13800138000");

        var request = new { userId = "user-2", phone = "13800138000", subjects = new[] { 1 } };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants/by-user", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task AddAssistantByUserId_Success_ReturnsCreated()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { userId = "user-1", phone = "13800138000", subjects = new[] { 1, 2 } };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants/by-user", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    // ===== DELETE /api/admin/assistants/by-user/{userId} =====

    [Fact]
    public async Task RemoveAssistantByUserId_NotExists_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.DeleteAsync("/api/admin/assistants/by-user/non-existent");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task RemoveAssistantByUserId_Exists_ReturnsSuccess()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);

        var response = await Client.DeleteAsync("/api/admin/assistants/by-user/user-1");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    // ===== DELETE /api/admin/assistants/{phone} =====

    [Fact]
    public async Task RemoveAssistant_NotExists_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.DeleteAsync("/api/admin/assistants/13800138000");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task RemoveAssistant_Exists_ReturnsSuccess()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistant("13800138000", [1]);

        var response = await Client.DeleteAsync("/api/admin/assistants/13800138000");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    // ===== GET /api/admin/identity-users =====

    [Fact]
    public async Task SearchIdentityUsers_Success_ReturnsList()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var searchResponse = new GatewaySearchResponse(
            new List<GatewayUserItem>
            {
                new("user-1", "user1", "13800138000", "User One", true)
            },
            1, 1, 20);
        SetupIdentityHttpSuccess(searchResponse);

        var response = await Client.GetAsync("/api/admin/identity-users?keyword=user");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
        Assert.Equal(1, result.GetProperty("data").GetArrayLength());
    }

    [Fact]
    public async Task SearchIdentityUsers_HttpFailure_ReturnsEmptyList()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        SetupIdentityHttpException(new HttpRequestException("Connection refused"));

        var response = await Client.GetAsync("/api/admin/identity-users?keyword=user");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
        Assert.Empty(result.GetProperty("data").EnumerateArray());
    }

    // ===== POST /api/admin/identity-users/{userId}/grant-assistant =====

    [Fact]
    public async Task GrantAssistant_EmptyUserId_ReturnsBadRequest()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { subjects = new[] { 1 } };
        var response = await Client.PostAsJsonAsync("/api/admin/identity-users/ /grant-assistant", request);
        // Space in URL is decoded to " " by routing; controller validates via IsNullOrWhiteSpace -> BadRequest
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GrantAssistant_EmptySubjects_ReturnsBadRequest()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { subjects = Array.Empty<int>() };
        var response = await Client.PostAsJsonAsync("/api/admin/identity-users/user-1/grant-assistant", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GrantAssistant_AlreadyAssistant_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);

        var request = new { subjects = new[] { 1 } };
        var response = await Client.PostAsJsonAsync("/api/admin/identity-users/user-1/grant-assistant", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task GrantAssistant_Success_ReturnsCreated()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var batchResponse = new List<GatewayUserItem>
        {
            new("user-1", "user1", "13800138000", "User One", true)
        };
        SetupIdentityHttpSuccess(batchResponse);

        var request = new { subjects = new[] { 1, 2 } };
        var response = await Client.PostAsJsonAsync("/api/admin/identity-users/user-1/grant-assistant", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    // ===== POST /api/admin/identity-users/{userId}/revoke-assistant =====

    [Fact]
    public async Task RevokeAssistant_NotExists_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.PostAsJsonAsync("/api/admin/identity-users/non-existent/revoke-assistant", (object?)null);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task RevokeAssistant_Exists_ReturnsSuccess()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);

        var response = await Client.PostAsJsonAsync("/api/admin/identity-users/user-1/revoke-assistant", (object?)null);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    // ===== GET /api/admin/assistants/{userId}/subjects =====

    [Fact]
    public async Task GetAssistantSubjects_ReturnsSubjects()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1, 3]);

        var response = await Client.GetAsync("/api/admin/assistants/user-1/subjects");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
        var subjects = result.GetProperty("data").EnumerateArray().Select(s => s.GetInt32()).ToList();
        Assert.Equal(2, subjects.Count);
        Assert.Contains(1, subjects);
        Assert.Contains(3, subjects);
    }

    // ===== PUT /api/admin/assistants/{userId}/subjects =====

    [Fact]
    public async Task SetAssistantSubjects_EmptySubjects_ReturnsBadRequest()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { subjects = Array.Empty<int>() };
        var response = await Client.PutAsJsonAsync("/api/admin/assistants/user-1/subjects", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SetAssistantSubjects_InvalidSubject_ReturnsBadRequest()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { subjects = new[] { 10 } };
        var response = await Client.PutAsJsonAsync("/api/admin/assistants/user-1/subjects", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SetAssistantSubjects_NotFound_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { subjects = new[] { 1 } };
        var response = await Client.PutAsJsonAsync("/api/admin/assistants/non-existent/subjects", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task SetAssistantSubjects_Success_ReturnsUpdated()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1, 2]);

        var request = new { subjects = new[] { 2, 3 } };
        var response = await Client.PutAsJsonAsync("/api/admin/assistants/user-1/subjects", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    // ===== POST /api/admin/assistants/{userId}/subjects/{subject} =====

    [Fact]
    public async Task AddAssistantSubject_InvalidSubject_ReturnsBadRequest()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.PostAsync("/api/admin/assistants/user-1/subjects/10", null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AddAssistantSubject_NotFound_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.PostAsync("/api/admin/assistants/non-existent/subjects/1", null);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task AddAssistantSubject_AlreadyExists_ReturnsExisting()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);

        var response = await Client.PostAsync("/api/admin/assistants/user-1/subjects/1", null);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task AddAssistantSubject_Success_ReturnsUpdated()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);

        var response = await Client.PostAsync("/api/admin/assistants/user-1/subjects/2", null);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    // ===== DELETE /api/admin/assistants/{userId}/subjects/{subject} =====

    [Fact]
    public async Task RemoveAssistantSubject_NotFound_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.DeleteAsync("/api/admin/assistants/non-existent/subjects/1");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task RemoveAssistantSubject_Success_ReturnsUpdated()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1, 2]);

        var response = await Client.DeleteAsync("/api/admin/assistants/user-1/subjects/1");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    // ===== GET /api/admin/available-subjects =====

    [Fact]
    public async Task GetAvailableSubjects_ReturnsNineSubjects()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.GetAsync("/api/admin/available-subjects");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
        Assert.Equal(9, result.GetProperty("data").GetArrayLength());
    }

    [Fact]
    public async Task GetAvailableSubjects_MissingAdminKey_ReturnsUnauthorized()
    {
        var response = await Client.GetAsync("/api/admin/available-subjects");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ===== GET /api/admin/assistants/{userId}/students =====

    [Fact]
    public async Task GetAssistantStudents_NotFound_ReturnsEmptyList()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.GetAsync("/api/admin/assistants/non-existent/students");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
        Assert.Empty(result.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task GetAssistantStudents_WithStudents_ReturnsIds()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);
        GetDbService().AddStudentByUserId("user-1", "student-a");
        GetDbService().AddStudentByUserId("user-1", "student-b");

        var response = await Client.GetAsync("/api/admin/assistants/user-1/students");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
        Assert.Equal(2, result.GetProperty("data").GetArrayLength());
    }

    // ===== POST /api/admin/assistants/{userId}/students/{studentId} =====

    [Fact]
    public async Task AddAssistantStudent_AssistantNotFound_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.PostAsJsonAsync("/api/admin/assistants/non-existent/students/student-a", (object?)null);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task AddAssistantStudent_Success_ReturnsSuccess()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);

        var response = await Client.PostAsJsonAsync("/api/admin/assistants/user-1/students/student-a", (object?)null);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task AddAssistantStudent_AlreadyLinked_ReturnsSuccess()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);
        GetDbService().AddStudentByUserId("user-1", "student-a");

        var response = await Client.PostAsJsonAsync("/api/admin/assistants/user-1/students/student-a", (object?)null);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    // ===== DELETE /api/admin/assistants/{userId}/students/{studentId} =====

    [Fact]
    public async Task RemoveAssistantStudent_AssistantNotFound_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var response = await Client.DeleteAsync("/api/admin/assistants/non-existent/students/student-a");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task RemoveAssistantStudent_Success_ReturnsSuccess()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);
        GetDbService().AddStudentByUserId("user-1", "student-a");

        var response = await Client.DeleteAsync("/api/admin/assistants/user-1/students/student-a");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    // ===== POST /api/admin/assistants/{userId}/students (set) =====

    [Fact]
    public async Task SetAssistantStudents_AssistantNotFound_ReturnsFailure()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        var request = new { studentIds = new[] { "student-a" } };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants/non-existent/students", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task SetAssistantStudents_Success_ReplacesStudents()
    {
        SetupAuthenticatedClient(roles: new[] { "admin" });
        GetDbService().AddAssistantByUserId("user-1", [1]);
        GetDbService().AddStudentByUserId("user-1", "student-old");

        var request = new { studentIds = new[] { "student-a", "student-b" } };
        var response = await Client.PostAsJsonAsync("/api/admin/assistants/user-1/students", request);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("success").GetBoolean());

        // Verify the old student is replaced
        var students = GetDbService().GetStudentsByUserId("user-1");
        Assert.Equal(2, students.Count);
        Assert.Contains("student-a", students);
        Assert.Contains("student-b", students);
    }
}
