using Qz.Infra.Database;
using Qz.Infra.Database.SQLite;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service.Database;

internal static class QuestionLibraryDb
{
    private static readonly string LibDbFolder = Path.Combine(ServiceEnv.DataFolder, "lib");

    internal static QuestionDbEngine GetQuestionDb(int subjectId, int grade)
    {
        var dbName = $"Question-{subjectId}-{grade}";
        var engine = DbContainer.Get(dbName);
        if (engine is null or not QuestionDbEngine)
        {
            var executor = new SQLiteExecutor(LibDbFolder, $"{dbName}.db");
            engine = new QuestionDbEngine(executor);
            DbContainer.Add(dbName, engine);
        }

        return engine as QuestionDbEngine;
    }
}