using Microsoft.Extensions.Caching.Memory;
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

    private static readonly string LibDbFolder = System.IO.Path.Combine(Path, "lib");

    internal static RuoyuQuestionDbEngine GetQuestionDb(int subjectId, int grade)
    {
        var dbName = $"Question-{subjectId}-{grade}";
        var engine = DbContainer.Get(dbName);
        if(engine is null or not RuoyuQuestionDbEngine)
        {
            var executor = new SQLiteExecutor(LibDbFolder, $"{dbName}.db");
            engine = new RuoyuQuestionDbEngine(executor);
            DbContainer.Add(dbName, engine);
        }

        return engine as RuoyuQuestionDbEngine;
    }

    private static readonly MemoryCache StuDbCache = new MemoryCache(new MemoryCacheOptions());
    private static readonly MemoryCacheEntryOptions StuDbCacheOption = new()
    {
        SlidingExpiration = TimeSpan.FromMinutes(30)
    };
    private static readonly string StuDbFolder = System.IO.Path.Combine(Path, "StudentDb");

    internal static RuoyuStudentDbEngine GetStudentDb(string studentId)
    {
        var engine = StuDbCache.Get(studentId);
        if (engine is null or not RuoyuStudentDbEngine)
        {
            var executor = new SQLiteExecutor(StuDbFolder, $"{studentId}.db");
            engine = new RuoyuStudentDbEngine(executor);
            StuDbCache.Set(studentId, engine, StuDbCacheOption);
        }

        return engine as RuoyuStudentDbEngine;
    }
}