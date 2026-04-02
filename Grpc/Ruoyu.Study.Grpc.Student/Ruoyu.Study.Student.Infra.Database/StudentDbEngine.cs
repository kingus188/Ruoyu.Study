using Qz.Infra.Database;
using Qz.Infra.Database.MySql;
using Microsoft.Extensions.Configuration;

namespace Ruoyu.Study.Student.Infra.Database;

/// <summary>
/// 学生数据库引擎
/// </summary>
public class StudentDbEngine : MySqlDbEngine
{
    public StudentDbEngine(string connectionString) : base(connectionString)
    {
    }

    public static StudentDbEngine Create(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("StudentDb");
        if (string.IsNullOrEmpty(connectionString))
        {
            throw new InvalidOperationException("StudentDb connection string is not configured.");
        }
        return new StudentDbEngine(connectionString);
    }
}
