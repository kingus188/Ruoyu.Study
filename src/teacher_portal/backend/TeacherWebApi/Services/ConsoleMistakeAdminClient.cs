using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace TeacherWebApi.Services;

/// <summary>A Mistake call from the console failed; <see cref="StatusCode"/> is Mistake's answer, or null when unreachable.</summary>
public sealed class ConsoleMistakeException(HttpStatusCode? statusCode, string? errorKind) : Exception("Mistake call failed")
{
    public HttpStatusCode? StatusCode { get; } = statusCode;
    public string? ErrorKind { get; } = errorKind;
}

/// <summary>
/// Mistake Item administration for the Teacher Portal console (ADR-0030): list, read and edit.
/// Every call carries the administrator's own SignaCore access token from the console session,
/// so Mistake's administrator-only edit sees the administrator; Mistake must list this console's
/// application in <c>IdentityService:AdminAudience</c>.
/// </summary>
public sealed class ConsoleMistakeAdminClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<MistakeItemPageResult> ListAsync(string token, string? studentId, int subject, int grade, int reviewStatus, int page, int size, CancellationToken ct)
    {
        var query = $"subject={subject}&grade={grade}&reviewStatus={reviewStatus}&page={page}&size={size}";
        if (!string.IsNullOrWhiteSpace(studentId)) query += "&studentId=" + Uri.EscapeDataString(studentId);
        return SendAsync<MistakeItemPageResult>(token, HttpMethod.Get, "/api/mistakes?" + query, null, ct);
    }

    public Task<MistakeItemDto> GetAsync(string token, Guid id, CancellationToken ct)
        => SendAsync<MistakeItemDto>(token, HttpMethod.Get, $"/api/mistakes/{id}", null, ct);

    /// <summary>
    /// Changes subject and grade, and the student when <paramref name="studentId"/> is given; Mistake
    /// leaves everything not sent (source regions included) as it is.
    /// </summary>
    public Task<MistakeItemDto> UpdateAsync(string token, Guid id, int subject, int grade, Guid? studentId, CancellationToken ct)
        => SendAsync<MistakeItemDto>(token, HttpMethod.Put, $"/api/mistakes/{id}", studentId is { } student
            ? new { id = id.ToString(), studentId = student.ToString(), subject, grade }
            : new { id = id.ToString(), subject, grade }, ct);

    private async Task<T> SendAsync<T>(string token, HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new ConsoleMistakeException(null, null);
        }

        using (response)
        {
            JsonElement payload = default;
            try
            {
                payload = await response.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
            {
            }

            var ok = payload.ValueKind == JsonValueKind.Object
                && payload.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True
                && payload.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object;
            if (!response.IsSuccessStatusCode || !ok)
            {
                var kind = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("errorKind", out var k) && k.ValueKind == JsonValueKind.String ? k.GetString() : null;
                var status = (int)response.StatusCode is >= 400 and < 500 ? response.StatusCode : (HttpStatusCode?)null;
                throw new ConsoleMistakeException(status, kind);
            }

            try
            {
                return payload.GetProperty("data").Deserialize<T>(Json)!;
            }
            catch (JsonException)
            {
                throw new ConsoleMistakeException(null, "invalid_response");
            }
        }
    }
}

/// <summary>Student lookups for the console: names for mistake rows and a name search for the filter.</summary>
public sealed class ConsoleStudentDirectory(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public sealed record Student(string Id, string Name, int Grade);

    public async Task<IReadOnlyList<Student>> SearchAsync(string name, CancellationToken ct)
    {
        var data = await GetDataAsync($"/api/students?name={Uri.EscapeDataString(name)}&page=1&pageSize=20", ct);
        return data is { ValueKind: JsonValueKind.Object } && data.Value.TryGetProperty("items", out var items)
            ? items.Deserialize<List<Student>>(Json) ?? []
            : [];
    }

    /// <summary>The student's name, or null when Student cannot say.</summary>
    public async Task<string?> NameAsync(Guid id, CancellationToken ct)
    {
        var data = await GetDataAsync($"/api/students/{id}", ct);
        return data is { ValueKind: JsonValueKind.Object } && data.Value.TryGetProperty("name", out var name) ? name.GetString() : null;
    }

    private async Task<JsonElement?> GetDataAsync(string path, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(path, ct);
            if (!response.IsSuccessStatusCode) return null;
            var payload = await response.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
            return payload.TryGetProperty("data", out var data) ? data : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException or InvalidOperationException
            || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            return null;
        }
    }
}
