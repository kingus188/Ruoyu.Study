using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

internal static class PortalSessionOptions
{
    internal static DbContextOptions<PortalSessionDbContext> Sanitize(DbContextOptions<PortalSessionDbContext> options)
    {
        try
        {
            var quiet = new DbContextOptionsBuilder<PortalSessionDbContext>(options)
                .EnableSensitiveDataLogging(false).EnableDetailedErrors(false).UseLoggerFactory(NullLoggerFactory.Instance)
                .LogTo(_ => { }, Microsoft.Extensions.Logging.LogLevel.None);
            using var context = new PortalSessionDbContext(quiet.Options);
            var connection = new NpgsqlConnectionStringBuilder(context.Database.GetConnectionString()) { IncludeErrorDetail = false };
            return quiet.UseNpgsql(connection.ConnectionString).Options;
        }
        catch (Exception) { throw new ArgumentException("Invalid Portal database options."); }
    }
}
