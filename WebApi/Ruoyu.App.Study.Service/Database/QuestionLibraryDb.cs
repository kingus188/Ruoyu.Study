using Qz.Infra.Database;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service.Database;

internal static class QuestionLibraryDb
{
    internal static Func<int, int, DbExecutor> CreateExecutorFunc;

    internal static QuestionDbEngine GetQuestionDb(int subjectId, int grade)
    {
        var key = $"Q-{subjectId}-{grade}";
        var dbEngine = DbContainer.Get(key);
        if (dbEngine is null or not QuestionDbEngine)
        {
            var executor = CreateExecutorFunc(subjectId, grade);
            dbEngine = new QuestionDbEngine(executor);
            DbContainer.Add(key, dbEngine);
        }

        return dbEngine as QuestionDbEngine;
    }
}