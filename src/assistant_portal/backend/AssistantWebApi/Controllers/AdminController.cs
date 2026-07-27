using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AssistantWebApi.Database;
using AssistantWebApi.Models;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;

namespace AssistantWebApi.Controllers;

[Route("api/admin")]
[ApiController]
[Authorize(Roles = "admin")]
public class AdminController : ControllerBase
{
    private readonly AssistantDbService _assistantDb;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AdminController> _logger;
    private readonly IStudentHttpClient _studentClient;

    public AdminController(
        AssistantDbService assistantDb,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AdminController> logger,
        IStudentHttpClient studentClient)
    {
        _assistantDb = assistantDb;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
        _studentClient = studentClient;
    }

    [HttpGet("assistants")]
    public IActionResult GetAssistants()
    {
        var assistants = _assistantDb.GetAllAssistants();
        return Ok(new { success = true, data = assistants.Select(t => new {
            t.Id,
            t.UserId,
            t.Phone,
            t.Username,
            t.IsActive,
            subjects = t.Subjects.Select(s => s.Subject).ToList(),
            t.CreatedAt,
            t.UpdatedAt,
        }) });
    }

    [HttpPost("assistants")]
    public IActionResult AddAssistant([FromBody] AddAssistantRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length != 11)
        {
            return BadRequest(new { success = false, message = "Invalid phone number format" });
        }

        if (request.Subjects.Count == 0)
        {
            return BadRequest(new { success = false, message = "At least one subject is required" });
        }

        foreach (var s in request.Subjects)
        {
            if (s < 1 || s > 9)
            {
                return BadRequest(new { success = false, message = $"Invalid subject value: {s} (must be 1-9)" });
            }
        }

        var existing = _assistantDb.GetByPhone(request.Phone);
        if (existing != null)
        {
            return Ok(new { success = false, message = "Phone number is already an assistant account", data = existing });
        }

        var assistant = _assistantDb.AddAssistant(request.Phone, request.Subjects, request.Username);
        _logger.LogInformation("Assistant added: Phone={Phone}, Username={Username}, Subjects={Subjects}", request.Phone, request.Username, string.Join(",", request.Subjects));

