using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace QuantumZhou.Identity.Database;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<IdentityDbContext>();

        // Use a placeholder connection string for migrations
        // In production, this would be provided by CI/CD pipeline
        var connectionString = args.Length > 0
            ? args[0]
            : "Host=localhost;Database=quantum_identity;Username=postgres;Password=postgres";

        optionsBuilder.UseNpgsql(connectionString);

        return new IdentityDbContext(optionsBuilder.Options);
    }
}
