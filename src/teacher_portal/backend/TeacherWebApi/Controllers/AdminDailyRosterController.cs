using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>Read-only class rosters for the Daily page; every managed student of the English teacher.</summary>
[ApiController]
[Authorize]
public sealed class AdminDailyRosterController(TeacherVocabularyAuthorization authorization, DailyRosterService roster) : ControllerBase
{
    [HttpGet("api/admin/vocabulary/roster")]
    public Task<IActionResult> VocabularyAsync(CancellationToken ct) => ReadAsync(roster.VocabularyAsync, ct);

    [HttpGet("api/admin/textbook-audio/roster")]
    public Task<IActionResult> ListeningAsync(CancellationToken ct) => ReadAsync(roster.ListeningAsync, ct);

    private async Task<IActionResult> ReadAsync(Func<IReadOnlyList<Guid>, CancellationToken, Task<JsonObject>> read, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var (denied, students) = await authorization.ManagedStudentsAsync(User, ct);
        if (denied is not null) return denied;
        return Ok(new JsonObject { ["success"] = true, ["data"] = await read(students, ct) });
    }
}
