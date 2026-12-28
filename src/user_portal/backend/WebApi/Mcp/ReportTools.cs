using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using WebApi.Controllers;

namespace WebApi.Mcp;

internal sealed class ReportTools(PortalQuery query)
{
    [McpServerTool(Name = "list_analysis_reports", Title = "学情报告和版本列表", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("分页查询学情报告，可按学科编号和学期筛选。")]
    public Task<CallToolResult> ListAnalysisReportsAsync(CancellationToken ct, int page = 1, int? subject = null, string? term = null)
    {
        if (page is < 1 or > 100000 || subject is < 1 or > 9 || term?.Length > 64)
            throw new McpException("Invalid report filters.");
        return query.ReadAsync<AnalysisReportsController>(ct, c => c.List(query.Student, subject, term, page, ct));
    }

    [McpServerTool(Name = "get_analysis_report", Title = "学情报告正文", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按报告编号和版本号读取学生可见的学情报告。")]
    public Task<CallToolResult> GetAnalysisReportAsync(CancellationToken ct, Guid id, int version, int? subject = null)
    {
        Validate(version, subject);
        return query.ReadAsync<AnalysisReportsController>(ct, c => c.Detail(query.Student, subject, id, version, ct));
    }

    [McpServerTool(Name = "get_analysis_file", Title = "学情报告 PDF 附件", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按报告编号、版本号和附件编号读取学生可见的 PDF。")]
    public Task<CallToolResult> GetAnalysisFileAsync(CancellationToken ct, Guid id, int version, Guid file, int? subject = null)
    {
        Validate(version, subject);
        return query.ReadAsync<AnalysisReportsController>(ct, c => c.Download(query.Student, subject, id, version, file, ct));
    }

    private static void Validate(int version, int? subject)
    {
        if (version < 1 || subject is < 1 or > 9) throw new McpException("Invalid revision or subject.");
    }
}
