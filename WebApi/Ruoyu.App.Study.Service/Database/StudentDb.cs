using Microsoft.Extensions.Caching.Memory;
using Qz.Infra.Database.SQLite;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service.Database;

internal static class StudentDb
{
    private static readonly string StuDbFolder = Path.Combine(ServiceEnv.DataFolder, "StudentDb");
    private static readonly MemoryCache StuDbCache = new MemoryCache(new MemoryCacheOptions());
    private static readonly MemoryCacheEntryOptions StuDbCacheOption = new()
    {
        SlidingExpiration = TimeSpan.FromMinutes(30)
    };

    internal static RuoyuStudentDbEngine Get(string studentId)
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

    internal static bool Exist(string studentId)
    {
        var path = Path.Combine(StuDbFolder, $"{studentId}.db");
        return File.Exists(path);
    }
}