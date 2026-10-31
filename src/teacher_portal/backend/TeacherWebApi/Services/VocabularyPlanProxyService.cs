using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TeacherWebApi.Services;

/// <summary>
/// Result of one call to the Student service vocabulary endpoints. Error envelopes from the
/// Student service use a "code" field; it is normalized to ErrorCode here so portal callers
/// see one shape.
/// </summary>
public sealed class VocabularyPlanServiceResult
{
    public int StatusCode { get; init; }

    public bool Success { get; init; }

    public string? ErrorCode { get; init; }

    public string? Message { get; init; }

    public JsonNode? Data { get; init; }

    public static VocabularyPlanServiceResult Ok(int statusCode, JsonNode? data) => new()
    {
        StatusCode = statusCode,
        Success = true,
        Data = data,
    };

    public static VocabularyPlanServiceResult Fail(int statusCode, string errorCode, string? message) => new()
    {
        StatusCode = statusCode,
        Success = false,
        ErrorCode = errorCode,
        Message = message,
    };
}

/// <summary>One book of a plan scope: bookId plus optional ordered unit ids (null = whole book).</summary>
public sealed record VocabularyPlanSegment(string BookId, List<string>? UnitIds);

/// <summary>
/// HTTP client for the Student service vocabulary endpoints (IKKT4Z). The Student service is
/// a trusted internal service (ADR-0002/ADR-0019): it receives no user JWT, and the BFF
/// rebuilds every outbound JSON body from verified values so client-supplied payloads never
/// pass through. All request bodies are built here as canonical JSON objects.
/// </summary>
public class VocabularyPlanProxyService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<VocabularyPlanProxyService> _logger;

    public VocabularyPlanProxyService(HttpClient httpClient, ILogger<VocabularyPlanProxyService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    // GET /api/vocabulary/students/{studentId}/plan: current plan pair { active, latestFinished }.
    public virtual Task<VocabularyPlanServiceResult> GetStudentPlanAsync(Guid studentId, CancellationToken ct) =>
        SendAsync("GET", $"api/vocabulary/students/{studentId}/plan", null, ct);

    // POST /api/vocabulary/students/{studentId}/plans: create a plan (actor=teacher).
    public virtual Task<VocabularyPlanServiceResult> CreatePlanAsync(
        Guid studentId, Guid teacherId, string bookId, List<string>? unitIds, int dailyNewWords, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["actor"] = new JsonObject
            {
                ["type"] = "teacher",
                ["teacherId"] = teacherId.ToString(),
            },
            ["bookId"] = bookId,
            ["unitIds"] = unitIds is null ? null : new JsonArray(unitIds.Select(id => JsonValue.Create(id)!).ToArray()),
            ["dailyNewWords"] = dailyNewWords,
        };
        return SendAsync("POST", $"api/vocabulary/students/{studentId}/plans", body, ct);
    }

    // POST /api/vocabulary/students/{studentId}/plans with the complete ordered book list (actor=teacher).
    public virtual Task<VocabularyPlanServiceResult> CreatePlanSegmentsAsync(
        Guid studentId, Guid teacherId, IReadOnlyList<VocabularyPlanSegment> segments, int dailyNewWords, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["actor"] = new JsonObject
            {
                ["type"] = "teacher",
                ["teacherId"] = teacherId.ToString(),
            },
            ["segments"] = SegmentsJson(segments),
            ["dailyNewWords"] = dailyNewWords,
        };
        return SendAsync("POST", $"api/vocabulary/students/{studentId}/plans", body, ct);
    }

    // PUT /api/vocabulary/plans/{planId}: modify plan parameters (actor=teacher).
    public virtual Task<VocabularyPlanServiceResult> UpdatePlanAsync(
        Guid planId, Guid teacherId, int version, string? bookId, List<string>? unitIds, int? dailyNewWords, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["actor"] = new JsonObject
            {
                ["type"] = "teacher",
                ["teacherId"] = teacherId.ToString(),
            },
            ["version"] = version,
        };
        if (bookId is not null)
        {
            body["bookId"] = bookId;
        }
        if (unitIds is not null)
        {
            body["unitIds"] = new JsonArray(unitIds.Select(id => JsonValue.Create(id)!).ToArray());
        }
        if (dailyNewWords.HasValue)
        {
            body["dailyNewWords"] = dailyNewWords.Value;
        }
        return SendAsync("PUT", $"api/vocabulary/plans/{planId}", body, ct);
    }

    // PUT /api/vocabulary/plans/{planId} with the complete ordered book list (actor=teacher).
    // A teacher adjusting a student-controlled plan takes control of it (ADR-0019 continuous plans).
    public virtual Task<VocabularyPlanServiceResult> UpdatePlanSegmentsAsync(
        Guid planId, Guid teacherId, int version, IReadOnlyList<VocabularyPlanSegment> segments, int? dailyNewWords, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["actor"] = new JsonObject
            {
                ["type"] = "teacher",
                ["teacherId"] = teacherId.ToString(),
            },
            ["version"] = version,
            ["segments"] = SegmentsJson(segments),
        };
        if (dailyNewWords.HasValue)
        {
            body["dailyNewWords"] = dailyNewWords.Value;
        }
        return SendAsync("PUT", $"api/vocabulary/plans/{planId}", body, ct);
    }

    private static JsonArray SegmentsJson(IReadOnlyList<VocabularyPlanSegment> segments) =>
        new(segments.Select(segment => (JsonNode)new JsonObject
        {
            ["bookId"] = segment.BookId,
            ["unitIds"] = segment.UnitIds is null ? null : new JsonArray(segment.UnitIds.Select(id => JsonValue.Create(id)!).ToArray()),
        }).ToArray());

    // POST /api/vocabulary/plans/{planId}/release: return control to the student.
    public virtual Task<VocabularyPlanServiceResult> ReleasePlanAsync(
        Guid planId, Guid teacherId, int version, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["teacherId"] = teacherId.ToString(),
            ["version"] = version,
        };
        return SendAsync("POST", $"api/vocabulary/plans/{planId}/release", body, ct);
    }

    // POST /api/vocabulary/plans/batch-get: read plans by id (max 100).
    public virtual Task<VocabularyPlanServiceResult> BatchGetPlansAsync(IReadOnlyList<Guid> planIds, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["planIds"] = new JsonArray(planIds.Select(id => JsonValue.Create(id.ToString())!).ToArray()),
        };
        return SendAsync("POST", "api/vocabulary/plans/batch-get", body, ct);
    }

    // GET /api/vocabulary/catalog/books: Lexarbor book list forwarded by the Student service.
    public virtual Task<VocabularyPlanServiceResult> GetCatalogBooksAsync(CancellationToken ct) =>
        SendAsync("GET", "api/vocabulary/catalog/books", null, ct);

    // GET /api/vocabulary/catalog/books/{bookId}/units: units of one book.
    public virtual Task<VocabularyPlanServiceResult> GetCatalogUnitsAsync(string bookId, CancellationToken ct) =>
        SendAsync("GET", $"api/vocabulary/catalog/books/{Uri.EscapeDataString(bookId)}/units", null, ct);

    /// <summary>
    /// Sends one request and normalizes the response. Success envelopes are
    /// { success: true, data }; Student error envelopes are { success: false, code, message }.
    /// Transport failures surface as VOCAB_SERVICE_UNAVAILABLE with status 503.
    /// </summary>
    private async Task<VocabularyPlanServiceResult> SendAsync(
        string method, string path, JsonObject? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            if (body is not null)
            {
                request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            }

            using var response = await _httpClient.SendAsync(request, ct);
            var responseBody = await response.Content.ReadAsStringAsync(ct);
            JsonNode? node = null;
            if (!string.IsNullOrWhiteSpace(responseBody))
            {
                try
                {
                    node = JsonNode.Parse(responseBody);
                }
                catch (JsonException)
                {
                    node = null;
                }
            }

            if (node is JsonObject obj
                && obj["success"] is JsonValue successValue
                && successValue.TryGetValue<bool>(out var success))
            {
                if (success)
                {
                    return VocabularyPlanServiceResult.Ok((int)response.StatusCode, obj["data"]?.DeepClone());
                }

                var code = (obj["code"] ?? obj["errorCode"]) as JsonValue;
                var codeText = code is not null && code.TryGetValue<string>(out var parsedCode) ? parsedCode : null;
                var messageValue = obj["message"] as JsonValue;
                var messageText = messageValue is not null && messageValue.TryGetValue<string>(out var parsedMessage)
                    ? parsedMessage
                    : null;
                return VocabularyPlanServiceResult.Fail((int)response.StatusCode, codeText ?? "VOCAB_PLAN_INTERNAL", messageText);
            }

            // Unparseable or unexpected shape: treat as an upstream failure.
            return VocabularyPlanServiceResult.Fail(
                (int)response.StatusCode, "VOCAB_SERVICE_UNAVAILABLE", "词汇学习服务返回了无法解析的响应");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            _logger.LogWarning(
                "Vocabulary plan call to Student failed. Method={Method}, Path={Path}, ErrorType={ErrorType}",
                method, path, error.GetType().Name);
            return VocabularyPlanServiceResult.Fail(503, "VOCAB_SERVICE_UNAVAILABLE", "词汇学习服务暂时不可用，请稍后重试");
        }
    }
}
