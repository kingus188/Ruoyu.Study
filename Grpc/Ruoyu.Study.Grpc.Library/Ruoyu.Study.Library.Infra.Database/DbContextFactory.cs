using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.Library.Infra.Database;

public interface IQuestionDbContextFactory
{
    QuestionDbContext Create(int subject, int grade);
}

public class QuestionDbContextFactory : IQuestionDbContextFactory
{
    private readonly string _connectionStringTemplate;

    public QuestionDbContextFactory(string connectionStringTemplate)
    {
        _connectionStringTemplate = connectionStringTemplate;
    }

    public QuestionDbContext Create(int subject, int grade)
    {
        var optionsBuilder = new DbContextOptionsBuilder<QuestionDbContext>();
        var connectionString = _connectionStringTemplate.Replace("{subject}", subject.ToString())
                                                        .Replace("{grade}", grade.ToString());
        optionsBuilder.UseSqlite(connectionString);
        return new QuestionDbContext(subject, grade, optionsBuilder.Options);
    }
}

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddLibraryDbContext(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<LibraryDbContext>(options =>
            options.UseSqlite(connectionString));

        return services;
    }

    public static IServiceCollection AddQuestionDbContextFactory(this IServiceCollection services, string connectionStringTemplate)
    {
        services.AddSingleton<IQuestionDbContextFactory>(provider =>
            new QuestionDbContextFactory(connectionStringTemplate));

        return services;
    }
}
