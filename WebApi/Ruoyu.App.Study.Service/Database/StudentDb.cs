using Microsoft.Extensions.Caching.Memory;
using Qz.Infra.Database;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service.Database;

internal static class StudentDb
{
    internal static event CreateStudentDbExecutorHandler CreateExecutor;

    private static readonly MemoryCache StuDbCache = new(new MemoryCacheOptions());
    private static readonly MemoryCacheEntryOptions StuDbCacheOption = new()
    {
        SlidingExpiration = TimeSpan.FromMinutes(30)
    };

    internal static StudentDbEngine GetIfExist(string studentId)
    {
        return Get(studentId, false);
    }

    internal static StudentDbEngine Get(string studentId, bool forceCreate = true)
    {
        var dbEngine = StuDbCache.Get(studentId);
        if(dbEngine is StudentDbEngine stuDbEngine)
        {
            return stuDbEngine;
        }

        var executor = CreateExecutor(studentId, forceCreate);
        if(executor == null)
        {
            return null;
        }

        stuDbEngine = new StudentDbEngine(executor);
        StuDbCache.Set(studentId, stuDbEngine, StuDbCacheOption);
        return stuDbEngine;
    }
}

internal delegate DbExecutor CreateStudentDbExecutorHandler(string studentId, bool forceCreate = true);