using Microsoft.Extensions.Caching.Memory;
using Qz.Infra.Database;
using Qz.Infra.Database.SQLite;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service;

public class Database
{
    private static readonly string LibDbFolder = Path.Combine(ServiceEnv.DataFolder, "lib");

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
    private static readonly string StuDbFolder = Path.Combine(ServiceEnv.DataFolder, "StudentDb");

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

    internal static bool ExistStudentDb(string studentId)
    {
        var path = Path.Combine(StuDbFolder, $"{studentId}.db");
        return File.Exists(path);
    }
}