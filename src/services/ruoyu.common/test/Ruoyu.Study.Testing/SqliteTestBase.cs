using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Ruoyu.Study.Testing;

/// <summary>
/// SQLite InMemory 测试基类，封装连接管理。
/// </summary>
public abstract class SqliteTestBase<TDbContext> : IDisposable
    where TDbContext : DbContext
{
    private readonly SqliteConnection _connection;
    protected TDbContext DbContext { get; }

    protected SqliteTestBase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TDbContext>()
            .UseSqlite(_connection)
            .Options;

        DbContext = CreateDbContext(options);
        DbContext.Database.EnsureCreated();
    }

    /// <summary>子类实现此方法创建 DbContext 实例</summary>
    protected abstract TDbContext CreateDbContext(DbContextOptions<TDbContext> options);

    public void Dispose()
    {
        DbContext.Dispose();
        _connection.Close();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }
}
