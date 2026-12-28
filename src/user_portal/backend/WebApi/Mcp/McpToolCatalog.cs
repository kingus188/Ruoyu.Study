using System.Reflection;
using ModelContextProtocol.Server;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using WebApi.Services;

namespace WebApi.Mcp;

// Registration, consent and dispatch all use the same explicitly selected tool classes.
public sealed class McpToolCatalog(EmendaServiceOptions emenda, AiTutorOptions tutor, TutoringRoute tutoring, IConfiguration config)
{
    private enum Provider { Portal, Emenda, Archive, Practice, Tutor }

    private static readonly (Type Type, string Group, Provider Provider)[] Modules =
    [
        (typeof(EmendaTools), "错题本", Provider.Emenda),
        (typeof(StudentTools), "学生与上传记录", Provider.Portal),
        (typeof(HomeworkTools), "作业", Provider.Portal),
        (typeof(PracticeTools), "错题重练", Provider.Practice),
        (typeof(ExamTools), "考试与练习卷", Provider.Emenda),
        (typeof(ExtractionTools), "识题记录", Provider.Emenda),
        (typeof(ReportTools), "学情分析", Provider.Archive),
        (typeof(VocabularyTools), "背单词", Provider.Portal),
        (typeof(NotebookTools), "生词本", Provider.Portal),
        (typeof(ListeningTools), "听课文", Provider.Portal),
        (typeof(TutorTools), "AI 答疑", Provider.Tutor)
    ];

    internal static IEnumerable<Type> Types => Modules.Select(module => module.Type);

    private static readonly Dictionary<string, (string Group, string Label, Provider Provider)> Tools =
        (from module in Modules
         from method in module.Type.GetMethods()
         let tool = method.GetCustomAttribute<McpServerToolAttribute>()
         where tool is { ReadOnly: true, Destructive: false, OpenWorld: false, Name: not null, Title: not null }
         select (tool.Name, module.Group, tool.Title, module.Provider))
        .ToDictionary(t => t.Name, t => (t.Group, t.Title, t.Provider), StringComparer.Ordinal);

    internal static bool Known(string name) => !string.IsNullOrEmpty(name) && Tools.ContainsKey(name);
    internal static bool IsPortalQuery(string name) => Known(name) && !EmendaTools.Names.Contains(name);

    internal bool Enabled => !string.IsNullOrWhiteSpace(config["MistakeService:ApiKey"]);

    internal bool Available(string name) =>
        Enabled && !string.IsNullOrEmpty(name) && Tools.TryGetValue(name, out var tool) && IsConfigured(tool.Provider, name);

    internal sealed record Permission(string Name, string Group, string Label, bool Available);

    internal IEnumerable<Permission> Permissions => Tools.Select(pair =>
        new Permission(pair.Key, pair.Value.Group, pair.Value.Label, Available(pair.Key)));

    private bool IsConfigured(Provider provider, string name) => provider switch
    {
        Provider.Portal => true,
        Provider.Emenda => emenda.Enabled && emenda.CanUpload,
        Provider.Archive => config["AnalysisArchive:PortalKey"] is { Length: >= 32 and <= 4096 } key
            && key.All(c => c is >= '!' and <= '~'),
        Provider.Practice => config["Repractice:PortalKey"] is { Length: >= 32 },
        Provider.Tutor when name is "list_tutor_conversations" or "get_tutor_conversation" or "get_tutor_execution"
            => tutoring.Available,
        Provider.Tutor => tutor.BaseAddress != null,
        _ => false
    };
}
