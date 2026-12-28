using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Ruoyu.Study.MistakeBff.HttpClients;
using WebApi.Controllers;

namespace WebApi.Mcp;

internal sealed class ExamTools(PortalQuery query, IMistakeHttpClient mistakes)
{
    [McpServerTool(Name = "list_exam_mistakes", Title = "试卷关联的错题和图片链接", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按考试编号分页查看学生可见的关联错题和图片链接。")]
    public Task<CallToolResult> ListExamMistakesAsync(CancellationToken ct, Guid id, int page = 1)
    {
        if (page is < 1 or > 100000 || id == Guid.Empty) throw new McpException("Invalid exam or page.");
        return query.ReadAsync<MistakeController>(ct, c => c.MistakeList(ct), ("examId", id), ("page", page));
    }

    [McpServerTool(Name = "check_worksheet_pages", Title = "查询重复试卷页", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按有序的 SHA-256 十六进制图片摘要查询重复页。destination 为 exam 或 worksheet。")]
    public Task<CallToolResult> CheckWorksheetPagesAsync(CancellationToken ct, string destination, string[] hashes)
    {
        if (destination is not ("exam" or "worksheet") || hashes is not { Length: >= 1 and <= 60 }
            || (destination == "worksheet" && hashes.Length > 30)
            || hashes.Any(hash => hash is not { Length: 64 } || !hash.All(Uri.IsHexDigit)))
            throw new McpException("Invalid page hashes or destination.");
        return query.ReadWithBodyAsync<ExamArchiveController>(ct, new { destination, hashes },
            c => c.CheckPagesAsync(query.Student, ct));
    }

    [McpServerTool(Name = "list_exams", Title = "考试列表和成绩", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("分页查看考试档案，可按学科编号筛选。")]
    public Task<CallToolResult> ListExamsAsync(CancellationToken ct, int page = 1, int? subject = null) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.ListAsync(query.Student, page, subject, ct));

    [McpServerTool(Name = "get_exam", Title = "考试详情与各项分数", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按考试档案编号查看考试资料、成绩和页码。")]
    public Task<CallToolResult> GetExamAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.GetAsync(query.Student, id, ct));

    [McpServerTool(Name = "get_exam_page", Title = "试卷图片", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按考试编号和 position 读取试卷，页码从 1 开始，默认原图。")]
    public Task<CallToolResult> GetExamPageAsync(CancellationToken ct, Guid id, int position, string? size = null) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.PageAsync(query.Student, id, position, size, ct));

    [McpServerTool(Name = "get_exam_annotations", Title = "试卷批注概览", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看各页批注概览。")]
    public Task<CallToolResult> GetExamAnnotationsAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.SummaryAsync(query.Student, id, ct));

    [McpServerTool(Name = "get_exam_page_annotation", Title = "单页试卷批注", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按考试编号和页码查看已保存的批注，页码从 1 开始。")]
    public Task<CallToolResult> GetExamPageAnnotationAsync(CancellationToken ct, Guid id, int position) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.AnnotationAsync(query.Student, id, position, ct));

    [McpServerTool(Name = "get_exam_analysis", Title = "考试分析", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("读取已有考试分析及处理状态。")]
    public Task<CallToolResult> GetExamAnalysisAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.ResultAsync(query.Student, id, ct));

    [McpServerTool(Name = "get_published_exam_report", Title = "已发布的考试报告", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按考试编号读取学生可见的已发布报告，可指定版本号。")]
    public Task<CallToolResult> PublishedAsync(CancellationToken ct, Guid id, int? revision = null)
    {
        if (revision is < 1) throw new McpException("Invalid revision.");
        return query.ReadAsync<ExamArchiveController>(ct, c => c.PublishedAsync(query.Student, id, revision, ct));
    }

    [McpServerTool(Name = "list_exam_report_versions", Title = "考试报告历史版本", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按考试编号列出学生可见的报告版本。")]
    public Task<CallToolResult> HistoryAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.HistoryAsync(query.Student, id, ct));

    [McpServerTool(Name = "list_exam_corrections", Title = "考试订正记录", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("分页查看这场考试的订正记录。")]
    public Task<CallToolResult> CorrectionsAsync(CancellationToken ct, Guid id, int page = 1)
    {
        if (page is < 1 or > 100000) throw new McpException("Invalid page.");
        return query.ReadAsync<ExamArchiveController>(ct, c => c.CorrectionsAsync(query.Student, id, mistakes, page, ct));
    }

    [McpServerTool(Name = "list_worksheets", Title = "练习卷列表", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("分页查看学生收录的练习卷。")]
    public Task<CallToolResult> ListWorksheetsAsync(CancellationToken ct, int page = 1) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.WorksheetsAsync(query.Student, page, ct));

    [McpServerTool(Name = "get_worksheet", Title = "练习卷详情", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询练习卷详情和页码。")]
    public Task<CallToolResult> GetWorksheetAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.WorksheetAsync(query.Student, id, ct));

    [McpServerTool(Name = "get_worksheet_page", Title = "练习卷图片", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按练习卷编号和页码查看图片，页码从 1 开始，默认原图。")]
    public Task<CallToolResult> GetWorksheetPageAsync(CancellationToken ct, Guid id, int position, string? size = null) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.WorksheetPageAsync(query.Student, id, position, size, ct));

    [McpServerTool(Name = "get_worksheet_analysis", Title = "练习卷分析", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("读取已有练习卷分析及处理状态。")]
    public Task<CallToolResult> GetWorksheetAnalysisAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.WorksheetResultAsync(query.Student, id, ct));

    [McpServerTool(Name = "get_worksheet_page_policy", Title = "试卷图片要求", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询试卷图片的大小、像素和分辨率限制。")]
    public Task<CallToolResult> GetWorksheetPagePolicyAsync(CancellationToken ct) =>
        query.ReadAsync<ExamArchiveController>(ct, c => c.PagePolicyAsync(query.Student, ct));
}
