using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TeacherWebApi.Database;
using Xunit;

namespace TeacherWebApi.Tests;

public sealed class TeacherConcurrencyTests
{
    private const string ConnectionVariable = "TEACHER_CONCURRENCY_TEST_CONNECTION";

    private sealed class PostgresFactAttribute : FactAttribute
    {
        public PostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip = $"Set {ConnectionVariable} to an isolated PostgreSQL test cluster with database creation rights.";
        }
    }

    [PostgresFact]
    public async Task ConcurrentReplacementsLeaveExactlyOneRequestedSet()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable))
        {
            Database = "teacher_concurrency_" + Guid.NewGuid().ToString("N"),
            Pooling = false
        }.ConnectionString;
        await using var provider = new ServiceCollection()
            .AddLogging()
            .AddDbContext<TeacherDbContext>(options => options.UseNpgsql(connection))
            .AddSingleton<TeacherDbService>()
            .BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var service = provider.GetRequiredService<TeacherDbService>();
        var user = Guid.NewGuid().ToString();
        Assert.True(await db.Database.EnsureCreatedAsync());
        try
        {
            var (account, _) = await service.GrantAsync(user, "13800000000", null, [1], default);
            Assert.NotNull(account);
            var requests = Enumerable.Range(0, 12).Select(i => new List<int> { i % 6 + 2 }).ToArray();
            var results = await Task.WhenAll(requests.Select(subjects =>
                service.SetSubjectsByUserIdAsync(user, subjects, default)));
            for (var i = 0; i < results.Length; i++)
                Assert.Equal(requests[i].Single(), Assert.Single(results[i]!.Subjects).Subject);
            var saved = Assert.Single(await service.GetSubjectsByUserIdAsync(user, default));
            Assert.Contains(saved, requests.SelectMany(s => s));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
