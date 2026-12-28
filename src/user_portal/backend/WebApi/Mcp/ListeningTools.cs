using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using WebApi.Controllers;

namespace WebApi.Mcp;

internal sealed class ListeningTools(PortalQuery query)
{
    [McpServerTool(Name = "list_textbooks", Title = "有录音的教材", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("列出有录音的教材和文档编号。")]
    public Task<CallToolResult> ListTextbooksAsync(CancellationToken ct) =>
        query.ReadAsync<TextbookAudioController>(ct, c => c.DocumentsAsync(ct));

    [McpServerTool(Name = "get_textbook_structure", Title = "教材目录", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按教材编号查询章节树和录音数量。")]
    public Task<CallToolResult> GetTextbookStructureAsync(CancellationToken ct, Guid documentId) =>
        query.ReadAsync<TextbookAudioController>(ct, c => c.StructureAsync(documentId.ToString(), ct));

    [McpServerTool(Name = "list_textbook_audio", Title = "章节录音列表", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按章节节点编号查询可播放的录音。")]
    public Task<CallToolResult> ListTextbookAudioAsync(CancellationToken ct, Guid nodeId) =>
        query.ReadAsync<TextbookAudioController>(ct, c => c.NodeAudioAsync(nodeId.ToString(), ct));

    [McpServerTool(Name = "get_textbook_playback", Title = "录音限时播放链接", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("获取指定录音的临时播放路径和过期时间，路径相对于学生门户。")]
    public Task<CallToolResult> GetTextbookPlaybackAsync(CancellationToken ct, Guid nodeId, Guid audioId) =>
        query.ReadAsync<TextbookAudioController>(ct, c => c.PlaybackAsync(nodeId.ToString(), audioId.ToString(), ct));

    [McpServerTool(Name = "get_listening_calendar", Title = "听课文日历", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按月份（YYYY-MM）查看每日听课文时长和打卡情况。")]
    public Task<CallToolResult> GetListeningCalendarAsync(CancellationToken ct, string month) =>
        query.ReadAsync<ListeningCalendarController>(ct, c => c.CalendarAsync(ct), ("month", month));

    [McpServerTool(Name = "get_listening_day", Title = "每日听课文明细", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按日期分页查询听课文记录。")]
    public Task<CallToolResult> GetListeningDayAsync(CancellationToken ct, DateOnly date, int page = 1, int pageSize = 20) =>
        query.ReadAsync<ListeningCalendarController>(ct, c => c.DetailsAsync(date.ToString("O"), ct),
            ("page", page), ("pageSize", pageSize));
}
