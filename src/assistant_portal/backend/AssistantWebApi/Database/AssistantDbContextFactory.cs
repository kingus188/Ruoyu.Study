using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AssistantWebApi.Database;

public class AssistantDbContextFactory : IDesignTimeDbContextFactory<AssistantDbContext>
{
    public AssistantDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AssistantDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=ruoyu_assistant;Username=postgres;Password=postgres");
        return new AssistantDbContext(optionsBuilder.Options);
    }
}
