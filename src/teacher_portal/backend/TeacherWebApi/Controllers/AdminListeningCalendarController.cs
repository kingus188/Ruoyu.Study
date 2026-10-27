using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Services;
namespace TeacherWebApi.Controllers;

[ApiController, Authorize, Route("api/admin/textbook-audio/students/{studentId}")]
public sealed class AdminListeningCalendarController(TeacherVocabularyAuthorization authorization, ListeningCalendarProxy calendar) : ControllerBase
{
    [HttpGet("calendar")]
    public Task<IActionResult> CalendarAsync(string studentId, CancellationToken ct) => ReadAsync(studentId, null, ct);
    [HttpGet("days/{date}")]
    public Task<IActionResult> DetailsAsync(string studentId, string date, CancellationToken ct) => ReadAsync(studentId, date, ct);
    private async Task<IActionResult> ReadAsync(string studentId, string? date, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(studentId, out var student) || student == Guid.Empty) return ListeningCalendarProxy.Error(400);
        var denied = await authorization.VerifyAsync(User, student, ct); if (denied is not null) return denied;
        if (date is not null && !DateOnly.TryParseExact(date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _)) return ListeningCalendarProxy.Error(400);
        var path = (date is null ? "listening-calendar" : "listening-days/" + date) + "?studentId=" + student;
        foreach (var name in date is null ? new[] { "month" } : new[] { "page", "pageSize" })
            if (Request.Query.TryGetValue(name, out var value)) { if (value.Count != 1) return ListeningCalendarProxy.Error(400); path += "&" + name + "=" + Uri.EscapeDataString(value[0]!); }
        return await calendar.ReadAsync(student, path, date is not null, ct);
    }
}
