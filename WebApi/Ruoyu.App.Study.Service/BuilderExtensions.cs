using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Qz.Infra.Database;
using Qz.Infra.Database.SQLite;
using Qz.Infra.WebApi;
using Ruoyu.App.Service;
using Ruoyu.App.Study.Service.Background;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Model;

namespace Ruoyu.App.Study.Service;

public static class BuilderExtensions
{
    public static IServiceCollection AddRuoyuStudyService(this IServiceCollection services,
        IConfiguration configuration)
    {
        var dataPath = configuration.GetEncryptedValue("DataPath", "Value");
        ServiceEnv.SetDataFolder(dataPath);
        var executor = new SQLiteExecutor(dataPath, "User.db");
        var dbEngine = new StudyDbEngine(executor);
        DbContainer.Add(dbEngine);

        // TODO: db update
        dbEngine.Drop("VocabularyTable");
        dbEngine.Drop("VocabularyMeaningTable");
        dbEngine.Drop("VocabularyBookTable");
        dbEngine.Drop("VocabularyBookEntryTable");
        dbEngine.Drop("ReviewMistakeTable");

        return services
            .AddRuoyuService(configuration, EnumSubjectExt.ToDictionary, executor)
            .AddHostedService<MyBackgroundService>();
    }
}