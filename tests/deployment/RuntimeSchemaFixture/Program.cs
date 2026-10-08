using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Ruoyu.Study.Mistake.Database;

// Only the isolated launcher supplies this connection. Never print it or provider exceptions.
// Commands: count | seed V | down V, with 1 <= V <= N and N the number of migrations in the assembly.
try
{
    if (args is ["count"])
    {
        // Reads the compiled migrations only; no database connection is opened.
        await using var catalog = new MistakeDbContext(
            new DbContextOptionsBuilder<MistakeDbContext>().UseNpgsql("Host=unused").Options);
        Console.WriteLine(catalog.Database.GetMigrations().Count());
        return 0;
    }
    if (args.Length != 2 || args[0] is not ("seed" or "down") || !int.TryParse(args[1], out var version))
        throw new InvalidOperationException();
    var connection = Environment.GetEnvironmentVariable("RuntimeSchemaFixture__Connection")
        ?? throw new InvalidOperationException();
    await using var context = new MistakeDbContext(
        new DbContextOptionsBuilder<MistakeDbContext>().UseNpgsql(connection).Options);
    var migrations = context.Database.GetMigrations().ToArray();
    if (version < 1 || version > migrations.Length) throw new InvalidOperationException();
    var applied = (await context.Database.GetAppliedMigrationsAsync()).ToArray();
    if (args[0] == "seed")
    {
        if (applied.Length > 0) throw new InvalidOperationException();
        await context.GetService<IMigrator>().MigrateAsync(migrations[version - 1]);
    }
    else
    {
        // Every Down step runs in one transaction: a refused step leaves history and schema exactly as they were.
        if (applied.Length == 0 || version > applied.Length ||
            !applied.SequenceEqual(migrations.Take(applied.Length), StringComparer.Ordinal))
            throw new InvalidOperationException();
        var script = context.GetService<IMigrator>().GenerateScript(
            applied[^1], migrations[version - 1], MigrationsSqlGenerationOptions.NoTransactions);
        var database = context.Database.GetDbConnection();
        await database.OpenAsync();
        await using var transaction = await database.BeginTransactionAsync();
        if (!string.IsNullOrWhiteSpace(script))
        {
            await using var command = database.CreateCommand();
            command.Transaction = transaction;
            command.CommandTimeout = 0;
            command.CommandText = script;
            await command.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }
    Console.WriteLine("PASS exact owned schema operation");
    return 0;
}
catch
{
    Console.WriteLine("FAIL exact owned schema operation");
    return 1;
}
