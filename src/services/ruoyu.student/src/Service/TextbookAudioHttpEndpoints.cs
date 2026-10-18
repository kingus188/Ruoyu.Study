using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Ruoyu.Study.Student.Service;

/// <summary>Read-only trusted-consumer routes; the Portal verifies account/student linkage.</summary>
public static class TextbookAudioHttpEndpoints
{
    public static IApplicationBuilder UseTextbookAudioNoStore(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/api/textbook-audio"))
            context.Response.OnStarting(() => { context.Response.Headers.CacheControl = "no-store"; return Task.CompletedTask; });
        await next(context);
    });

    public static IEndpointRouteBuilder MapTextbookAudioHttpEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/textbook-audio/books/{bookId}/units/{unitId}/tracks");
        group.MapGet("", async (string bookId, string unitId, HttpContext context, ILexarborClient client, CancellationToken ct) =>
        {
            bookId = Segment(context.Request, 4, bookId); unitId = Segment(context.Request, 6, unitId);
            if (!ValidRequest(context.Request, bookId, unitId, null, out var page, out var size)) return Error(400);
            try
            {
                var data = await client.GetTextbookAudioPageAsync(bookId.Trim(), unitId.Trim(), page, size, ct).ConfigureAwait(false);
                return Results.Ok(new { success = true, data });
            }
            catch (TextbookAudioException error) { return Error(error.Status, context, error.RetryAfter); }
        });
        group.MapGet("/{trackId}/playback", async (string bookId, string unitId, string trackId, HttpContext context, ILexarborClient client, CancellationToken ct) =>
        {
            bookId = Segment(context.Request, 4, bookId); unitId = Segment(context.Request, 6, unitId); trackId = Segment(context.Request, 8, trackId);
            if (!ValidRequest(context.Request, bookId, unitId, trackId, out _, out _)) return Error(400);
            try
            {
                var data = await client.GetTextbookAudioPlaybackAsync(bookId.Trim(), unitId.Trim(), trackId.Trim(), ct).ConfigureAwait(false);
                return Results.Ok(new { success = true, data });
            }
            catch (TextbookAudioException error) { return Error(error.Status, context, error.RetryAfter); }
        });
        return app;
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

    private static bool ValidRequest(HttpRequest request, string book, string unit, string? track, out int page, out int size)
    {
        page = 1; size = 20;
        return !string.IsNullOrWhiteSpace(book) && !string.IsNullOrWhiteSpace(unit) && (track is null || !string.IsNullOrWhiteSpace(track))
            && request.Query.TryGetValue("studentId", out var student) && student.Count == 1
            && Guid.TryParse(student[0], out var id) && id != Guid.Empty
            && Paging(request, "page", ref page) && Paging(request, "size", ref size) && page >= 1 && size is >= 1 and <= 100;
    }

    private static bool Paging(HttpRequest request, string key, ref int value)
    {
        if (!request.Query.TryGetValue(key, out var raw)) return true;
        return raw.Count == 1 && int.TryParse(raw[0], NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static IResult Error(int status, HttpContext? context = null, int? retryAfter = null)
    {
        if (retryAfter is { } seconds && context is not null) context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        return Results.Json(new { success = false, code = new TextbookAudioException(status).Code,
            message = status == 400 ? "Textbook audio request is invalid." : "Textbook audio request could not be completed." }, statusCode: status);
    }
}
