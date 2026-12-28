using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using WebApi.Services;

namespace WebApi.Mcp;

internal static class ExamOperations
{
    internal sealed record Choice(string Name, string Label, bool Writes);
    private static readonly Choice[] Choices =
    [
        new("emenda_list_exams", "按任教学科列出试卷", false),
        new("emenda_get_exam", "读取试卷资料和成绩", false),
        new("emenda_get_exam_page", "查看原卷图片", false),
        new("emenda_get_exam_annotations", "读取批注文档", false),
        new("emenda_get_exam_analysis_context", "读取试卷分析进度", false),
        new("emenda_save_exam_score", "修改试卷成绩", true),
        new("emenda_preview_exam_annotations", "预览试卷批注", false),
        new("emenda_save_exam_annotations", "保存原卷批注", true),
        new("emenda_submit_exam_mistakes", "提交待审核错题", true),
        new("emenda_list_exam_mistakes", "读取本卷已确认错题", false),
        new("emenda_get_exam_review", "查看待审核错题和图片", false),
        new("emenda_review_exam_mistake", "审核单道错题", true),
        new("emenda_confirm_exam_mistakes", "批量确认错题入库", true),
        new("emenda_get_exam_report", "读取已发布报告", false),
        new("emenda_get_exam_report_draft", "读取教师草稿", false),
        new("emenda_save_exam_report", "保存报告草稿", true),
        new("emenda_update_exam_report", "修订报告草稿", true),
        new("emenda_validate_exam_analysis", "校验并预览分析报告", false),
        new("emenda_publish_exam_report", "向学生发布报告", true),
        new("emenda_export_exam_pdf", "生成完整分析 PDF", true),
        new("emenda_get_exam_export", "查看导出进度和下载 PDF", false),
        new("emenda_cancel_exam_export", "取消导出 PDF", true),
    ];

    internal static string[] Names => Choices.Select(c => c.Name).ToArray();
    internal static Choice? Find(string name) => Choices.FirstOrDefault(c => c.Name == name);
    internal static bool Enabled(IConfiguration config) =>
        config.GetValue<bool>("Mcp:ProviderDiscovery") && config.GetValue<bool>("Mcp:ExamOperations");

    internal static bool Eligible(TeacherMembership? staff, string owner) =>
        staff is { IsTeacher: true, Subjects.Length: > 0 } && Guid.TryParse(owner, out var id) && id != Guid.Empty;

    internal static IReadOnlyList<Choice> For(TeacherMembership? staff, string owner) =>
        Eligible(staff, owner) ? Choices : [];

    internal static string AppendPolicy(string policy)
    {
        using var stream = typeof(ExamOperations).Assembly.GetManifestResourceStream("Ruoyu.Mcp.Emenda.Exam.v1")
            ?? throw new InvalidOperationException("Missing exam policy.");
        var legacy = JsonNode.Parse(policy)!;
        var operations = legacy["operations"]!.AsArray();
        var extra = JsonNode.Parse(stream)!["operations"]!.AsArray();
        if (extra.Count != Choices.Length) throw new InvalidDataException("Mismatched exam permission inventory.");
        foreach (var entry in extra)
        {
            var choice = Find(entry!["permission"]!.GetValue<string>());
            if (choice == null || choice.Writes != (entry["effect"]!.GetValue<string>() == "write"))
                throw new InvalidDataException("Mismatched exam operation.");
            operations.Add(entry.DeepClone());
        }
        return legacy.ToJsonString();
    }

    private static bool ContainsIdentity(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array) return value.EnumerateArray().Any(ContainsIdentity);
        return value.ValueKind == JsonValueKind.Object && value.EnumerateObject().Any(p =>
            p.Name.ToLowerInvariant() is "actor" or "actorid" or "teacherid" or "reviewerid" or "accountid"
                or "student" or "studentid" or "learner" or "learnerid" or "grantid" or "caller" or "examid"
                or "subject" or "subjectid" or "operation" || ContainsIdentity(p.Value));
    }

    internal static bool ValidPayload(string? body)
    {
        if (body is not { Length: > 0 and <= 48000 }) return false;
        try
        {
            using var doc = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 32, AllowDuplicateProperties = false });
            return doc.RootElement.ValueKind == JsonValueKind.Object && !ContainsIdentity(doc.RootElement);
        }
        catch (JsonException) { return false; }
    }

    private sealed record Paper(Guid Id, int? Subject);
    private sealed record Envelope(Paper? Data);

    internal static async Task<int?> ResolveAsync(ProviderAccess access, string operation,
        IDictionary<string, JsonElement> args, CancellationToken ct)
    {
        if (access.RecheckExamAsync == null || !Eligible(access.Membership, access.Grant.Owner) ||
            !Guid.TryParse(access.Grant.StudentId, out var learner) || learner == Guid.Empty ||
            !ValidPayload(args["payload"].GetString())) return null;
        int subject;
        if (operation == "list_exams") subject = args["subject"].GetInt32();
        else
        {
            var exam = args["examId"].GetGuid();
            if (access.Exams == null) return null;
            var response = await access.Exams.CollectionAsync(learner, HttpMethod.Get, $"exams/{exam:D}", null, false, ct);
            var paper = JsonSerializer.Deserialize<Envelope>(response.Bytes, JsonSerializerOptions.Web)?.Data;
            if (paper?.Id != exam || paper.Subject is not int current) return null;
            subject = current;
        }
        return access.Membership.Subjects.Contains(subject) && await access.RecheckExamAsync(subject, ct) ? subject : null;
    }

    // Every part, receipt or artifact read is a new signed invocation of its exact operation.
    internal static string Delegation(ProviderAccess access, IDictionary<string, JsonElement> args)
    {
        var subject = access.ExamSubject ?? throw new InvalidOperationException("Missing verified exam subject.");
        var exam = args.TryGetValue("examId", out var id) ? id.GetGuid() : Guid.Empty;
        var digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(args["payload"].GetString()!)));
        return $"v1.{access.Grant.Id:D}.{Guid.Parse(access.Grant.Owner):D}.{exam:D}.{subject}.{args["requestId"].GetGuid():D}.{access.Invocation:D}.{digest}";
    }
}