        return Ok(new { success = true, data = assistant });
    }

    [HttpPost("assistants/by-user")]
    public IActionResult AddAssistantByUserId([FromBody] AddAssistantByUserIdRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
        {
            return BadRequest(new { success = false, message = "UserId is required" });
        }

        if (request.Subjects.Count == 0)
        {
            return BadRequest(new { success = false, message = "At least one subject is required" });
        }

        foreach (var s in request.Subjects)
        {
            if (s < 1 || s > 9)
            {
                return BadRequest(new { success = false, message = $"Invalid subject value: {s} (must be 1-9)" });
            }
        }

        var existing = _assistantDb.GetByUserId(request.UserId);
        if (existing != null)
        {
            return Ok(new { success = false, message = "User is already an assistant account", data = existing });
        }

        if (!string.IsNullOrWhiteSpace(request.Phone))
        {
            var existingByPhone = _assistantDb.GetByPhone(request.Phone);
            if (existingByPhone != null)
            {
                if (string.IsNullOrWhiteSpace(existingByPhone.UserId))
                {
                    _assistantDb.UpdateUserId(request.Phone, request.UserId);
                    existingByPhone.UserId = request.UserId;
                    return Ok(new { success = true, data = existingByPhone, message = "Linked existing phone record to userId" });
                }
                return Ok(new { success = false, message = "Phone number is already bound to another assistant account", data = existingByPhone });
            }
        }

        var assistant = _assistantDb.AddAssistantByUserId(request.UserId, request.Subjects, request.Phone, request.Username);
        _logger.LogInformation("Assistant added by userId: UserId={UserId}, Phone={Phone}, Username={Username}, Subjects={Subjects}", request.UserId, request.Phone, request.Username, string.Join(",", request.Subjects));

        return Ok(new { success = true, data = assistant });
    }

    [HttpDelete("assistants/by-user/{userId}")]
    public IActionResult RemoveAssistantByUserId(string userId)
    {
        var removed = _assistantDb.RemoveAssistantByUserId(userId);
        if (!removed)
        {
            return Ok(new { success = false, message = "User is not an assistant account" });
        }

        _logger.LogInformation("Assistant removed: UserId={UserId}", userId);
        return Ok(new { success = true });
    }

    [HttpDelete("assistants/{phone}")]
    public IActionResult RemoveAssistant(string phone)
    {
        var removed = _assistantDb.RemoveAssistant(phone);
        if (!removed)
        {
            return Ok(new { success = false, message = "Phone number is not an assistant account" });
        }

        _logger.LogInformation("Assistant removed: Phone={Phone}", phone);
        return Ok(new { success = true });
    }

    [HttpGet("identity-users")]
    public async Task<IActionResult> SearchIdentityUsers([FromQuery] string? keyword, [FromQuery] int? page, [FromQuery] int? pageSize)
    {
        var gatewayAddress = _configuration["IdentityService:Authority"];
        var gatewayAppId = _configuration["IdentityService:AppId"];
        var gatewayAppSecret = _configuration["IdentityService:AppSecret"];

        if (string.IsNullOrWhiteSpace(gatewayAddress) || string.IsNullOrWhiteSpace(gatewayAppId) || string.IsNullOrWhiteSpace(gatewayAppSecret))
        {
            return Ok(new { success = true, data = new List<IdentityUserItem>(), total = 0, message = "Identity service not configured" });
        }

        try
        {
            var client = _httpClientFactory.CreateClient("IdentityService");
            var normalizedPage = page.GetValueOrDefault(1) < 1 ? 1 : page.GetValueOrDefault(1);
            var normalizedPageSize = Math.Clamp(pageSize.GetValueOrDefault(20), 1, 100);

            var url = $"{gatewayAddress.TrimEnd('/')}/api/gateway/users/search?username={Uri.EscapeDataString(keyword ?? "")}&page={normalizedPage}&pageSize={normalizedPageSize}";

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("X-Admin-AppId", gatewayAppId);
            request.Headers.Add("X-Admin-AppSecret", gatewayAppSecret);

            var response = await client.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Identity gateway search failed: {StatusCode}", response.StatusCode);
                return Ok(new { success = true, data = new List<IdentityUserItem>(), total = 0, message = "Identity service unavailable" });
            }

            var gatewayResult = await response.Content.ReadFromJsonAsync<GatewaySearchResponse>();
            if (gatewayResult == null)
            {
                return Ok(new { success = true, data = new List<IdentityUserItem>(), total = 0 });
            }

            var users = gatewayResult.Items?.Select(u =>
            {
                var isAssistant = _assistantDb.IsAssistantByUserId(u.UserId);
                return new IdentityUserItem(
                    u.UserId,
                    u.Username,
                    u.Phone,
                    u.DisplayName,
                    u.IsActive,
                    isAssistant);
            }).ToList() ?? [];

            return Ok(new { success = true, data = users, total = gatewayResult.Total, page = gatewayResult.Page, pageSize = gatewayResult.PageSize });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to search identity users");
            return Ok(new { success = true, data = new List<IdentityUserItem>(), total = 0, message = "Identity service unavailable" });
        }
    }

    [HttpPost("identity-users/{userId}/grant-assistant")]
    public async Task<IActionResult> GrantAssistantRole(string userId, [FromBody] GrantAssistantRequest? request)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return BadRequest(new { success = false, message = "UserId is required" });
        }

        var subjects = request?.Subjects ?? new List<int>();
        if (subjects.Count == 0)
        {
            return BadRequest(new { success = false, message = "At least one subject is required" });
        }

        foreach (var s in subjects)
        {
            if (s < 1 || s > 9)
            {
                return BadRequest(new { success = false, message = $"Invalid subject value: {s} (must be 1-9)" });
            }
        }

        var existing = _assistantDb.GetByUserId(userId);
        if (existing != null)
        {
            return Ok(new { success = false, message = "User is already an assistant", data = existing });
        }

        string? phone = null;
        string? displayName = null;

        var gatewayAddress = _configuration["IdentityService:Authority"];
        var gatewayAppId = _configuration["IdentityService:AppId"];
        var gatewayAppSecret = _configuration["IdentityService:AppSecret"];

        if (!string.IsNullOrWhiteSpace(gatewayAddress) && !string.IsNullOrWhiteSpace(gatewayAppId) && !string.IsNullOrWhiteSpace(gatewayAppSecret))
        {
            try
            {
                var client = _httpClientFactory.CreateClient("IdentityService");
                var url = $"{gatewayAddress.TrimEnd('/')}/api/gateway/users/batch";
                var batchRequest = new HttpRequestMessage(HttpMethod.Post, url);
                batchRequest.Headers.Add("X-Admin-AppId", gatewayAppId);
                batchRequest.Headers.Add("X-Admin-AppSecret", gatewayAppSecret);
                batchRequest.Content = JsonContent.Create(new List<string> { userId });

                var response = await client.SendAsync(batchRequest);
                if (response.IsSuccessStatusCode)
                {
                    var batchResult = await response.Content.ReadFromJsonAsync<List<GatewayUserItem>>();
                    var userInfo = batchResult?.FirstOrDefault();
                    if (userInfo != null)
                    {
                        phone = userInfo.Phone;
                        displayName = userInfo.DisplayName;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch user info from Identity for UserId={UserId}", userId);
            }
        }

        var assistant = _assistantDb.AddAssistantByUserId(userId, subjects, phone, displayName);
        _logger.LogInformation("Assistant granted: UserId={UserId}, Phone={Phone}, Subjects={Subjects}", userId, phone, string.Join(",", subjects));

        return Ok(new { success = true, data = assistant });
    }

    [HttpPost("identity-users/{userId}/revoke-assistant")]
    public IActionResult RevokeAssistantRole(string userId)
    {
        var removed = _assistantDb.RemoveAssistantByUserId(userId);
        if (!removed)
        {
            return Ok(new { success = false, message = "User is not an assistant" });
        }

        _logger.LogInformation("Assistant revoked: UserId={UserId}", userId);
        return Ok(new { success = true });
    }

    [HttpGet("assistants/{userId}/subjects")]
    public IActionResult GetAssistantSubjects(string userId)
    {
        var subjects = _assistantDb.GetSubjectsByUserId(userId);
        return Ok(new { success = true, data = subjects });
    }

    [HttpPut("assistants/{userId}/subjects")]
    public IActionResult SetAssistantSubjects(string userId, [FromBody] SetSubjectsRequest request)
    {
        if (request.Subjects.Count == 0)
        {
            return BadRequest(new { success = false, message = "At least one subject is required" });
        }

        foreach (var s in request.Subjects)
        {
            if (s < 1 || s > 9)
            {
                return BadRequest(new { success = false, message = $"Invalid subject value: {s} (must be 1-9)" });
            }
        }

        var account = _assistantDb.SetSubjectsByUserId(userId, request.Subjects);
        if (account == null)
        {
            return Ok(new { success = false, message = "Assistant not found" });
        }

        _logger.LogInformation("Assistant subjects updated: UserId={UserId}, Subjects={Subjects}", userId, string.Join(",", request.Subjects));
        return Ok(new { success = true, data = account });
    }

    [HttpPost("assistants/{userId}/subjects/{subject}")]
    public IActionResult AddAssistantSubject(string userId, int subject)
    {
        if (subject < 1 || subject > 9)
        {
            return BadRequest(new { success = false, message = "Invalid subject value (must be 1-9)" });
        }

        var account = _assistantDb.AddSubjectByUserId(userId, subject);
        if (account == null)
        {
            return Ok(new { success = false, message = "Assistant not found" });
        }

        _logger.LogInformation("Assistant subject added: UserId={UserId}, Subject={Subject}", userId, subject);
        return Ok(new { success = true, data = account });
    }

    [HttpDelete("assistants/{userId}/subjects/{subject}")]
    public IActionResult RemoveAssistantSubject(string userId, int subject)
    {
        var account = _assistantDb.RemoveSubjectByUserId(userId, subject);
        if (account == null)
        {
            return Ok(new { success = false, message = "Assistant not found" });
        }

        _logger.LogInformation("Assistant subject removed: UserId={UserId}, Subject={Subject}", userId, subject);
        return Ok(new { success = true, data = account });
    }

    [HttpGet("available-subjects")]
    public IActionResult GetAvailableSubjects()
    {
        var subjects = new[]
        {
            new { value = 1, name = "语文" },
            new { value = 2, name = "数学" },
            new { value = 3, name = "英语" },
            new { value = 4, name = "物理" },
            new { value = 5, name = "化学" },
            new { value = 6, name = "生物" },
            new { value = 7, name = "历史" },
            new { value = 8, name = "地理" },
            new { value = 9, name = "政治" },
        };
        return Ok(new { success = true, data = subjects });
    }

    // ========== Student associations (delegated to Student service via IStudentHttpClient) ==========

    [HttpPut("assistants/{userId}/user-id")]
    public async Task<IActionResult> UpdateAssistantUserId(string userId, [FromBody] UpdateAssistantUserIdRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.NewUserId))
        {
            return BadRequest(new { success = false, message = "NewUserId is required" });
        }

        if (userId == request.NewUserId)
        {
            return Ok(new { success = true, message = "UserId unchanged" });
        }

        var existing = _assistantDb.GetByUserId(request.NewUserId);
        if (existing != null)
        {
            return Ok(new { success = false, message = "NewUserId is already bound to another assistant" });
        }

        await UnlinkAllStudentsAsync(userId);

        var updated = _assistantDb.UpdateAssistantUserId(userId, request.NewUserId);
        if (updated == null)
        {
            return Ok(new { success = false, message = "Assistant not found" });
        }

        _logger.LogInformation("Assistant userId updated: Old={OldUserId}, New={NewUserId}", userId, request.NewUserId);
        return Ok(new { success = true, data = updated });
    }

    private async Task UnlinkAllStudentsAsync(string userId)
    {
        try
        {
            var result = await _studentClient.GetStudentsByIdentityAccountIdAsync(userId);
            foreach (var student in result.Students)
            {
                try
                {
                    await _studentClient.UnlinkIdentityAccountFromStudentAsync(student.Id, userId);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to unlink student {StudentId} from userId {UserId}", student.Id, userId);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get students for userId {UserId} during unlink", userId);
        }
    }

    [HttpGet("assistants/{userId}/students")]
    public async Task<IActionResult> GetAssistantStudents(string userId)
    {
        if (!_assistantDb.IsAssistantByUserId(userId))
        {
            return Ok(new { success = false, message = "User is not an assistant" });
        }

        var result = await _studentClient.GetStudentsByIdentityAccountIdAsync(userId);
        return Ok(new { success = true, data = result.Students.Select(s => s.Id) });
    }

    [HttpPost("assistants/{userId}/students/{studentId}")]
    public async Task<IActionResult> AddAssistantStudent(string userId, string studentId)
    {
        if (!_assistantDb.IsAssistantByUserId(userId))
        {
            return Ok(new { success = false, message = "User is not an assistant" });
        }

        try
        {
            await _studentClient.LinkIdentityAccountToStudentAsync(studentId, userId);
            _logger.LogInformation("Assistant student added: UserId={UserId}, StudentId={StudentId}", userId, studentId);
            return Ok(new { success = true });
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return Ok(new { success = false, message = "Student not found or already linked" });
        }
    }

    [HttpDelete("assistants/{userId}/students/{studentId}")]
    public async Task<IActionResult> RemoveAssistantStudent(string userId, string studentId)
    {
        if (!_assistantDb.IsAssistantByUserId(userId))
        {
            return Ok(new { success = false, message = "User is not an assistant" });
        }

        try
        {
            await _studentClient.UnlinkIdentityAccountFromStudentAsync(studentId, userId);
            _logger.LogInformation("Assistant student removed: UserId={UserId}, StudentId={StudentId}", userId, studentId);
            return Ok(new { success = true });
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.BadRequest)
        {
            return Ok(new { success = false, message = "Student must have at least one linked account" });
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return Ok(new { success = false, message = "Association not found" });
        }
    }
}
