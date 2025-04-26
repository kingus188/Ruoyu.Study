using Qz.Infra.Database.SQLite;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain.Study;

namespace Ruoyu.App.Study.Service;

public static class ServiceEnv
{
    public static string DataFolder { get; private set; }

    public static void SetDataFolder(string dataFolder)
    {
        DataFolder = dataFolder;

        InitStudentDb();
        InitQuestionLibDb();
    }

    private static void InitStudentDb()
    {
        StudentDb.CreateExecutor += (stuId, forceCreate) =>
        {
            var folder = Path.Combine(ServiceEnv.DataFolder, "studentDb");
            var dbName = $"{stuId}.db";
            var path = Path.Combine(folder, dbName);
            if (forceCreate || File.Exists(path))
            {
                return new SQLiteExecutor(folder, dbName);
            }

            return null;
        };
    }

    private static void InitQuestionLibDb()
    {
        QuestionLibraryDb.CreateExecutor += (subjectId, grade) =>
        {
            var folder = Path.Combine(DataFolder, "libraryDb");
            var dbName = $"q-{subjectId}-{grade}.db";
            return new SQLiteExecutor(folder, dbName);
        };

        QuestionService.GetQuestionDb += (subjectId, grade) =>
        {
            return QuestionLibraryDb.GetQuestionDb(subjectId, grade);
        };
    }
}