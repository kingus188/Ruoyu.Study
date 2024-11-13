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

    internal static StudentDbEngine GetOrCreate(string studentId)
    {
        var engine = StuDbCache.Get(studentId);
        if (engine is null or not StudentDbEngine)
        {
            var executor = new SQLiteExecutor(StuDbFolder, $"{studentId}.db");
            engine = new StudentDbEngine(executor);
            StuDbCache.Set(studentId, engine, StuDbCacheOption);
        }

        return engine as StudentDbEngine;
    }

    internal static StudentDbEngine Get(string studentId)
    {
        var path = Path.Combine(StuDbFolder, $"{studentId}.db");
        if (!File.Exists(path))
        {
            return null;
        }

        var stuDb = StudentDb.GetOrCreate(studentId);
        return stuDb;
    }
}