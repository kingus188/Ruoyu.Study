using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TeacherWebApi.Database;

public class TeacherDbContextFactory : IDesignTimeDbContextFactory<TeacherDbContext>
{
    public TeacherDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TeacherDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=ruoyu_teacher;Username=postgres;Password=postgres");
        return new TeacherDbContext(optionsBuilder.Options);
    }
}
