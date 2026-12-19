using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.MistakeBff.HttpClients;

public sealed class PracticeProxy(IHttpClientFactory clients, IConfiguration configuration)
{
    public static void Register(IServiceCollection services)
    {
        services.AddHttpClient("Repractice", client => client.Timeout = TimeSpan.FromSeconds(210))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddScoped<PracticeProxy>();
    }

    public async Task<IActionResult> ForwardAsync(string op, string studentId, string actorId, bool teacher,
        IEnumerable<int> subjects, JsonElement body, CancellationToken ct)
    {
        if (op is not ("book" or "add" or "save" or "recommend" or "preview" or "preview-page" or "publish" or
            "tasks" or "resolve" or "detail" or "history" or "cancel" or "file" or "photo" or "upload" or
            "submit" or "grade" or "edit" or "confirm" or "comment" or "reanalyze" or "adopt") ||
            body.ValueKind != JsonValueKind.Object) return new BadRequestResult();
        if (teacher && op is "upload" or "submit" || !teacher && op == "comment")
            return new StatusCodeResult(403);
        if (configuration["Repractice:PortalKey"] is not { Length: >= 32 } key)
            return new StatusCodeResult(503);
        using var client = clients.CreateClient("Repractice");
        var url = (configuration["HomeworkService:Url"] ?? "http://localhost:5009").TrimEnd('/');
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{url}/internal/repractice/{op}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Content = JsonContent.Create(new { studentId, actorId, teacher, subjects, body });
        try
        {
            using var result = await client.SendAsync(request, ct);
            var status = (int)result.StatusCode;
            if (status >= 500) return new StatusCodeResult(502);
            if (result.IsSuccessStatusCode && op is "file" or "photo")
            {
                var expected = op == "file" ? "application/pdf" : "image/jpeg";
                if (result.Content.Headers.ContentType?.MediaType != expected) return new StatusCodeResult(502);
                return new FileContentResult(await result.Content.ReadAsByteArrayAsync(ct), expected);
            }
            if (result.Content.Headers.ContentType?.MediaType != "application/json")
                return new StatusCodeResult(status);
            return new ContentResult { ContentType = "application/json", StatusCode = status,
                Content = await result.Content.ReadAsStringAsync(ct) };
        }
        catch (HttpRequestException) { return new StatusCodeResult(502); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return new StatusCodeResult(504); }
    }
}
