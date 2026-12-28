using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using WebApi.Controllers;

namespace WebApi.Mcp;

internal sealed class ExtractionTools(PortalQuery query)
{
    [McpServerTool(Name = "list_extractions", Title = "识题任务列表", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("分页查看学生的识题任务和处理进度，每页 20 条。")]
    public Task<CallToolResult> ListExtractionsAsync(CancellationToken ct, int page = 1) =>
        query.ReadAsync<EmendaController>(ct, c => c.ListAsync(query.StudentId, page, ct));

    [McpServerTool(Name = "get_extraction", Title = "识题详情与题目", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看识题任务、题目、版本和结果摘要。")]
    public Task<CallToolResult> GetExtractionAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<EmendaController>(ct, c => c.GetAsync(id, query.StudentId, ct));

    [McpServerTool(Name = "get_extraction_source", Title = "识题原图", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按任务和来源图片编号读取原始照片。")]
    public Task<CallToolResult> GetExtractionSourceAsync(CancellationToken ct, Guid id, Guid source, string? size = null) =>
        query.ReadAsync<EmendaController>(ct, c => c.SourceAsync(id, source, query.StudentId, ct, size));

    [McpServerTool(Name = "get_extraction_crop", Title = "题目裁图", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按任务、题目和从 0 开始的图片序号读取题目裁图。")]
    public Task<CallToolResult> GetExtractionCropAsync(CancellationToken ct, Guid id, Guid question,
        int index = 0, int? version = null, string? size = null) =>
        query.ReadAsync<EmendaController>(ct, c => c.CropAsync(id, question, version, index, query.StudentId, ct, size));

    [McpServerTool(Name = "get_extraction_mistake", Title = "识题结果中的错题和作答", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按识题任务和题目编号读取关联错题，可能尚待确认。")]
    public Task<CallToolResult> GetExtractionMistakeAsync(CancellationToken ct, Guid id, Guid question) =>
        query.ReadAsync<EmendaController>(ct, c => c.MistakeAsync(id, question, query.StudentId, ct));

    [McpServerTool(Name = "get_extraction_reviews", Title = "识题审核内容（含待确认题目）", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按识题任务编号和当前版本查询该批题目的审核内容。")]
    public Task<CallToolResult> GetExtractionReviewsAsync(CancellationToken ct, Guid id, int version) =>
        query.ReadAsync<EmendaController>(ct, c => c.ReviewItemsAsync(id, query.StudentId, version, ct));

    [McpServerTool(Name = "get_extraction_options", Title = "识题功能状态", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询识题与审核功能是否可用。")]
    public Task<CallToolResult> GetExtractionOptionsAsync(CancellationToken ct) =>
        query.ReadAsync<EmendaController>(ct, c => Task.FromResult(c.Options()));
}
