using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Services;
namespace WebApi.Controllers;

[ApiController, Authorize, Route("api/textbook-audio")]
public sealed class ListeningCalendarController(StudentAuthorizationService authorization, ListeningCalendarProxy calendar, StudentTextbookAudioProxyService audio) : ControllerBase
{
    [HttpGet("listening-calendar")]
    public Task<IActionResult> CalendarAsync(CancellationToken ct) => ReadAsync(null, ct);
    [HttpGet("listening-days/{date}")]
    public Task<IActionResult> DetailsAsync(string date, CancellationToken ct) => ReadAsync(date, ct);
    private async Task<IActionResult> ReadAsync(string? date, CancellationToken ct)
    {
        if (!ValidStudent()) return ListeningCalendarProxy.Error(400);
        var student = await StudentAsync(ct); if (student is null) return Forbid();
        var query = Request.Query;
        if (date is not null && !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return ListeningCalendarProxy.Error(400);
        var path = date is null ? "listening-calendar" : "listening-days/" + date;
        path += "?studentId=" + student;
        foreach (var name in date is null ? new[] { "month" } : new[] { "page", "pageSize" })
            if (query.TryGetValue(name, out var value)) { if (value.Count != 1) return ListeningCalendarProxy.Error(400); path += "&" + name + "=" + Uri.EscapeDataString(value[0]!); }
        return await calendar.ReadAsync(student.Value, path, date is not null, ct);
    }
    [HttpPut("listening-passes/{id}")]
    public async Task<IActionResult> ReportAsync(string id, CancellationToken ct)
    {
        if (!Guid.TryParseExact(id, "D", out var pass) || pass == Guid.Empty || Request.ContentLength > 4096) return ListeningCalendarProxy.Error(400);
        System.Text.Json.Nodes.JsonObject body;
        try { body = ListeningCalendarProxy.Report(await Request.ReadFromJsonAsync<JsonElement>(ct)); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or KeyNotFoundException) { return ListeningCalendarProxy.Error(400); }
        if (!ValidStudent()) return ListeningCalendarProxy.Error(400);
        var student = await StudentAsync(ct); if (student is null) return Forbid();
        return await audio.PutAsync($"api/textbook-audio/listening-passes/{pass}?studentId={student}", body, ct);
    }
    private bool ValidStudent() => Request.Query.TryGetValue("studentId", out var value) && value.Count == 1 && Guid.TryParse(value[0], out var id) && id != Guid.Empty;
    private async Task<Guid?> StudentAsync(CancellationToken ct)
    {
        if (!Request.Query.TryGetValue("studentId", out var value) || value.Count != 1 || !Guid.TryParse(value[0], out var id) || id == Guid.Empty) return null;
        var verified = await authorization.ValidateAsync(User, id.ToString(), ct);
        return Guid.TryParse(verified, out var result) && result == id ? id : null;
    }
}
