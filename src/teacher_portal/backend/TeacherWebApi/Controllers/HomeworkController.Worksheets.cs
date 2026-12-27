using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

public partial class HomeworkController
{
    public sealed record PreviewInput(string StudentId, int Subject, string Title, Guid[] Ids);

    private async Task<bool> CanSelectAsync(string studentId, int subject, CancellationToken ct)
    {
        var teacher = await ResolveAuthorizedTeacherIdAsync(ct);
        return teacher.HasValue && (await _subjectResolver.GetSubjectIdsAsync(User, ct)).Contains(subject) &&
            await ResolveManagedStudentIdAsync(teacher.Value, studentId, ct) != null;
    }

    [HttpGet("worksheet-catalog")]
    public async Task<IActionResult> SearchWorksheetQuestions([FromQuery] string studentId, int subject, int grade,
        string? keyword, int? level, int? type, Guid? tagId, int page, [FromServices] IHttpClientFactory clients, CancellationToken ct)
    {
        if (!await CanSelectAsync(studentId, subject, ct)) return Forbidden("无权为该学生和学科选题");
        if (grade is < 1 or > 12 || page < 1 || keyword?.Length > 200) return BadRequest();
        var query = QueryString.Create(new Dictionary<string, string?> { ["subject"] = subject.ToString(),
            ["grade"] = grade.ToString(), ["page"] = page.ToString(), ["size"] = "12", ["keyword"] = keyword,
            ["level"] = level?.ToString(), ["type"] = type?.ToString(), ["tagId"] = tagId?.ToString() }.Where(pair => !string.IsNullOrWhiteSpace(pair.Value)));
        using var client = clients.CreateClient("WorksheetCatalog");
        if (client.BaseAddress == null) return StatusCode(503);
        using var response = await client.GetAsync("questions" + query, ct);
        if (!response.IsSuccessStatusCode) return StatusCode(503);
        var body = await response.Content.ReadFromJsonAsync<JsonObject>(ct);
        if (body?["data"] is not JsonArray rows || rows.Any(q => q?["subject"]?.GetValue<int>() != subject || q?["grade"]?.GetValue<int>() != grade))
            return StatusCode(502);
        return Ok(new { data = rows.Select(ProjectQuestion), totalPages = body["totalPages"] });
    }

    [HttpGet("worksheet-catalog/tags")]
    public async Task<IActionResult> WorksheetTags(string studentId, int subject, string? name, [FromServices] IHttpClientFactory clients, CancellationToken ct, int page = 1)
    {
        if (!await CanSelectAsync(studentId, subject, ct)) return Forbidden("无权读取题库标签");
        using var client = clients.CreateClient("WorksheetCatalog");
        if (client.BaseAddress == null) return StatusCode(503);
        if (page < 1) return BadRequest();
        var query = QueryString.Create("name", name ?? "").Add("page", page.ToString()).Add("size", "50");
        using var response = await client.GetAsync("tags" + query, ct);
        return await HomeworkProxyService.ToActionResultAsync(response);
    }

    [HttpPost("worksheet-previews")]
    public async Task<IActionResult> PreviewWorksheet(PreviewInput input, [FromServices] IHttpClientFactory clients, CancellationToken ct)
    {
        if (!await CanSelectAsync(input.StudentId, input.Subject, ct)) return Forbidden("无权为该学生和学科生成题单");
        if (input.Ids is not { Length: > 0 and <= 100 } || input.Ids.Contains(Guid.Empty) ||
            string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > 100) return BadRequest();
        var ids = input.Ids.Distinct().ToArray();
        using var client = clients.CreateClient("WorksheetCatalog");
        if (client.BaseAddress == null) return StatusCode(503);
        using var batch = await client.PostAsJsonAsync("questions/batch-get", new { ids }, ct);
        if (!batch.IsSuccessStatusCode) return StatusCode(503);
        var body = await batch.Content.ReadFromJsonAsync<JsonObject>(ct);
        if (body?["data"] is not JsonArray entries || entries.Count != ids.Length) return StatusCode(502);
        var questions = new List<JsonObject>();
        for (var index = 0; index < ids.Length; index++)
        {
            var entry = entries[index];
            if (entry?["id"]?.GetValue<Guid>() != ids[index]) return StatusCode(502);
            var question = entry["question"];
            if (question == null || question["subject"]?.GetValue<int>() != input.Subject)
                return Conflict(new { message = $"第 {index + 1} 题已移除或学科已变更，请替换后再预览。" });
            if (question["id"]?.GetValue<Guid>() != ids[index]) return StatusCode(502);
            questions.Add(ProjectQuestion(question));
        }
        using var result = await _proxy.ForwardWithPathAsync("POST", "api/homework/worksheets/previews",
            JsonContent.Create(new { teacherId = await ResolveAuthorizedTeacherIdAsync(ct), input.StudentId, input.Subject, title = input.Title.Trim(), questions }), ct);
        return await HomeworkProxyService.ToActionResultAsync(result);
    }

    private static JsonObject ProjectQuestion(JsonNode? question)
    {
        var dto = new JsonObject();
        foreach (var field in new[] { "id", "subject", "grade", "type", "level", "content", "contentFormat", "options", "picturePaths", "pictures" })
            dto[field] = question?[field]?.DeepClone();
        return dto;
    }

    [HttpGet("worksheet-previews/{id:guid}")]
    public async Task<IActionResult> WorksheetPreviewFile(Guid id, string studentId, int subject, CancellationToken ct)
    {
        if (!await CanSelectAsync(studentId, subject, ct)) return Forbidden("无权查看题单预览");
        return _proxy.WorksheetFile($"api/homework/worksheets/{id}/preview?teacherId={await ResolveAuthorizedTeacherIdAsync(ct)}&studentId={Uri.EscapeDataString(studentId)}&subject={subject}");
    }

    [HttpGet("{id:guid}/worksheet")]
    public async Task<IActionResult> WorksheetFile(Guid id, CancellationToken ct)
    {
        var teacher = await ResolveAuthorizedTeacherIdAsync(ct);
        if (!teacher.HasValue || await GetManagedHomeworkAsync(id, teacher.Value, ct) is not { } homework)
            return Forbidden("无权下载该作业题单");
        return _proxy.WorksheetFile($"api/homework/worksheets/{id}/download?studentId={Uri.EscapeDataString(homework["studentId"]!.GetValue<string>())}");
    }
}
