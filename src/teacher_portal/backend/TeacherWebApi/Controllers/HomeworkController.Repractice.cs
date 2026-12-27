using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace TeacherWebApi.Controllers;

public partial class HomeworkController
{
    [HttpPost("repractice/{studentId:guid}/{op}")]
    public async Task<IActionResult> Repractice(Guid studentId, string op, [FromBody] JsonElement body,
        [FromServices] PracticeProxy proxy, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        if (await ResolveAuthorizedTeacherIdAsync(ct) is not Guid teacher) return Forbidden("无权访问该学生");
        var verified = await ResolveManagedStudentIdAsync(teacher, studentId.ToString(), ct);
        var subjects = await _subjectResolver.GetSubjectIdsAsync(User, ct);
        if (verified == null || !subjects.Any()) return Forbidden("无权访问该学生或学科");
        return await proxy.ForwardAsync(op, verified, teacher.ToString(), true, subjects, body, ct);
    }
}
