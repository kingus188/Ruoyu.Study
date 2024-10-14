using Qz.Infra.Database;
using Qz.Infra.Database.SQLite;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service;

public class Database
{
    public static void SetPath(string path)
    {
        Path = path;
    }

    internal static string Path { get; private set; }

    internal static RuoyuQuestionDbEngine GetQuestionDb(int subjectId, int grade)
    {
        var dbName = $"Question-{subjectId}-{grade}";
        var engine = DbContainer.Get(dbName);
        if(engine is null or not RuoyuQuestionDbEngine)
        {
            var path = System.IO.Path.Combine(Path, "lib");
            var executor = new SQLiteExecutor(path, $"{dbName}.db");
            engine = new RuoyuQuestionDbEngine(executor);
            DbContainer.Add(dbName, engine);
        }

        return engine as RuoyuQuestionDbEngine;
    }

    internal static RuoyuStudentDbEngine GetStudentDb(string studentId)
    {
        var engine = DbContainer.Get(studentId);
        if (engine is null or not RuoyuStudentDbEngine)
        {
            var path = System.IO.Path.Combine(Path, "StudentDb");
            var executor = new SQLiteExecutor(path, $"{studentId}.db");
            engine = new RuoyuStudentDbEngine(executor);
            DbContainer.Add(studentId, engine);
        }

        return engine as RuoyuStudentDbEngine;
    }
}