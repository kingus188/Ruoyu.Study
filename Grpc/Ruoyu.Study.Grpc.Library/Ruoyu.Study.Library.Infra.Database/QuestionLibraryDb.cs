using Qz.Infra.Database;

namespace Ruoyu.Study.Library.Infra.Database;

public static class QuestionLibraryDb
{
    public static event CreateQuestionDbExecutorHandler CreateExecutor;

    public static QuestionDbEngine GetQuestionDb(int subjectId, int grade)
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

public delegate DbExecutor CreateQuestionDbExecutorHandler(int subject, int grade);
