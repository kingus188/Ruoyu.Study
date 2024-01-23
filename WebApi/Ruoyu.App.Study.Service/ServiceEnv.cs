using Qz.Infra.Database;
using Qz.Infra.Database.SQLite;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service;

public class ServiceEnv
{
    public static string DatabasePath { get; set; }

    internal static RuoyuStudyDbEngine GetRuoyuStudyDbEngine(string studentId)
    {
        var engine = DbContainer.Get(studentId);
        if (engine is null or not RuoyuStudyDbEngine)
        {
            var executor = new SQLiteExecutor(DatabasePath, $"{studentId}.db");
            engine = new RuoyuStudyDbEngine(executor);
            DbContainer.Add(studentId, engine);
        }

        return engine as RuoyuStudyDbEngine;
    }
}