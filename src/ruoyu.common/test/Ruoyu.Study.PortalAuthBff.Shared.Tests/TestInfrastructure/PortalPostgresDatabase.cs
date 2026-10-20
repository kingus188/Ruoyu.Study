using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;

/// <summary>Creates and removes only one uniquely named database using an explicit test-admin connection.</summary>
public sealed class PortalPostgresDatabase : IAsyncDisposable
{
    private readonly string _admin;
    private readonly string _database = "portal_auth_test_" + Guid.NewGuid().ToString("N");
    public string Connection { get; }

    private PortalPostgresDatabase(string connection)
    {
        var builder = new NpgsqlConnectionStringBuilder(connection) { IncludeErrorDetail = false, Pooling = false };
        _admin = builder.ConnectionString;
        builder.Database = _database;
        Connection = builder.ConnectionString;
    }

    public static async Task<PortalPostgresDatabase> CreateAsync()
    {
        var input = Environment.GetEnvironmentVariable("PORTAL_AUTH_TEST_CONNECTION");
        Assert.True(!string.IsNullOrEmpty(input), "Mandatory PostgreSQL tests require PORTAL_AUTH_TEST_CONNECTION.");
        var database = new PortalPostgresDatabase(input!);
        await using var connection = new NpgsqlConnection(database._admin);
        await connection.OpenAsync();
        Assert.Equal(15, connection.PostgreSqlVersion.Major);
        await using var command = new NpgsqlCommand($"CREATE DATABASE {database._database}", connection);
        await command.ExecuteNonQueryAsync();
        return database;
    }

    public PortalSessionDbContext Context(string? connection = null) => new(new DbContextOptionsBuilder<PortalSessionDbContext>()
        .UseNpgsql(connection ?? Connection).Options);

    public async Task<int> ExecuteAsync(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(Connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        return await command.ExecuteNonQueryAsync();
    }

    public async Task<object?> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await using var connection = new NpgsqlConnection(_admin);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE {_database} WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
    }

    public override string ToString() => nameof(PortalPostgresDatabase);
}
