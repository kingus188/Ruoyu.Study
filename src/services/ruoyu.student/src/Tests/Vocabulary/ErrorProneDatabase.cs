using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using static Ruoyu.Study.Student.Domain.Tests.OverviewTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

internal sealed class ErrorProneDatabase(string admin, string name) : IAsyncDisposable
{
    private readonly string _connection = new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString;
    public Guid StudentId { get; } = Guid.NewGuid();
    public Guid PlanId { get; } = Guid.NewGuid();
    public static async Task<ErrorProneDatabase> CreateAsync()
    {
        var admin = Environment.GetEnvironmentVariable("STUDENT_SCAN_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(admin))
            throw Xunit.Sdk.SkipException.ForSkip("Set STUDENT_SCAN_TEST_CONNECTION to a dedicated PostgreSQL admin connection string.");
        var name = "student_error_prone_" + Guid.NewGuid().ToString("N");
        await using var connection = new NpgsqlConnection(admin);
        await connection.OpenAsync();
        await using (var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection)) await command.ExecuteNonQueryAsync();
        var db = new ErrorProneDatabase(admin, name);
        await using var context = db.Context();
        await context.Database.MigrateAsync();
        context.StudentProfiles.Add(new StudentProfileEntity { Id = db.StudentId, Name = "error-prone", Grade = 3 });
        await context.SaveChangesAsync();
        return db;
    }
    public StudentDbContext Context(DbCommandInterceptor? interceptor = null)
    {
        var builder = new DbContextOptionsBuilder<StudentDbContext>().UseNpgsql(_connection);
        if (interceptor is not null) builder.AddInterceptors(interceptor);
        return new StudentDbContext(builder.Options);
    }
    public async Task AddPlanAsync()
    {
        await using var context = Context();
        var plan = Plan();
        context.VocabPlans.Add(new VocabPlanEntity
        {
            Id = PlanId, StudentId = StudentId, BookId = plan.BookId, UnitIds = JsonSerializer.Serialize(plan.UnitIds),
            DailyNewWords = plan.DailyNewWords, Controller = (int)plan.Controller, ControllerTeacherId = plan.ControllerTeacherId,
            Status = 1, StartDate = plan.StartDate, TotalWords = plan.TotalWords, Version = plan.Version,
            CreatedAt = Now, UpdatedAt = Now,
        });
        await context.SaveChangesAsync();
    }
    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connection); await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection); await command.ExecuteNonQueryAsync();
    }
    public async Task<int> CountAsync(string table)
    {
        await using var connection = new NpgsqlConnection(_connection); await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM " + table, connection);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }
    public async Task<string> FingerprintAsync()
    {
        var values = new List<string>();
        await using var connection = new NpgsqlConnection(_connection); await connection.OpenAsync();
        foreach (var table in new[] { "vocab_plan", "vocab_plan_change", "vocab_memory_card", "vocab_review_log", "vocab_plan_day", "vocab_issued_question", "vocab_attempt" })
        {
            await using var command = new NpgsqlCommand($"SELECT md5(COALESCE(string_agg(row_to_json(t)::text, '' ORDER BY row_to_json(t)::text), '')) FROM {table} t", connection);
            values.Add((await command.ExecuteScalarAsync())?.ToString() ?? "");
        }
        return string.Join("|", values);
    }
    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(admin); await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE \"{name}\" WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
    }
}
