using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

public partial class HomeworkController
{
    public sealed record ExerciseAssignment(string? Title, string? Instructions);
    private sealed record ExerciseLink(Guid HomeworkId, bool Confirmed, string Name);

    [HttpPost("analysis-exercises/{student:guid}/{subject:int:range(1,9)}/{report:guid}/{version:int:min(1)}/{file:guid}")]
    public async Task<IActionResult> AssignExerciseAsync(Guid student, int subject, Guid report, int version,
        Guid file, [FromBody] ExerciseAssignment input, [FromServices] IHttpClientFactory clients,
        [FromServices] IConfiguration configuration, CancellationToken ct)
    {
        var actor = await ResolveAuthorizedTeacherIdAsync(ct);
        if (actor == null || !(await _subjectResolver.GetSubjectIdsAsync(User, ct)).Contains(subject) ||
            await ResolveManagedStudentIdAsync(actor.Value, student.ToString("D"), ct) == null)
            return Forbidden("无权为该学生布置此学科的练习");
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > 100 || input.Instructions?.Length > 2000)
            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "请检查作业标题和要求");
        var key = configuration["AnalysisArchive:PortalKey"];
        if (key is not { Length: >= 32 and <= 4096 } || key.Any(c => c < '!' || c > '~') || !Request.Host.HasValue)
            return StatusCode(503);

        var path = $"api/students/{student:D}/analysis-reports/{report:D}/revisions/{version}/files/{file:D}";
        var relative = $"/{path}?subject={subject}&exercise=1";
        using var archive = clients.CreateClient("AnalysisArchive");
        async Task<ExerciseLink?> LinkAsync(Guid? confirm)
        {
            var endpoint = $"{path}/homework?subject={subject}" + (confirm.HasValue ? $"&confirm={confirm:D}" : "");
            using var request = new HttpRequestMessage(HttpMethod.Put, endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Headers.Add("X-Archive-Audience", "teacher");
            using var response = await archive.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<ExerciseLink>(ct);
        }

        try
        {
            var link = await LinkAsync(null);
            if (link == null) return NotFound();
            var id = link.HomeworkId;
            if (id == Guid.Empty || string.IsNullOrWhiteSpace(link.Name)) return StatusCode(502);
            if (!link.Confirmed)
            {
                // A lost response can leave the homework saved and the reservation unconfirmed.
                // Always look up the reserved ID before posting, including on a browser retry.
                using var existing = await _proxy.ForwardWithPathAsync("GET", $"api/homework/{id:D}", null, ct);
                if (existing.StatusCode == HttpStatusCode.NotFound)
                {
                    var url = $"https://{Request.Host.ToUriComponent()}{relative}";
                    var body = new
                    {
                        id, studentId = student.ToString("D"), teacherId = actor.Value, subject,
                        title = input.Title.Trim(), assignmentInstructions = input.Instructions?.Trim(),
                        gradingType = "CommentOnly",
                        attachments = new[] { new { kind = "link", url, displayName = link.Name } }
                    };
                    using var created = await _proxy.ForwardWithPathAsync("POST", "api/homework", JsonContent.Create(body), ct);
                    if (!created.IsSuccessStatusCode)
                    {
                        if (created.StatusCode == HttpStatusCode.BadRequest)
                            return BadRequestResult("HOMEWORK_INVALID_REQUEST", "请检查作业内容后重试");
                        return StatusCode(503);
                    }
                    var receipt = await created.Content.ReadFromJsonAsync<JsonElement>(ct);
                    if (!receipt.GetProperty("success").GetBoolean() ||
                        receipt.GetProperty("data").GetProperty("homework_id").GetGuid() != id)
                        return StatusCode(502);
                }
                else
                {
                    existing.EnsureSuccessStatusCode();
                    var data = (await existing.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("data");
                    if (data.GetProperty("id").GetGuid() != id || data.GetProperty("studentId").GetGuid() != student ||
                        data.GetProperty("subject").GetInt32() != subject || data.GetProperty("homeworkType").GetString() != "Normal" ||
                        !data.GetProperty("attachments").EnumerateArray().Any(a =>
                            a.GetProperty("kind").GetString() == "link" &&
                            Uri.TryCreate(a.GetProperty("url").GetString(), UriKind.Absolute, out var url) &&
                            url.PathAndQuery == relative))
                        return Conflict();
                }
                var saved = await LinkAsync(id);
                if (saved?.Confirmed != true || saved.HomeworkId != id) return StatusCode(503);
            }
            return Ok(new { success = true, data = new { homeworkId = id } });
        }
        catch (HttpRequestException) { return StatusCode(503); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return StatusCode(503); }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
        { return StatusCode(502); }
    }
}
