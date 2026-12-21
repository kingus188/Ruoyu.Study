using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.MistakeBff.HttpClients;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController, Authorize, Route("api/homework/repractice")]
public sealed class RepracticeController(StudentAuthorizationService students, PracticeProxy proxy) : ControllerBase
{
    [HttpPost("{studentId:guid}/{op}")]
    public async Task<IActionResult> Command(Guid studentId, string op, [FromBody] JsonElement body, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var account = StudentAuthorizationService.GetAccountId(User);
        var verified = await students.ValidateAsync(User, studentId.ToString(), ct);
        if (verified == null || string.IsNullOrWhiteSpace(account)) return StudentAuthorizationService.StudentForbidden();
        return await proxy.ForwardAsync(op, verified, account, false, SubjectConstants.DisplayNames.Keys, body, ct);
    }
}
