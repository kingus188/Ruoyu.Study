using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class ProcessingUploadScanPostgresTests
{
    [Fact]
    public async Task ScanKeepsPositionAcrossDeletesAndDefersNewProcessingRecords()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await using var context = database.CreateContext();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);

        var created = DateTimeOffset.UtcNow.AddDays(-1);
        var ids = Enumerable.Range(0, 60).Select(_ => Guid.NewGuid()).OrderDescending().ToArray();
        foreach (var id in ids)
            await database.ExecuteAsync("INSERT INTO image_upload_record (id,student_id,status,image_paths,image_rotations,created_at,version) VALUES (@id,'student-1',2,'[{\"path\":\"uploads/a\",\"type\":\"mistake\"}]','[]',@created,0)",
                new NpgsqlParameter("id", id), new NpgsqlParameter("created", created));
        var laterId = Guid.NewGuid();
        await database.ExecuteAsync("INSERT INTO image_upload_record (id,student_id,status,image_paths,image_rotations,created_at,version) VALUES (@id,'student-1',1,'[]','[]',@created,0)",
            new NpgsqlParameter("id", laterId), new NpgsqlParameter("created", created));

        var scan = new ProcessingUploadScanService(new ImageUploadRecordRepository(context));
        var first = await scan.ScanAsync(null, 50, CancellationToken.None);
        Assert.Equal(50, first.Items.Count);
        Assert.True(first.HasMore);
        Assert.NotNull(first.NextCursor);
        Assert.All(first.Items, item =>
        {
            Assert.Equal("student-1", item.StudentId);
            Assert.Equal("uploads/a", Assert.Single(item.ImageEntries).Path);
        });

        foreach (var id in ids.Take(10))
            await database.ExecuteAsync("DELETE FROM image_upload_record WHERE id=@id", new NpgsqlParameter("id", id));
        foreach (var id in ids.Skip(10).Take(10))
            await database.ExecuteAsync("UPDATE image_upload_record SET status=3 WHERE id=@id", new NpgsqlParameter("id", id));
        await Task.Delay(20);
        await database.ExecuteAsync("UPDATE image_upload_record SET status=2 WHERE id=@id", new NpgsqlParameter("id", laterId));
        var backdatedId = Guid.NewGuid();
        await database.ExecuteAsync("INSERT INTO image_upload_record (id,student_id,status,image_paths,image_rotations,created_at,version) VALUES (@id,'student-1',2,'[]','[]',@created,0)",
            new NpgsqlParameter("id", backdatedId), new NpgsqlParameter("created", created));

        var second = await scan.ScanAsync(first.NextCursor, 50, CancellationToken.None);
        Assert.Equal(10, second.Items.Count);
        Assert.False(second.HasMore);
        Assert.Null(second.NextCursor);
        Assert.Equal(ids.Skip(50).Select(id => id.ToString()).Order(), second.Items.Select(item => item.Id).Order());
        Assert.DoesNotContain(second.Items, item => item.Id == laterId.ToString() || item.Id == backdatedId.ToString());

        var nextCycle = await scan.ScanAsync(null, 100, CancellationToken.None);
        Assert.Contains(nextCycle.Items, item => item.Id == laterId.ToString());
        Assert.Contains(nextCycle.Items, item => item.Id == backdatedId.ToString());
        Assert.Equal(42, nextCycle.Items.Count);

        await Assert.ThrowsAsync<ArgumentException>(() => scan.ScanAsync("invalid", 50, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => scan.ScanAsync(null, 101, CancellationToken.None));
    }

    [Fact]
    public async Task EmptyScanAndCancellationAreDistinct()
    {
        await using var database = await IsolatedDatabase.CreateAsync();
        await using var context = database.CreateContext();
        await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        var scan = new ProcessingUploadScanService(new ImageUploadRecordRepository(context));
        var empty = await scan.ScanAsync(null, 50, CancellationToken.None);
        Assert.Empty(empty.Items);
        Assert.False(empty.HasMore);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scan.ScanAsync(null, 50, cancellation.Token));
    }

    private sealed class IsolatedDatabase : IAsyncDisposable
    {
        private readonly string _admin;
        private readonly string _name;
        private readonly string _connection;

        private IsolatedDatabase(string admin, string name)
        {
            _admin = admin;
            _name = name;
            _connection = new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString;
        }

        public static async Task<IsolatedDatabase> CreateAsync()
        {
            var admin = Environment.GetEnvironmentVariable("STUDENT_SCAN_TEST_CONNECTION");
            if (string.IsNullOrWhiteSpace(admin))
                throw Xunit.Sdk.SkipException.ForSkip("Set STUDENT_SCAN_TEST_CONNECTION to a dedicated PostgreSQL admin connection string.");
            var name = "student_scan_" + Guid.NewGuid().ToString("N");
            await using var connection = new NpgsqlConnection(admin);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
            await command.ExecuteNonQueryAsync();
            return new IsolatedDatabase(admin, name);
        }

        public StudentDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<StudentDbContext>().UseNpgsql(_connection).Options);

        public async Task ExecuteAsync(string sql, params NpgsqlParameter[] parameters)
        {
            await using var connection = new NpgsqlConnection(_connection);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddRange(parameters);
            await command.ExecuteNonQueryAsync();
        }

        public async ValueTask DisposeAsync()
        {
            NpgsqlConnection.ClearAllPools();
            await using var connection = new NpgsqlConnection(_admin);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP DATABASE \"{_name}\" WITH (FORCE)", connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}
