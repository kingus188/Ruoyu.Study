using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using WebApi.Controllers;

namespace WebApi.Mcp;

internal sealed class TutorTools(PortalQuery query)
{
    [McpServerTool(Name = "list_tutor_models", Title = "可用答疑模型", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询答疑可用的模型编号和名称。")]
    public Task<CallToolResult> ListTutorModelsAsync(CancellationToken ct) =>
        query.ReadAsync<AiTutorController>(ct, c => c.ModelsAsync());

    [McpServerTool(Name = "list_tutor_conversations", Title = "答疑会话列表", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("列出该学生的 AI 答疑会话。")]
    public Task<CallToolResult> ListTutorConversationsAsync(CancellationToken ct) =>
        query.ReadAsync<AiTutorChatController>(ct, c => c.ConversationsAsync());

    [McpServerTool(Name = "get_tutor_conversation", Title = "答疑对话内容（含图片）", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按会话编号读取对话、图片和执行信息。")]
    public Task<CallToolResult> GetTutorConversationAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<AiTutorChatController>(ct, c => c.ConversationAsync(id));

    [McpServerTool(Name = "get_tutor_execution", Title = "答疑执行状态和内容", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按执行编号查询当前状态和已有内容。")]
    public Task<CallToolResult> GetTutorExecutionAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<AiTutorChatController>(ct, c => c.ExecutionAsync(id));

    [McpServerTool(Name = "list_tutor_questions", Title = "答疑题目处理状态", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按会话编号查看各题处理进度。")]
    public Task<CallToolResult> ListTutorQuestionsAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<AiTutorQuestionController>(ct, c => c.QuestionsAsync(id));

    [McpServerTool(Name = "get_tutor_asset", Title = "答疑题图", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按会话编号和附件编号读取题目图片及位置。")]
    public Task<CallToolResult> GetTutorAssetAsync(CancellationToken ct, Guid id, Guid assetId) =>
        query.ReadAsync<AiTutorQuestionController>(ct, c => c.AssetAsync(id, assetId));

    [McpServerTool(Name = "list_tutor_memories", Title = "辅导记忆", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看该学生保存的辅导记忆及来源。")]
    public Task<CallToolResult> ListTutorMemoriesAsync(CancellationToken ct) =>
        query.ReadAsync<AiTutorMemoryController>(ct, c => c.ListAsync());

    [McpServerTool(Name = "get_tutor_mistake_source", Title = "答疑引用的错题及图片链接", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按答疑引用的错题编号读取来源、错因和图片链接。")]
    public Task<CallToolResult> GetTutorMistakeSourceAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<AiTutorLearningController>(ct, c => c.SourceAsync(id, ct));
}
