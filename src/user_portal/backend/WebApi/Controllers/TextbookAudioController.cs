using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApi.Services;

namespace WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/textbook-audio/books/{bookId}/units/{unitId}/tracks")]
public sealed class TextbookAudioController(StudentAuthorizationService authorization, StudentTextbookAudioProxyService proxy) : ControllerBase
{
    [HttpGet]
    public Task<IActionResult> ListAsync(string? bookId, string? unitId, CancellationToken ct) => SendAsync(bookId, unitId, null, ct);

    [HttpGet("{trackId}/playback")]
    public Task<IActionResult> PlaybackAsync(string? bookId, string? unitId, string? trackId, CancellationToken ct) => SendAsync(bookId, unitId, trackId ?? "", ct);

    private async Task<IActionResult> SendAsync(string? book, string? unit, string? track, CancellationToken ct)
    {
        book = Segment(Request, 4, book); unit = Segment(Request, 6, unit);
        if (track is not null) track = Segment(Request, 8, track);
        var page = 1; var size = 20;
        if (string.IsNullOrWhiteSpace(book) || string.IsNullOrWhiteSpace(unit) || track is not null && string.IsNullOrWhiteSpace(track)
            || !Request.Query.TryGetValue("studentId", out var student) || student.Count != 1
            || !Guid.TryParse(student[0], out var id) || id == Guid.Empty
            || !Paging("page", ref page) || !Paging("size", ref size) || page < 1 || size is < 1 or > 100)
            return StudentTextbookAudioProxyService.Error(400);
        var canonical = await authorization.ValidateAsync(User, id.ToString("D"), ct);
        if (canonical is null || !Guid.TryParse(canonical, out var verified) || verified != id)
            return StudentAuthorizationService.StudentForbidden();
        return await proxy.GetAsync(HttpContext, book.Trim(), unit.Trim(), track?.Trim(), verified.ToString("D"), page, size, ct);
    }

    private static string Segment(HttpRequest request, int index, string? fallback)
    {
        // Read the original segment once: routing intentionally leaves encoded slashes undecoded.
        // Decoding a bound value again would also corrupt a literal percent-encoded ID.
        var raw = request.HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()?.RawTarget;
        var path = raw?.Split('?')[0];
        var prefix = request.PathBase.ToUriComponent();
        if (path?.StartsWith(prefix + "/api/textbook-audio/", StringComparison.OrdinalIgnoreCase) == true)
        {
            var parts = path[prefix.Length..].Split('/');
            if (parts.Length > index) return Uri.UnescapeDataString(parts[index]).Trim();
        }
        return fallback?.Trim() ?? "";
    }

    private bool Paging(string name, ref int value) => !Request.Query.TryGetValue(name, out var raw)
        || raw.Count == 1 && int.TryParse(raw[0], NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
