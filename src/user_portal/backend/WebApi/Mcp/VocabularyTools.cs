using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Ruoyu.Study.Common.Learning;
using WebApi.Controllers;

namespace WebApi.Mcp;

internal sealed class VocabularyTools(PortalQuery query, TimeProvider clock)
{
    [McpServerTool(Name = "list_vocabulary_books", Title = "词书目录", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看可选词书和编号。")]
    public Task<CallToolResult> ListVocabularyBooksAsync(CancellationToken ct) =>
        query.ReadAsync<VocabularyPlanController>(ct, c => c.GetBooksAsync(ct));

    [McpServerTool(Name = "list_unit_practice_books", Title = "单元练习教材", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看支持单元练习的教材。")]
    public Task<CallToolResult> ListUnitPracticeBooksAsync(CancellationToken ct) =>
        query.ReadAsync<VocabularyPlanController>(ct, c => c.GetUnitPracticeBooksAsync(ct));

    [McpServerTool(Name = "list_vocabulary_units", Title = "词书单元目录", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("根据词书编号查询单元列表。")]
    public Task<CallToolResult> ListVocabularyUnitsAsync(CancellationToken ct, string bookId)
    {
        if (bookId is "." or ".." || string.IsNullOrWhiteSpace(bookId) || bookId.Length > 256)
            throw new McpException("Invalid book ID.");
        return query.ReadAsync<VocabularyPlanController>(ct, c => c.GetUnitsAsync(bookId, ct));
    }

    [McpServerTool(Name = "get_vocabulary_plan", Title = "背单词计划", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看当前背单词计划和词书范围。")]
    public Task<CallToolResult> GetVocabularyPlanAsync(CancellationToken ct) =>
        query.ReadAsync<VocabularyPlanController>(ct, c => c.GetPlanAsync(query.StudentId, ct));

    [McpServerTool(Name = "get_vocabulary_today", Title = "今日背词任务和进度", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询当日任务和完成进度，默认北京时间。")]
    public Task<CallToolResult> GetVocabularyTodayAsync(CancellationToken ct, DateOnly? localDate = null, int tzOffsetMinutes = 480) =>
        query.ReadAsync<VocabularyLearningController>(ct, c => c.TodayAsync(query.StudentId, ct),
            ("localDate", LocalDay(localDate, tzOffsetMinutes)), ("tzOffsetMinutes", tzOffsetMinutes));

    [McpServerTool(Name = "get_vocabulary_reviews", Title = "待复习单词数量", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询待复习单词数量，默认北京时间。")]
    public Task<CallToolResult> GetVocabularyReviewsAsync(CancellationToken ct, DateOnly? localDate = null, int tzOffsetMinutes = 480) =>
        query.ReadAsync<VocabularyLearningController>(ct, c => c.ReviewsAsync(query.StudentId, ct),
            ("localDate", LocalDay(localDate, tzOffsetMinutes)), ("tzOffsetMinutes", tzOffsetMinutes));

    [McpServerTool(Name = "get_vocabulary_audio", Title = "单词发音链接", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按题目编号获取单词发音链接，locale 为 en-US 或 en-GB。")]
    public Task<CallToolResult> GetVocabularyAudioAsync(CancellationToken ct, Guid questionId, string locale = "en-US") =>
        query.ReadAsync<VocabularyLearningController>(ct, c => c.AudioAsync(questionId.ToString(), ct), ("locale", locale));

    [McpServerTool(Name = "get_vocabulary_overview", Title = "词汇学习统计", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看词汇学习进度、掌握情况和复习统计。")]
    public Task<CallToolResult> GetVocabularyOverviewAsync(CancellationToken ct) =>
        query.ReadAsync<VocabularyStatsController>(ct, c => c.OverviewAsync(query.StudentId, ct));

    [McpServerTool(Name = "list_error_prone_words", Title = "易错词列表", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("分页查看易错词和错误统计，每页最多 100 条。")]
    public Task<CallToolResult> ListErrorProneWordsAsync(CancellationToken ct, int page = 1, int size = 20) =>
        query.ReadAsync<VocabularyStatsController>(ct, c => c.ErrorProneAsync(query.StudentId, ct),
            ("page", page), ("size", size));

    [McpServerTool(Name = "get_vocabulary_check_ins", Title = "背单词打卡日历", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按日期范围查询背词打卡记录，含首尾最多 62 天。")]
    public Task<CallToolResult> GetVocabularyCheckInsAsync(CancellationToken ct, DateOnly from, DateOnly to) =>
        query.ReadAsync<VocabularyStatsController>(ct, c => c.CheckInsAsync(query.StudentId, ct),
            ("from", from), ("to", to));

    [McpServerTool(Name = "get_vocabulary_plan_stats", Title = "计划进度统计", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按计划编号查询学习进度，每次最多 100 个。")]
    public Task<CallToolResult> GetVocabularyPlanStatsAsync(CancellationToken ct, Guid[] planIds) =>
        query.ReadWithBodyAsync<VocabularyStatsController>(ct, new { planIds, tzOffsetMinutes = LearningDay.OffsetMinutes },
            c => c.PlansAsync(ct));

    [McpServerTool(Name = "get_unit_practice", Title = "当前单元练习", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看当前单元练习的进度和题目。")]
    public Task<CallToolResult> GetUnitPracticeAsync(CancellationToken ct) =>
        query.ReadAsync<UnitPracticeController>(ct, c => c.CurrentAsync(query.Student, ct));

    [McpServerTool(Name = "get_book_screening", Title = "整书筛查进度", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看当前词书筛查任务和进度。")]
    public Task<CallToolResult> GetBookScreeningAsync(CancellationToken ct) =>
        query.ReadAsync<VocabularyScreeningController>(ct, c => c.CurrentAsync(query.Student, ct));

    [McpServerTool(Name = "list_screening_candidates", Title = "筛查候选词", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("分页查看词书筛查发现的候选词。")]
    public Task<CallToolResult> ListScreeningCandidatesAsync(CancellationToken ct, int page = 1) =>
        query.ReadAsync<VocabularyScreeningController>(ct, c => c.CandidatesAsync(query.Student, page, ct));

    private DateOnly LocalDay(DateOnly? date, int offset)
    {
        if (offset is < -720 or > 840) throw new McpException("Invalid UTC offset.");
        return date ?? DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromMinutes(offset)).DateTime);
    }
}
