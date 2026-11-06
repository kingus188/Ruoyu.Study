using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebApi.Services;

/// <summary>
/// A Student service call from the administration console failed. <see cref="StatusCode"/> is
/// Student's 4xx or 503 status, or null when Student could not be reached, timed out or answered
/// with another failure; the message is Student's own <c>message</c> when it sent one.
/// </summary>
public sealed class ConsoleUpstreamException(HttpStatusCode? statusCode, string? upstreamMessage)
    : Exception(upstreamMessage ?? "Student service call failed")
{
    public HttpStatusCode? StatusCode { get; } = statusCode;
}

public sealed record ConsoleStudent(
    string Id, string Name, int Grade, IReadOnlyList<string> IdentityAccountIds, long CreatedAt, long UpdatedAt);

public sealed record ConsoleStudentPage(IReadOnlyList<ConsoleStudent> Items, int TotalCount, int Page, int PageSize);

public sealed record ConsoleOpenSubject(int Subject, string OpenStartDate, string? OpenEndDate, bool IsActive);

public sealed record ConsoleSubjectOption(int Value, string Name, string DisplayName);

public sealed record ConsoleImageEntry(string Path, string Type);

public sealed record ConsoleUploadRecord(
    string Id, string StudentId, int Status, string? ContentRevision, IReadOnlyList<ConsoleImageEntry>? ImageEntries,
    IReadOnlyList<int>? ImageRotations, string? Comments, string? ReturnReason, string? CreatedAt, string? UpdatedAt);

public sealed record ConsoleUploadPage(IReadOnlyList<ConsoleUploadRecord> Items, int TotalCount, int Page, int PageSize);

public sealed record ConsoleLoginQuote(Guid Id, string Text, bool Enabled, string Source, DateTimeOffset CreatedAt);

public sealed record ConsoleLoginQuotePool(IReadOnlyList<ConsoleLoginQuote> Items, bool AiConfigured);

public sealed record ConsoleLoginQuoteAdded(IReadOnlyList<ConsoleLoginQuote> Added, int Skipped);

public sealed record ConsoleRemoveImageResult(bool Success, string? Message, bool RecordDeleted, int RemainingImageCount);

