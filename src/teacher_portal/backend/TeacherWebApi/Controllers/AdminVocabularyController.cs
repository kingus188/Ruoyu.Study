using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.Common.Services;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Database;
using TeacherWebApi.Services;

namespace TeacherWebApi.Controllers;

/// <summary>
/// Authorized teacher management of continuous daily vocabulary settings.
/// Student owns learning state; no Homework requests or reference rows are created.
/// Existing routines are adjusted explicitly with their current version.
/// </summary>
[ApiController]
[Authorize]
[Route("api/admin/vocabulary")]
public class AdminVocabularyController : ControllerBase
{
    /// <summary>English subject id (SubjectConstants display name "英语"); vocabulary is English-only.</summary>
    private const int EnglishSubject = 3;

    private const int MaxBatchPlanCount = 100;

    private readonly VocabularyPlanProxyService _vocabulary;
    private readonly TeacherVocabularyAuthorization _statisticsAuthorization;
    private readonly VocabularyStatisticsProxyService _statistics;
    private readonly TeacherDbService _teacherDb;
    private readonly IStudentInfoFetcher _studentInfoFetcher;
    private readonly ISubjectResolver _subjectResolver;
    private readonly ILogger<AdminVocabularyController> _logger;

    public AdminVocabularyController(
        VocabularyPlanProxyService vocabulary,
        TeacherDbService teacherDb,
        IStudentInfoFetcher studentInfoFetcher,
        ISubjectResolver subjectResolver,
        ILogger<AdminVocabularyController> logger,
        TeacherVocabularyAuthorization statisticsAuthorization,
        VocabularyStatisticsProxyService statistics)
    {
        _vocabulary = vocabulary;
        _teacherDb = teacherDb;
        _studentInfoFetcher = studentInfoFetcher;
        _subjectResolver = subjectResolver;
        _logger = logger;
        _statisticsAuthorization = statisticsAuthorization;
        _statistics = statistics;
    }

