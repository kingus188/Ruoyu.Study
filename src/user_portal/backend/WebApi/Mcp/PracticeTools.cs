using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using WebApi.Controllers;

namespace WebApi.Mcp;

internal sealed class PracticeTools(PortalQuery query)
{
    [McpServerTool(Name = "resolve_practice_task", Title = "查询重练二维码对应的任务", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按重练二维码链接里的 practice 参数查询当前学生的任务编号。")]
    public Task<CallToolResult> ResolvePracticeTaskAsync(CancellationToken ct, string locator) =>
        ReadAsync("resolve", new { token = locator }, ct);

    [McpServerTool(Name = "get_practice_book", Title = "重练错题和待组卷清单", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询已关联的错题、重练统计和待组卷清单。")]
    public Task<CallToolResult> GetPracticeBookAsync(CancellationToken ct) =>
        ReadAsync("book", new { }, ct);

    [McpServerTool(Name = "list_practice_tasks", Title = "重练任务列表", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看学生的错题重练任务。")]
    public Task<CallToolResult> ListPracticeTasksAsync(CancellationToken ct) =>
        ReadAsync("tasks", new { }, ct);

    [McpServerTool(Name = "get_practice_task", Title = "重练任务详情和批改", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按重练任务编号查询题目、作答和批改。")]
    public Task<CallToolResult> GetPracticeTaskAsync(CancellationToken ct, Guid id) =>
        ReadAsync("detail", new { id }, ct);

    [McpServerTool(Name = "get_practice_history", Title = "单题重练记录", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按重练清单中的 questionId 查询历次作答。")]
    public Task<CallToolResult> GetPracticeHistoryAsync(CancellationToken ct, Guid questionId) =>
        ReadAsync("history", new { itemId = questionId }, ct);

    [McpServerTool(Name = "get_practice_pdf", Title = "重练试卷 PDF", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按任务编号读取已发布的重练试卷 PDF。")]
    public Task<CallToolResult> GetPracticePdfAsync(CancellationToken ct, Guid id) =>
        ReadAsync("file", new { id }, ct);

    [McpServerTool(Name = "get_practice_photo", Title = "重练作答照片", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按任务编号和页码读取作答照片。")]
    public Task<CallToolResult> GetPracticePhotoAsync(CancellationToken ct, Guid id, int page) =>
        ReadAsync("photo", new { id, page }, ct);

    [McpServerTool(Name = "get_practice_recommendations", Title = "重练推荐题目", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按学科查询重练推荐。groups 可选 wrong、blank、new，order 可选 oldest、newest、random。")]
    public Task<CallToolResult> GetPracticeRecommendationsAsync(CancellationToken ct, int subject, int count = 10,
        string[]? groups = null, string order = "oldest", Guid[]? seen = null)
    {
        if (count is < 1 or > 20 || subject is < 1 or > 9 || order is not ("oldest" or "newest" or "random")
            || groups?.Any(g => g is not ("wrong" or "blank" or "new")) == true)
            throw new McpException("Invalid recommendation filters.");
        return ReadAsync("recommend", new { subject, count, groups = groups ?? ["wrong", "blank", "new"],
            order, seen = seen ?? [] }, ct);
    }

    [McpServerTool(Name = "get_practice_preview_page", Title = "重练预览页", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按已有预览编号和页码查看重练试卷预览，页码从 1 开始。")]
    public Task<CallToolResult> GetPracticePreviewPageAsync(CancellationToken ct, Guid id, int page) =>
        ReadAsync("preview-page", new { id, page }, ct);

    private Task<CallToolResult> ReadAsync(string operation, object filters, CancellationToken ct) =>
        query.ReadAsync<RepracticeController>(ct, c =>
            c.Command(query.Student, operation, JsonSerializer.SerializeToElement(filters), ct));
}