/// <summary>
/// The console's calls to the Student service's administrative HTTP contract (ADR-0030):
/// student profiles, Account Mapping and Open Subjects. Student keeps every rule; this client
/// only relays, and turns any failure into <see cref="ConsoleUpstreamException"/>.
/// </summary>
public sealed class ConsoleStudentClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public Task<ConsoleStudentPage> ListAsync(string? name, int? grade, int page, int pageSize, CancellationToken ct)
    {
        var query = $"page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(name)) query += "&name=" + Uri.EscapeDataString(name.Trim());
        if (grade is > 0) query += "&grade=" + grade.Value;
        return SendAsync<ConsoleStudentPage>(HttpMethod.Get, "/api/students?" + query, null, ct);
    }

    public Task<ConsoleStudent> GetAsync(Guid id, CancellationToken ct)
        => SendAsync<ConsoleStudent>(HttpMethod.Get, $"/api/students/{id}", null, ct);

    public Task<ConsoleStudent> CreateAsync(string name, int grade, IReadOnlyList<string> accountIds, CancellationToken ct)
        => SendAsync<ConsoleStudent>(HttpMethod.Post, "/api/students",
            new { name, grade, identityAccountIds = accountIds }, ct);

    public Task UpdateAsync(Guid id, string name, int grade, CancellationToken ct)
        => SendAsync<JsonElement>(HttpMethod.Put, $"/api/students/{id}", new { name, grade }, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct)
        => SendAsync<JsonElement>(HttpMethod.Delete, $"/api/students/{id}", null, ct);

    public async Task<IReadOnlyList<string>> GetAccountIdsAsync(Guid id, CancellationToken ct)
        => (await SendAsync<AccountList>(HttpMethod.Get, $"/api/students/{id}/accounts", null, ct)).AccountIds ?? [];

    public Task LinkAccountAsync(Guid id, string accountId, CancellationToken ct)
        => SendAsync<JsonElement>(HttpMethod.Post, $"/api/students/{id}/accounts/{Uri.EscapeDataString(accountId)}", null, ct);

    public Task UnlinkAccountAsync(Guid id, string accountId, CancellationToken ct)
        => SendAsync<JsonElement>(HttpMethod.Delete, $"/api/students/{id}/accounts/{Uri.EscapeDataString(accountId)}", null, ct);

    public async Task<IReadOnlyList<ConsoleOpenSubject>> GetOpenSubjectsAsync(Guid id, bool activeOnly, CancellationToken ct)
    {
        var result = await SendAsync<OpenSubjectList>(HttpMethod.Get,
            $"/api/students/{id}/subjects?activeOnly={(activeOnly ? "true" : "false")}", null, ct);
        return (result.Subjects ?? []).Select(s => s with { OpenEndDate = string.IsNullOrEmpty(s.OpenEndDate) ? null : s.OpenEndDate }).ToList();
    }

    public Task SetOpenSubjectsAsync(Guid id, IReadOnlyList<ConsoleOpenSubject> subjects, CancellationToken ct)
        => SendAsync<JsonElement>(HttpMethod.Put, $"/api/students/{id}/subjects", new
        {
            subjects = subjects.Select(s => new { subject = s.Subject, openStartDate = s.OpenStartDate, openEndDate = s.OpenEndDate }),
        }, ct);

    public async Task<IReadOnlyList<ConsoleSubjectOption>> GetSubjectOptionsAsync(CancellationToken ct)
        => (await SendAsync<SubjectOptionList>(HttpMethod.Get, "/api/subjects/available", null, ct)).Subjects ?? [];

    // ===== Upload Records (ADR-0030) =====

    public Task<ConsoleUploadPage> ListUploadsAsync(string? studentId, int? status, int page, int pageSize, CancellationToken ct)
    {
        var query = $"page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(studentId)) query += "&studentId=" + Uri.EscapeDataString(studentId);
        if (status is > 0) query += "&status=" + status.Value;
        return SendAsync<ConsoleUploadPage>(HttpMethod.Get, "/api/uploads?" + query, null, ct);
    }

    public Task<ConsoleUploadRecord> GetUploadAsync(Guid studentId, Guid recordId, CancellationToken ct)
        => SendAsync<ConsoleUploadRecord>(HttpMethod.Get, $"/api/students/{studentId}/uploads/{recordId}", null, ct);

    public Task ResetUploadStatusAsync(Guid studentId, Guid recordId, int targetStatus, CancellationToken ct)
        => SendAsync<JsonElement>(HttpMethod.Post, $"/api/students/{studentId}/uploads/{recordId}/reset-status", new { targetStatus }, ct);

    public Task RotateUploadImageAsync(Guid studentId, Guid recordId, int imageIndex, int rotation, CancellationToken ct)
        => SendAsync<JsonElement>(HttpMethod.Post, $"/api/students/{studentId}/uploads/{recordId}/rotate", new { imageIndex, rotation }, ct);

    public Task<ConsoleRemoveImageResult> RemoveUploadImageAsync(Guid studentId, Guid recordId, int imageIndex, CancellationToken ct)
        => SendAsync<ConsoleRemoveImageResult>(HttpMethod.Delete, $"/api/students/{studentId}/uploads/{recordId}/images/{imageIndex}", null, ct);

    // ===== Sign-in page lines (Student owns the pool) =====

    public async Task<string?> RandomLoginQuoteAsync(CancellationToken ct)
        => (await SendAsync<JsonElement>(HttpMethod.Get, "/api/login-quotes/random", null, ct, PublicTimeout)) is { ValueKind: JsonValueKind.Object } data
            && data.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;

    public Task<ConsoleLoginQuotePool> ListLoginQuotesAsync(CancellationToken ct)
        => SendAsync<ConsoleLoginQuotePool>(HttpMethod.Get, "/api/login-quotes", null, ct);

    public Task<ConsoleLoginQuoteAdded> AddLoginQuotesAsync(IReadOnlyList<string> texts, string source, CancellationToken ct)
        => SendAsync<ConsoleLoginQuoteAdded>(HttpMethod.Post, "/api/login-quotes", new { texts, source }, ct);

    public Task SetLoginQuoteEnabledAsync(Guid id, bool enabled, CancellationToken ct)
        => SendAsync<JsonElement>(HttpMethod.Put, $"/api/login-quotes/{id}", new { enabled }, ct);

    public Task DeleteLoginQuoteAsync(Guid id, CancellationToken ct)
        => SendAsync<JsonElement>(HttpMethod.Delete, $"/api/login-quotes/{id}", null, ct);

    /// <summary>AI candidates; Student answers 503 when no AI provider is configured and 502 when it fails.</summary>
    public async Task<IReadOnlyList<string>> GenerateLoginQuotesAsync(int count, string? theme, CancellationToken ct)
    {
        var data = await SendAsync<JsonElement>(HttpMethod.Post, "/api/login-quotes/generate", new { count, theme }, ct, GenerateTimeout);
        return data.TryGetProperty("candidates", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!).ToList()
            : [];
    }

    /// <summary>Budget of one ordinary call; generation and the public sign-in read use their own.</summary>
    internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Longer than Student's whole AI budget (one 25 s attempt), inside User Web's 120 s proxy timeout.</summary>
    internal static readonly TimeSpan GenerateTimeout = TimeSpan.FromSeconds(60);

    /// <summary>The anonymous sign-in page read gives up quickly; the page keeps its default line.</summary>
    internal static readonly TimeSpan PublicTimeout = TimeSpan.FromSeconds(2);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct, TimeSpan? timeout = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(timeout ?? DefaultTimeout);

        try
        {
            using var response = await http.SendAsync(request, budget.Token);
            Envelope<T>? envelope;
            try
            {
                envelope = await response.Content.ReadFromJsonAsync<Envelope<T>>(Json, budget.Token);
            }
            catch (JsonException)
            {
                envelope = null;
            }

            if (!response.IsSuccessStatusCode || envelope is not { Success: true })
            {
                var status = (int)response.StatusCode is >= 400 and < 500 or 503 ? response.StatusCode : (HttpStatusCode?)null;
                throw new ConsoleUpstreamException(status, envelope?.Message);
            }

            return envelope.Data!;
        }
        catch (HttpRequestException)
        {
            throw new ConsoleUpstreamException(null, null);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ConsoleUpstreamException(null, "Student service timed out");
        }
    }

    private sealed record Envelope<T>(bool Success, T? Data, string? Message);
    private sealed record AccountList(IReadOnlyList<string>? AccountIds);
    private sealed record OpenSubjectList(IReadOnlyList<ConsoleOpenSubject>? Subjects);
    private sealed record SubjectOptionList(IReadOnlyList<ConsoleSubjectOption>? Subjects);
}