    // Create settings only when the student has no active routine.
    [HttpPost("assign")]
    public async Task<IActionResult> AssignAsync(CancellationToken ct)
    {
        var gate = await ValidateRequestGateAsync(loadManagedStudents: true, ct);
        if (gate.Error != null)
        {
            return gate.Error;
        }

        var parsed = await ParseRequestBodyAsync(ct, new[]
        {
            new HomeworkJsonParser.FieldDefinition("studentIds", HomeworkJsonParser.FieldType.StringArray),
            new HomeworkJsonParser.FieldDefinition("bookId", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("unitIds", HomeworkJsonParser.FieldType.StringArray),
            new HomeworkJsonParser.FieldDefinition("dailyNewWords", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("title", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("assignmentInstructions", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("operationId", HomeworkJsonParser.FieldType.String),
        });
        if (parsed.ErrorCode != null)
        {
            return ErrorResult(400, parsed.ErrorCode, parsed.ErrorMessage ?? "请求体格式无效或存在冲突的重复字段");
        }
        var normalized = parsed.Normalized!;

        // Validate the plan parameters: an ordered book list (segments) or the legacy single book.
        var bookId = GetString(normalized, "bookId")?.Trim();
        var unitIds = GetStringList(normalized, "unitIds");
        var segments = await ReadSegmentsAsync(ct);
        if (segments.Error != null)
        {
            return segments.Error;
        }
        if (segments.Value != null && (bookId != null || unitIds != null))
        {
            return ErrorResult(400, "VOCAB_INVALID_REQUEST", "segments 不能与 bookId / unitIds 同时提交");
        }
        if (segments.Value == null && string.IsNullOrEmpty(bookId))
        {
            return ErrorResult(400, "VOCAB_BOOK_ID_REQUIRED", "请选择词书");
        }

        var dailyNewWords = GetInt(normalized, "dailyNewWords") ?? 0;
        if (dailyNewWords is < 1 or > 200)
        {
            return ErrorResult(400, "VOCAB_DAILY_NEW_WORDS_INVALID", "每日新词数量必须在 1 到 200 之间");
        }

        if (unitIds is { Count: > 0 } && unitIds.Any(string.IsNullOrEmpty))
        {
            return ErrorResult(400, "VOCAB_UNIT_IDS_INVALID", "单元选择包含空值");
        }


        // Accept the legacy operation id shape; retries converge through the one-Active constraint.
        Guid operationId;
        var operationIdText = GetString(normalized, "operationId");
        if (operationIdText is null)
        {
            operationId = Guid.NewGuid();
        }
        else if (!Guid.TryParse(operationIdText, out operationId) || operationId == Guid.Empty)
        {
            return ErrorResult(400, "VOCAB_INVALID_REQUEST", "operationId 必须是合法 GUID");
        }

        // Canonicalize the student selection against the teacher's managed students.
        var requestedStudentIds = GetStringList(normalized, "studentIds") ?? new List<string>();
        var (canonicalStudentIds, unauthorizedCount) =
            CanonicalizeStudents(gate.ManagedStudents!, requestedStudentIds);
        if (canonicalStudentIds.Count == 0 && unauthorizedCount == 0)
        {
            return ErrorResult(400, "VOCAB_STUDENT_IDS_REQUIRED", "请选择学生");
        }
        if (unauthorizedCount > 0)
        {
            _logger.LogWarning(
                "Vocabulary assignment denied because requested students are not managed. UnauthorizedCount={UnauthorizedCount}",
                unauthorizedCount);
            return ErrorResult(403, "VOCAB_FORBIDDEN", "无权给未管辖的学生指派背单词任务");
        }

        var studentNames = gate.ManagedStudents!
            .Where(s => !string.IsNullOrWhiteSpace(s.Id))
            .GroupBy(s => s.Id!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.First().Id!, g => g.First().Name ?? string.Empty, StringComparer.OrdinalIgnoreCase);

        var results = new List<JsonObject>();
        var entryByStudent = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        var resolvedPlans = new List<(string StudentId, StudentPlanResolution Plan)>();

        foreach (var studentId in canonicalStudentIds)
        {
            var entry = new JsonObject
            {
                ["studentId"] = studentId,
                ["studentName"] = studentNames.TryGetValue(studentId, out var name) ? name : studentId,
            };
            results.Add(entry);
            entryByStudent[studentId] = entry;

            if (!Guid.TryParse(studentId, out var studentGuid))
            {
                entry["status"] = "failed";
                entry["errorCode"] = "VOCAB_INVALID_REQUEST";
                entry["message"] = "学生编号无效";
                continue;
            }

            var resolution = await ResolveStudentPlanAsync(
                gate.TeacherId!.Value, studentGuid, bookId, unitIds, segments.Value, dailyNewWords, entry, ct);
            if (resolution == null)
            {
                continue; // final status (failed / hasActivePlan) already written to the entry
            }

            resolvedPlans.Add((studentId, resolution));
            entry["planId"] = resolution.PlanId.ToString();
        }

        foreach (var (studentId, resolution) in resolvedPlans)
        {
            var entry = entryByStudent[studentId];
            entry["status"] = resolution.Created ? "created" : "hasActivePlan";
            entry["plan"] = resolution.Snapshot.DeepClone();
        }

        return Ok(new
        {
            success = true,
            data = new
            {
                operationId = operationId.ToString(),
                results,
            },
        });
    }

    // GET /api/admin/vocabulary/students/{studentId}/plan: current plan pair of one student.
    [HttpGet("students/{studentId:guid}/plan")]
    public async Task<IActionResult> GetStudentPlanAsync(Guid studentId, CancellationToken ct)
    {
        if (studentId == Guid.Empty) return ErrorResult(400, "VOCAB_INVALID_REQUEST", "学生编号无效");
        var denied = await _statisticsAuthorization.VerifyAsync(User, studentId, ct);
        if (denied != null) return denied;
        return await _statistics.ReadAsync($"students/{studentId}/plan",
            node => VocabularyStatisticsProjection.PlanPair(node, studentId), ct);
    }

    // POST /api/admin/vocabulary/plans/batch-get: plan parameters for list cards, filtered to
    // students managed by the current teacher.
    [HttpPost("plans/batch-get")]
    public async Task<IActionResult> BatchGetPlansAsync(CancellationToken ct)
    {
        var gate = await ValidateRequestGateAsync(loadManagedStudents: true, ct);
        if (gate.Error != null)
        {
            return gate.Error;
        }

        var parsed = await ParseRequestBodyAsync(ct, new[]
        {
            new HomeworkJsonParser.FieldDefinition("planIds", HomeworkJsonParser.FieldType.StringArray),
        });
        if (parsed.ErrorCode != null)
        {
            return ErrorResult(400, parsed.ErrorCode, parsed.ErrorMessage ?? "请求体格式无效或存在冲突的重复字段");
        }

        var planIdTexts = GetStringList(parsed.Normalized!, "planIds");
        if (planIdTexts is not { Count: > 0 })
        {
            return ErrorResult(400, "VOCAB_PLAN_IDS_REQUIRED", "planIds 不能为空");
        }
        if (planIdTexts.Count > MaxBatchPlanCount)
        {
            return ErrorResult(400, "VOCAB_PLAN_IDS_TOO_MANY", $"planIds 每次最多 {MaxBatchPlanCount} 个");
        }

        var planIds = new List<Guid>();
        foreach (var text in planIdTexts)
        {
            if (!Guid.TryParse(text, out var planId) || planId == Guid.Empty)
            {
                return ErrorResult(400, "VOCAB_INVALID_REQUEST", "planId 必须是合法 GUID");
            }
            planIds.Add(planId);
        }

        var result = await _vocabulary.BatchGetPlansAsync(planIds, ct);
        if (!result.Success)
        {
            return ToVocabularyActionResult(result);
        }

        var managed = new HashSet<string>(
            gate.ManagedStudents!.Where(s => !string.IsNullOrWhiteSpace(s.Id)).Select(s => s.Id!),
            StringComparer.OrdinalIgnoreCase);
        var plans = new JsonArray();
        if (result.Data is JsonObject data && data["plans"] is JsonArray allPlans)
        {
            foreach (var plan in allPlans)
            {
                if (plan is not JsonObject planObject
                    || planObject["studentId"] is not JsonValue studentValue
                    || !studentValue.TryGetValue<string>(out var planStudentId)
                    || !managed.Contains(planStudentId))
                {
                    continue;
                }
                plans.Add(planObject.DeepClone());
            }
        }

        return Ok(new { success = true, data = new { plans } });
    }

    // PUT /api/admin/vocabulary/plans/{planId}: modify plan parameters (transparent version
    // pass-through; a conflict is reported to the teacher as a refresh hint).
    [HttpPut("plans/{planId:guid}")]
    public async Task<IActionResult> UpdatePlanAsync(Guid planId, CancellationToken ct)
    {
        var gate = await ValidateRequestGateAsync(loadManagedStudents: true, ct);
        if (gate.Error != null)
        {
            return gate.Error;
        }

        var plan = await GetManagedPlanAsync(gate, planId, ct);
        if (plan.Error != null)
        {
            return plan.Error;
        }

        var parsed = await ParseRequestBodyAsync(ct, new[]
        {
            new HomeworkJsonParser.FieldDefinition("version", HomeworkJsonParser.FieldType.Int),
            new HomeworkJsonParser.FieldDefinition("bookId", HomeworkJsonParser.FieldType.String),
            new HomeworkJsonParser.FieldDefinition("unitIds", HomeworkJsonParser.FieldType.StringArray),
            new HomeworkJsonParser.FieldDefinition("dailyNewWords", HomeworkJsonParser.FieldType.Int),
        });
        if (parsed.ErrorCode != null)
        {
            return ErrorResult(400, parsed.ErrorCode, parsed.ErrorMessage ?? "请求体格式无效或存在冲突的重复字段");
        }
        var normalized = parsed.Normalized!;

        var version = GetInt(normalized, "version");
        if (version is null)
        {
            return ErrorResult(400, "VOCAB_VERSION_REQUIRED", "请提供计划的当前版本号");
        }

        var dailyNewWords = GetInt(normalized, "dailyNewWords");
        if (dailyNewWords is < 1 or > 200)
        {
            return ErrorResult(400, "VOCAB_DAILY_NEW_WORDS_INVALID", "每日新词数量必须在 1 到 200 之间");
        }

        var bookId = GetString(normalized, "bookId")?.Trim();
        if (bookId != null && bookId.Length == 0)
        {
            return ErrorResult(400, "VOCAB_BOOK_ID_REQUIRED", "词书编号不能为空");
        }

        var unitIds = GetStringList(normalized, "unitIds");
        if (unitIds is { Count: > 0 } && unitIds.Any(string.IsNullOrEmpty))
        {
            return ErrorResult(400, "VOCAB_UNIT_IDS_INVALID", "单元选择包含空值");
        }

        // segments (the complete ordered book list) replaces the legacy first-book fields.
        var segments = await ReadSegmentsAsync(ct);
        if (segments.Error != null)
        {
            return segments.Error;
        }
        if (segments.Value != null)
        {
            if (bookId != null || unitIds != null)
            {
                return ErrorResult(400, "VOCAB_INVALID_REQUEST", "segments 不能与 bookId / unitIds 同时提交");
            }
            var segmentResult = await _vocabulary.UpdatePlanSegmentsAsync(
                planId, gate.TeacherId!.Value, version.Value, segments.Value, dailyNewWords, ct);
            return ToVocabularyActionResult(segmentResult);
        }

        var result = await _vocabulary.UpdatePlanAsync(
            planId, gate.TeacherId!.Value, version.Value, bookId, unitIds, dailyNewWords, ct);
        return ToVocabularyActionResult(result);
    }

    // POST /api/admin/vocabulary/plans/{planId}/end: end the plan.
    [HttpPost("plans/{planId:guid}/end")]
    public async Task<IActionResult> EndPlanAsync(Guid planId, CancellationToken ct)
    {
        var gate = await ValidateRequestGateAsync(loadManagedStudents: true, ct);
        if (gate.Error != null)
        {
            return gate.Error;
        }

        var plan = await GetManagedPlanAsync(gate, planId, ct);
        if (plan.Error != null)
        {
            return plan.Error;
        }

        return ErrorResult(409, "VOCAB_ROUTINE_CONTINUOUS", "日常背单词持续进行，请调整学习设置");
    }

    // POST /api/admin/vocabulary/plans/{planId}/revoke: delete the homework row(s) referencing
    // the plan, then release control back to the student (IKKT3Y default rule for 撤销指派).
    [HttpPost("plans/{planId:guid}/revoke")]
    public async Task<IActionResult> RevokeAsync(Guid planId, CancellationToken ct)
    {
        var gate = await ValidateRequestGateAsync(loadManagedStudents: true, ct);
        if (gate.Error != null)
        {
            return gate.Error;
        }

        var plan = await GetManagedPlanAsync(gate, planId, ct);
        if (plan.Error != null)
        {
            return plan.Error;
        }

        // Releasing control never deletes learning data or changes the daily routine.
        var release = await _vocabulary.ReleasePlanAsync(planId, gate.TeacherId!.Value, plan.Version, ct);
        if (!release.Success
            && release.StatusCode == 409
            && release.ErrorCode == "VOCAB_PLAN_VERSION_CONFLICT")
        {
            // The plan changed between the read and the release: retry once with the fresh version.
            var refreshed = await GetManagedPlanAsync(gate, planId, ct);
            if (refreshed.Error == null)
            {
                release = await _vocabulary.ReleasePlanAsync(planId, gate.TeacherId!.Value, refreshed.Version, ct);
            }
        }

        if (!release.Success)
        {
            return ToVocabularyActionResult(release);
        }

        return Ok(new
        {
            success = true,
            data = new { planId = planId.ToString(), released = true },
        });
    }

    // GET /api/admin/vocabulary/catalog/books: books the teacher can pick from.
    [HttpGet("catalog/books")]
    public async Task<IActionResult> GetCatalogBooksAsync(CancellationToken ct)
    {
        var gate = await ValidateRequestGateAsync(loadManagedStudents: false, ct);
        if (gate.Error != null)
        {
            return gate.Error;
        }

        var result = await _vocabulary.GetCatalogBooksAsync(ct);
        return ToVocabularyActionResult(result);
    }

    // GET /api/admin/vocabulary/catalog/books/{bookId}/units: units of one book.
    [HttpGet("catalog/books/{bookId}/units")]
    public async Task<IActionResult> GetCatalogUnitsAsync(string bookId, CancellationToken ct)
    {
        var gate = await ValidateRequestGateAsync(loadManagedStudents: false, ct);
        if (gate.Error != null)
        {
            return gate.Error;
        }

        if (string.IsNullOrWhiteSpace(bookId))
        {
            return ErrorResult(400, "VOCAB_BOOK_ID_REQUIRED", "请选择词书");
        }

        var result = await _vocabulary.GetCatalogUnitsAsync(bookId.Trim(), ct);
        return ToVocabularyActionResult(result);
    }

    // ===== Shared gate and helpers =====

    private sealed class RequestGate
    {
        public Guid? TeacherId { get; init; }

        public List<StudentInfo>? ManagedStudents { get; init; }

        public IActionResult? Error { get; init; }
    }

    private sealed class PlanGate
    {
        public Guid StudentId { get; init; }

        public int Version { get; init; }

        public IActionResult? Error { get; init; }
    }

    /// <summary>
    /// Verifies the Teacher identity and the English subject assignment, and optionally loads
    /// the managed students. Returns an error action result when any step fails.
    /// </summary>
    private async Task<RequestGate> ValidateRequestGateAsync(bool loadManagedStudents, CancellationToken ct)
    {
        var teacherId = ResolveTeacherIdFromClaims();
        if (teacherId == null)
        {
            return new RequestGate { Error = ErrorResult(403, "VOCAB_FORBIDDEN", "无法识别教师身份") };
        }

        if (!_teacherDb.IsTeacherByUserId(teacherId.Value.ToString()))
        {
            return new RequestGate { Error = ErrorResult(403, "VOCAB_FORBIDDEN", "当前账号不具备教师权限") };
        }

        var allowedSubjects = _subjectResolver.GetSubjectIds(User);
        if (!allowedSubjects.Contains(EnglishSubject))
        {
            return new RequestGate { Error = ErrorResult(403, "VOCAB_FORBIDDEN", "当前教师未授权英语学科") };
        }

        List<StudentInfo>? managedStudents = null;
        if (loadManagedStudents)
        {
            managedStudents = await _studentInfoFetcher.FetchAsync(teacherId.Value.ToString(), ct);
        }

        return new RequestGate { TeacherId = teacherId, ManagedStudents = managedStudents };
    }

    /// <summary>
    /// Loads one plan and verifies that its student is managed by the current teacher.
    /// Returns the student id and the current plan version for follow-up calls.
    /// </summary>
    private async Task<PlanGate> GetManagedPlanAsync(RequestGate gate, Guid planId, CancellationToken ct)
    {
        var result = await _vocabulary.BatchGetPlansAsync(new List<Guid> { planId }, ct);
        if (!result.Success)
        {
            return new PlanGate { Error = ToVocabularyActionResult(result) };
        }

        JsonObject? plan = null;
        if (result.Data is JsonObject data && data["plans"] is JsonArray plans && plans.Count > 0)
        {
            plan = plans[0] as JsonObject;
        }

        if (plan is null
            || plan["studentId"] is not JsonValue studentValue
            || !studentValue.TryGetValue<string>(out var studentIdText)
            || !Guid.TryParse(studentIdText, out var studentId))
        {
            return new PlanGate { Error = ErrorResult(404, "VOCAB_PLAN_NOT_FOUND", "词汇学习计划不存在") };
        }

        if (!IsManagedStudent(gate.ManagedStudents!, studentIdText))
        {
            return new PlanGate { Error = ErrorResult(403, "VOCAB_FORBIDDEN", "无权操作未管辖学生的词汇学习计划") };
        }

        var version = plan["version"] is JsonValue versionValue && versionValue.TryGetValue<int>(out var parsedVersion)
            ? parsedVersion
            : -1;

        return new PlanGate { StudentId = studentId, Version = version };
    }

    /// <summary>Student-side outcome of the assignment for one student.</summary>
    private sealed class StudentPlanResolution
    {
        public Guid PlanId { get; init; }

        public required JsonObject Snapshot { get; init; }

        /// <summary>The plan was created by this request.</summary>
        public bool Created { get; init; }

    }

    /// <summary>
    /// Student-side part of the assignment for one student (IKLY0R): create a plan when none is
    /// active; an existing active plan is only read, never adopted or modified. Returns null after
    /// writing the final status (failed or hasActivePlan) into the result entry.
    /// </summary>
    private async Task<StudentPlanResolution?> ResolveStudentPlanAsync(
        Guid teacherId,
        Guid studentId,
        string? bookId,
        List<string>? unitIds,
        IReadOnlyList<VocabularyPlanSegment>? segments,
        int dailyNewWords,
        JsonObject entry,
        CancellationToken ct)
    {
        var current = await _vocabulary.GetStudentPlanAsync(studentId, ct);
        if (!current.Success || current.Data is not JsonObject currentData)
        {
            entry["status"] = "failed";
            entry["errorCode"] = current.ErrorCode ?? "VOCAB_SERVICE_UNAVAILABLE";
            entry["message"] = current.Message ?? "读取学生当前计划失败";
            return null;
        }

        if (currentData["active"] is JsonObject active)
        {
            if (active["id"] is not JsonValue idValue
                || !idValue.TryGetValue<string>(out var planIdText)
                || !Guid.TryParse(planIdText, out var activePlanId))
            {
                entry["status"] = "failed";
                entry["errorCode"] = "VOCAB_SERVICE_UNAVAILABLE";
                entry["message"] = "学生当前计划数据无效";
                return null;
            }

            return new StudentPlanResolution
            {
                PlanId = activePlanId,
                Snapshot = active,
            };
        }

        var create = segments != null
            ? await _vocabulary.CreatePlanSegmentsAsync(studentId, teacherId, segments, dailyNewWords, ct)
            : await _vocabulary.CreatePlanAsync(studentId, teacherId, bookId!, unitIds, dailyNewWords, ct);
        if (!create.Success
            && create.StatusCode == 409
            && create.ErrorCode == "VOCAB_PLAN_ACTIVE_EXISTS")
        {
            // A concurrent create (the student or another teacher) won; nothing was written here.
            entry["status"] = "hasActivePlan";
            return null;
        }

        if (!create.Success || create.Data is not JsonObject createdPlan)
        {
            entry["status"] = "failed";
            entry["errorCode"] = create.ErrorCode ?? "VOCAB_SERVICE_UNAVAILABLE";
            entry["message"] = create.Message ?? "创建词汇学习计划失败，请重试";
            return null;
        }

        if (createdPlan["id"] is not JsonValue createdId
            || !createdId.TryGetValue<string>(out var createdIdText)
            || !Guid.TryParse(createdIdText, out var createdPlanId))
        {
            entry["status"] = "failed";
            entry["errorCode"] = "VOCAB_SERVICE_UNAVAILABLE";
            entry["message"] = "创建词汇学习计划失败：响应缺少计划编号";
            return null;
        }

        return new StudentPlanResolution { PlanId = createdPlanId, Snapshot = createdPlan, Created = true };
    }

    /// <summary>True when the plan is controlled by the given teacher.</summary>
    private static (List<string> CanonicalIds, int UnauthorizedCount) CanonicalizeStudents(
        List<StudentInfo> managedStudents,
        List<string> requestedStudentIds)
    {
        var managedLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var student in managedStudents)
        {
            if (!string.IsNullOrWhiteSpace(student.Id) && !managedLookup.ContainsKey(student.Id))
            {
                managedLookup.Add(student.Id, student.Id);
            }
        }

        var canonical = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unauthorized = 0;
        foreach (var requested in requestedStudentIds)
        {
            if (string.IsNullOrWhiteSpace(requested))
            {
                continue;
            }

            if (!managedLookup.TryGetValue(requested.Trim(), out var canonicalId))
            {
                unauthorized++;
                continue;
            }

            if (seen.Add(canonicalId))
            {
                canonical.Add(canonicalId);
            }
        }

        return (canonical, unauthorized);
    }

    private static bool IsManagedStudent(List<StudentInfo> managedStudents, string studentId) =>
        managedStudents.Any(s =>
            !string.IsNullOrWhiteSpace(s.Id)
            && string.Equals(s.Id, studentId.Trim(), StringComparison.OrdinalIgnoreCase));

    private IActionResult ToVocabularyActionResult(VocabularyPlanServiceResult result)
    {
        if (result.Success)
        {
            return Ok(new { success = true, data = result.Data });
        }

        return ErrorResult(result.StatusCode, result.ErrorCode ?? "VOCAB_PLAN_INTERNAL", result.Message ?? string.Empty);
    }

    /// <summary>Reads and normalizes the raw request body, rejecting conflicting case variants.</summary>
    private async Task<(string? ErrorCode, string? ErrorMessage, JsonObject? Normalized)> ParseRequestBodyAsync(
        CancellationToken ct, IReadOnlyList<HomeworkJsonParser.FieldDefinition> fields)
    {
        Request.EnableBuffering();
        Request.Body.Position = 0;
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync(ct);

        var result = HomeworkJsonParser.Parse(body, fields, extractStudentId: false);
        if (!result.IsValid || result.Normalized == null)
        {
            return ("VOCAB_INVALID_REQUEST", "请求体格式无效或存在冲突的重复字段", null);
        }

        return (null, null, result.Normalized);
    }

    /// <summary>
    /// Reads the optional "segments" field of the buffered request body into canonical books:
    /// an array of 1–20 objects with a non-empty string bookId and an optional string-array unitIds.
    /// Unknown properties are dropped; case-variant duplicates and wrong types are rejected.
    /// </summary>
    private async Task<(List<VocabularyPlanSegment>? Value, IActionResult? Error)> ReadSegmentsAsync(CancellationToken ct)
    {
        Request.Body.Position = 0;
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync(ct);
        if (JsonNode.Parse(body) is not JsonObject raw)
        {
            return (null, null);
        }

        var variants = raw.Where(kv => string.Equals(kv.Key, "segments", StringComparison.OrdinalIgnoreCase)).ToList();
        if (variants.Count == 0)
        {
            return (null, null);
        }
        var invalid = ErrorResult(400, "VOCAB_PLAN_SCOPE_INVALID", "词书范围格式无效");
        if (variants.Count > 1 || variants[0].Value is not JsonArray items || items.Count is < 1 or > 20)
        {
            return (null, invalid);
        }

        var segments = new List<VocabularyPlanSegment>();
        foreach (var item in items)
        {
            if (item is not JsonObject rawItem)
            {
                return (null, invalid);
            }
            // unitIds: null means the whole book, like an omitted or empty list.
            var itemObject = (JsonObject)rawItem.DeepClone();
            foreach (var key in itemObject.Where(kv => kv.Value is null && string.Equals(kv.Key, "unitIds", StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList())
            {
                itemObject.Remove(key);
            }
            var parsed = HomeworkJsonParser.ParseRaw(itemObject, new[]
            {
                new HomeworkJsonParser.FieldDefinition("bookId", HomeworkJsonParser.FieldType.String),
                new HomeworkJsonParser.FieldDefinition("unitIds", HomeworkJsonParser.FieldType.StringArray),
            }, extractStudentId: false);
            var segmentBookId = parsed.IsValid ? GetString(parsed.Normalized!, "bookId")?.Trim() : null;
            if (string.IsNullOrEmpty(segmentBookId))
            {
                return (null, invalid);
            }
            var segmentUnits = GetStringList(parsed.Normalized!, "unitIds");
            if (segmentUnits is { Count: > 0 } && segmentUnits.Any(string.IsNullOrWhiteSpace))
            {
                return (null, ErrorResult(400, "VOCAB_UNIT_IDS_INVALID", "单元选择包含空值"));
            }
            segments.Add(new VocabularyPlanSegment(segmentBookId, segmentUnits is { Count: > 0 } ? segmentUnits : null));
        }
        return (segments, null);
    }

    private static string? GetString(JsonObject obj, string name) =>
        obj[name] is JsonValue value && value.TryGetValue<string>(out var parsed) ? parsed : null;

    private static int? GetInt(JsonObject obj, string name) =>
        obj[name] is JsonValue value && value.TryGetValue<int>(out var parsed) ? parsed : null;

    private static List<string>? GetStringList(JsonObject obj, string name)
    {
        if (obj[name] is not JsonArray array)
        {
            return null;
        }

        var values = new List<string>();
        foreach (var item in array)
        {
            if (item is JsonValue value && value.TryGetValue<string>(out var parsed))
            {
                values.Add(parsed);
            }
        }
        return values;
    }

    /// <summary>Resolves teacherId from ClaimTypes.NameIdentifier or "sub".</summary>
    private Guid? ResolveTeacherIdFromClaims()
    {
        var claimValue = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                         ?? User.FindFirst("sub")?.Value;

        if (Guid.TryParse(claimValue, out var parsed) && parsed != Guid.Empty)
        {
            return parsed;
        }
        return null;
    }

    private static IActionResult ErrorResult(int statusCode, string errorCode, string message) =>
        new ObjectResult(new { success = false, errorCode, message }) { StatusCode = statusCode };
}
