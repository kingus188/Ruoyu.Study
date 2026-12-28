using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Ruoyu.Study.Common.Learning;
using WebApi.Controllers;

namespace WebApi.Mcp;

internal sealed class HomeworkTools(PortalQuery query, TimeProvider clock)
{
    [McpServerTool(Name = "list_homework", Title = "作业列表", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按布置日期查询作业。from、to 为北京时间日期，含首尾，默认最近 14 天，最多 90 天。status 为 1 待提交、2 已提交、3 已批阅。")]
    public Task<CallToolResult> ListHomeworkAsync(CancellationToken ct, DateOnly? from = null, DateOnly? to = null,
        int? subject = null, int? status = null, int page = 1, int size = 20)
    {
        var today = LearningDay.Today(clock);
        var end = to ?? today;
        if (end.DayNumber < 13 && from == null) throw new McpException("Invalid homework range.");
        var start = from ?? end.AddDays(-13);
        if (end > today || start > end || end.DayNumber - start.DayNumber >= 90 ||
            page is < 1 or > 100000 || size is < 1 or > 100 || status is < 1 or > 3 || subject is < 1 or > 9)
            throw new McpException("Invalid homework range or filters.");
        return query.ReadAsync<HomeworkController>(ct, c => c.List(query.StudentId, ct),
            ("page", page), ("size", size), ("subject", subject), ("status", status),
            ("createdFrom", LearningDay.Start(start).ToString("O")),
            ("createdBefore", LearningDay.Start(end.AddDays(1)).ToString("O")));
    }

    [McpServerTool(Name = "get_homework", Title = "作业要求、提交与批阅", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按作业编号查询要求、附件、学生提交和批阅结果。")]
    public Task<CallToolResult> GetHomeworkAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<HomeworkController>(ct, c => c.Get(id, query.StudentId, ct));

    [McpServerTool(Name = "get_homework_calendar", Title = "周期作业打卡日历", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按周期作业编号查询每日打卡情况。")]
    public Task<CallToolResult> GetHomeworkCalendarAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<StudentHomeworkController>(ct, c => c.GetCalendar(id, query.StudentId, ct));

    [McpServerTool(Name = "get_homework_worksheet", Title = "作业试卷 PDF", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按作业编号读取随作业发布的试卷 PDF。")]
    public Task<CallToolResult> GetHomeworkWorksheetAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<HomeworkController>(ct, c => c.DownloadWorksheet(id, query.StudentId, ct));
}
