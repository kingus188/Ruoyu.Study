using Qz.Infra.Database;
using Ruoyu.Study.Library.Infra.Database;

namespace Ruoyu.Study.Library.Infra.Database;

internal static class QuestionLibraryDb
{
    internal static event CreateQuestionDbExecutorHandler CreateExecutor;

    internal static QuestionDbEngine GetQuestionDb(int subjectId, int grade)
    {
        var key = $"Q-{subjectId}-{grade}";
        var dbEngine = DbContainer.Get(key);
        if (dbEngine is null or not QuestionDbEngine)
        {
            var executor = CreateExecutor(subjectId, grade);
            dbEngine = new QuestionDbEngine(executor);
            DbContainer.Add(key, dbEngine);
        }

        return dbEngine as QuestionDbEngine;
    }
}

internal delegate DbExecutor CreateQuestionDbExecutorHandler(int subject, int grade);
