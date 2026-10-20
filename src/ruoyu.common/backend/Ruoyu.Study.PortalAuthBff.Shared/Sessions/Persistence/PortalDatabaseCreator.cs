using Microsoft.EntityFrameworkCore.Storage;
using Npgsql.EntityFrameworkCore.PostgreSQL.Storage.Internal;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

// Keep Npgsql's existing-database behavior, but never let EF's migrator provision a database.
// This provider extension point is internal; verify both migration paths when upgrading Npgsql.
#pragma warning disable EF1001
internal sealed class PortalDatabaseCreator(
    RelationalDatabaseCreatorDependencies dependencies,
    INpgsqlRelationalConnection connection,
    IRawSqlCommandBuilder rawSqlCommandBuilder)
    : NpgsqlDatabaseCreator(dependencies, connection, rawSqlCommandBuilder)
{
    private const string ProvisioningRequired = "Portal persistence requires an already provisioned database.";

    public override void Create() => throw new InvalidOperationException(ProvisioningRequired);

    public override Task CreateAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromException(new InvalidOperationException(ProvisioningRequired));
    }
}
#pragma warning restore EF1001
