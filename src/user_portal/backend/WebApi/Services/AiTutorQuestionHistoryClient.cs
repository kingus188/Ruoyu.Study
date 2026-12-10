using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Services;

/// <summary>Student-authorized question attachment/status projection.</summary>
public sealed class AiTutorQuestionHistoryClient(IHttpClientFactory clients, AiTutorOptions options, StudentAuthorizationService students, AiTutorLearningLeases learning)
{
    public async Task<IActionResult> ReadAsync(HttpContext context, Guid conversation, Guid? asset = null)
    {
        context.Response.Headers.CacheControl = "no-store";
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted); budget.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            if (options.BaseAddress == null) return new StatusCodeResult(503);
            var student = await students.ResolveAsync(context.User, AiTutorStudentContext.RequestedId(context), budget.Token);
            if (student == null) return StudentAuthorizationService.StudentForbidden();
            if (conversation == Guid.Empty || asset == Guid.Empty) return new BadRequestResult();
            var path = $"api/v1/tutoring/conversations/{conversation:D}/" + (asset.HasValue ? $"assets/{asset:D}" : "questions");
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.BaseAddress, path));
            request.Headers.Add("X-Agent-Owner", AiTutorStudentContext.Owner(student)); request.Headers.Accept.ParseAdd("application/json");
            using var lease = asset.HasValue ? learning.ForRequest(request, context, student.Id, budget.Token, conversation, AiTutorLearningLeases.Operation.Detail) : null;
            using var client = clients.CreateClient(AiTutorClient.HttpClientName);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, budget.Token);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return new NotFoundResult();
            if (!response.IsSuccessStatusCode || !AiTutorJson.IsJson(response.Content.Headers.ContentType?.ToString(), response.Content.Headers.ContentEncoding)) return new StatusCodeResult(502);
            await using var stream = await response.Content.ReadAsStreamAsync(budget.Token);
            var bytes = await AiTutorJson.ReadAsync(stream, response.Content.Headers.ContentLength, budget.Token, 6_100_000) ?? throw new InvalidDataException();
            using var document = AiTutorJson.Parse(bytes); var root = document.RootElement;
            if (!asset.HasValue)
            {
                var jobs = root.GetProperty("jobs"); if (jobs.ValueKind != JsonValueKind.Array || jobs.GetArrayLength() > 40) throw new JsonException();
                return new JsonResult(new { jobs = jobs.EnumerateArray().Select(job => new { position = Number(job, "position", 0, 79), status = Status(job) }).ToArray() });
            }
            if (root.GetProperty("id").GetGuid() != asset.Value) throw new JsonException();
            var image = AiTutorJson.String(root, "image");
            if (image is not { Length: <= 6_000_000 } || !image.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal)) throw new JsonException();
            var width = Number(root, "width", 1, 8192); var height = Number(root, "height", 1, 8192);
            if ((long)width * height > 16_000_000) throw new JsonException();
            var box = root.GetProperty("box"); var x1 = Number(box, "x1", 0, 1000); var y1 = Number(box, "y1", 0, 1000); var x2 = Number(box, "x2", 0, 1000); var y2 = Number(box, "y2", 0, 1000);
            if (x1 >= x2 || y1 >= y2) throw new JsonException();
            return new JsonResult(new { id = asset.Value, sourcePosition = Number(root, "sourcePosition", 0, 79), width, height, box = new { x1, y1, x2, y2 }, image });
        }
        catch (OperationCanceledException) when (!context.RequestAborted.IsCancellationRequested) { return new StatusCodeResult(504); }
        catch (Exception ex) when (ex is IOException or HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { return new StatusCodeResult(502); }
    }
    private static int Number(JsonElement root, string name, int minimum, int maximum)
        => root.GetProperty(name).TryGetInt32(out var number) && number >= minimum && number <= maximum ? number : throw new JsonException();
    private static string Status(JsonElement root)
        => AiTutorJson.String(root, "status") is "pending" or "retry" or "running" or "completed" or "failed" ? root.GetProperty("status").GetString()! : throw new JsonException();
}
