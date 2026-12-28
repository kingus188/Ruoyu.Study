using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using WebApi.Controllers;

namespace WebApi.Mcp;

internal sealed class NotebookTools(PortalQuery query)
{
    [McpServerTool(Name = "list_notebook_items", Title = "全部生词和释义", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看生词本中的单词、释义与审核情况。")]
    public Task<CallToolResult> ListNotebookItemsAsync(CancellationToken ct) =>
        query.ReadAsync<VocabularyNotebookController>(ct, c => c.ListAsync(ct));

    [McpServerTool(Name = "get_notebook_summary", Title = "生词本统计", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询生词本数量和状态统计。")]
    public Task<CallToolResult> GetNotebookSummaryAsync(CancellationToken ct) =>
        query.ReadAsync<VocabularyNotebookController>(ct, c => c.SummaryAsync(ct));

    [McpServerTool(Name = "query_notebook", Title = "按条件查询生词", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按关键词、教师添加、近期添加或审核退回筛选生词，至少提供一项条件。")]
    public Task<CallToolResult> QueryNotebookAsync(CancellationToken ct, string? keyword = null,
        bool teacher = false, bool recent = false, bool rejected = false, int page = 1) =>
        query.ReadAsync<VocabularyNotebookController>(ct, c => c.QueryAsync(ct, keyword, teacher, recent, rejected, page));

    [McpServerTool(Name = "check_notebook_membership", Title = "查询释义是否已收录", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按 wordKey 和 meaningKey 组合查询词义是否已在生词本，每次最多 100 组。")]
    public Task<CallToolResult> CheckNotebookMembershipAsync(CancellationToken ct, VocabularyNotebookController.NotebookKey[] keys) =>
        query.ReadAsync<VocabularyNotebookController>(ct, c => c.MembershipAsync(new(keys), ct));

    [McpServerTool(Name = "search_vocabulary", Title = "搜索词库和释义", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按关键词搜索词库里的单词和释义。")]
    public Task<CallToolResult> SearchVocabularyAsync(CancellationToken ct, string keyword) =>
        query.ReadAsync<VocabularyNotebookController>(ct, c => c.SearchAsync(keyword, ct));

    [McpServerTool(Name = "list_word_family_sources", Title = "词族来源词", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按关键词分页查询可用于查找同族词的来源词。")]
    public Task<CallToolResult> ListWordFamilySourcesAsync(CancellationToken ct, string? keyword = null, int page = 1, int size = 20) =>
        query.ReadAsync<VocabularyNotebookController>(ct, c => c.FamilySourcesAsync(keyword, page, size, ct));

    [McpServerTool(Name = "list_word_family_candidates", Title = "同族候选词", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按来源词的 wordKey 查看同族词候选。")]
    public Task<CallToolResult> ListWordFamilyCandidatesAsync(CancellationToken ct, string wordKey) =>
        query.ReadAsync<VocabularyNotebookController>(ct, c => c.FamilyCandidatesAsync(wordKey, ct));

    [McpServerTool(Name = "list_notebook_imports", Title = "拍照导入任务", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看该学生在当前账号下的生词拍照导入任务。")]
    public Task<CallToolResult> ListNotebookImportsAsync(CancellationToken ct) =>
        query.ReadAsync<VocabularyNotebookController>(ct, c => c.ListPhotosAsync(ct));

    [McpServerTool(Name = "get_notebook_import", Title = "拍照识别结果", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按导入编号读取生词识别进度与结果，省略编号时查询当前任务。")]
    public Task<CallToolResult> GetNotebookImportAsync(CancellationToken ct, Guid? importId = null) =>
        query.ReadAsync<VocabularyNotebookController>(ct, c => c.GetPhotoAsync(ct, importId));
}
