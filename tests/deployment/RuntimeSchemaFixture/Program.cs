using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Ruoyu.Study.Mistake.Database;

// Only the isolated launcher supplies this connection. Never print it or provider exceptions.
try
{
    if (args.Length != 2 || args[0] is not ("seed" or "down") ||
        !int.TryParse(args[1], out var version) || version is < 1 or > 9)
        throw new InvalidOperationException();
    var connection = Environment.GetEnvironmentVariable("RuntimeSchemaFixture__Connection")
        ?? throw new InvalidOperationException();
    await using var context = new MistakeDbContext(
        new DbContextOptionsBuilder<MistakeDbContext>().UseNpgsql(connection).Options);
    var migrations = context.Database.GetMigrations().ToArray();
    if (migrations.Length != 9) throw new InvalidOperationException();
    if (args[0] == "seed" && (await context.Database.GetAppliedMigrationsAsync()).Any())
        throw new InvalidOperationException();
    await context.GetService<IMigrator>().MigrateAsync(migrations[version - 1]);
    Console.WriteLine("PASS exact owned schema operation");
    return 0;
}
catch
{
    Console.WriteLine("FAIL exact owned schema operation");
    return 1;
}
