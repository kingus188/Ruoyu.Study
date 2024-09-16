using Qz.Infra.Database;
using Qz.Infra.Database.SQLite;
using Ruoyu.App.Service.Injection;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service;

public class ServiceEnv
{
    public static void Init()
    {
        SubjectProvider.SetGetter(GetSubjects);
    }

    public static void SetDataPath(string path)
    {
        DataPath = path;
    }

    internal static string DataPath { get; private set; }

    internal static RuoyuStudyDbEngine GetRuoyuStudyDbEngine(string studentId)
    {
        var engine = DbContainer.Get(studentId);
        if (engine is null or not RuoyuStudyDbEngine)
        {
            var path = Path.Combine(DataPath, "StudentDb");
            var executor = new SQLiteExecutor(path, $"{studentId}.db");
            engine = new RuoyuStudyDbEngine(executor);
            DbContainer.Add(studentId, engine);
        }

        return engine as RuoyuStudyDbEngine;
    }

    private static Dictionary<int, string> GetSubjects()
    {
        return new Dictionary<int, string>
        {
            {1, "数学" },
            {2, "语文" },
            {3, "英语" },
            {4, "物理" },
            {5, "化学" },
            {6, "生物" },
            {7, "地理" }
        };
    }
}