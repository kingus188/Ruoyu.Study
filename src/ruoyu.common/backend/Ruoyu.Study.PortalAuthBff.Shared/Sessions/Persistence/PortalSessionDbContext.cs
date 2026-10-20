using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

/// <summary>Explicitly configured migration owner; never registered or opened by current Portal hosts.</summary>
public sealed class PortalSessionDbContext(DbContextOptions<PortalSessionDbContext> options) : DbContext(options)
{
    public DbSet<PortalRoot> Roots => Set<PortalRoot>();
    public DbSet<PortalRootOperation> Operations => Set<PortalRootOperation>();

    public DbSet<PortalBrowserContext> BrowserContexts => Set<PortalBrowserContext>();
    public DbSet<PortalSlot> Slots => Set<PortalSlot>();

    public DbSet<PortalHandoff> Handoffs => Set<PortalHandoff>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.Options.Extensions.Any(e => e.GetType().Name == "NpgsqlOptionsExtension"))
            throw new InvalidOperationException("Explicit Npgsql options are required for Portal persistence.");
        optionsBuilder.UseNpgsql(npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "portal_auth"));
        optionsBuilder.ReplaceService<IRelationalDatabaseCreator, PortalDatabaseCreator>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
        modelBuilder.ApplyConfiguration(new PortalRootConfiguration());
        modelBuilder.ApplyConfiguration(new PortalRootOperationConfiguration());
        modelBuilder.ApplyConfiguration(new PortalBrowserContextConfiguration());
        modelBuilder.ApplyConfiguration(new PortalSlotConfiguration());
        modelBuilder.ApplyConfiguration(new PortalHandoffConfiguration());
    }
}
