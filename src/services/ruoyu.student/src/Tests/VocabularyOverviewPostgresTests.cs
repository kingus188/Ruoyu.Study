using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;
using Xunit.Abstractions;
using static Ruoyu.Study.Student.Domain.Tests.OverviewTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyOverviewPostgresTests(ITestOutputHelper output)
{
    [Fact]
    public async Task CatalogWaitReleasesDatabaseConnectionAndCancellationKeepsContextUsable()
    {
        await using var database = await Database.CreateAsync();
        await database.AddPlanAsync();
        await using var context = database.Context();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scope = new Scope { BeforeRead = async ct =>
        {
            Assert.Null(context.Database.CurrentTransaction);
            Assert.Equal(System.Data.ConnectionState.Closed, context.Database.GetDbConnection().State);
            entered.TrySetResult();
            await Task.Delay(Timeout.Infinite, ct);
        } };
        using var cancellation = new CancellationTokenSource();
        var request = Service(context, scope).GetAsync(database.StudentId, 480, cancellation.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        Assert.Null(context.Database.CurrentTransaction);
        Assert.Equal(1, await context.StudentProfiles.CountAsync());
    }

    [Fact]
    public async Task RealDatabaseSeparatesStudentsAndCountsEveryDueCardWithoutWrites()
    {
        await using var db = await Database.CreateAsync();
        var other = Guid.NewGuid();
        await db.ExecuteAsync($"INSERT INTO student_profile(id,name,grade,created_at,updated_at) VALUES ('{other}','other',3,now(),now())");
        await using (var seed = db.Context())
        {
            seed.MemoryCards.AddRange(Enumerable.Range(0, 101).Select(i => Entity(db.StudentId, "w" + i, "m", 1)));
            seed.MemoryCards.AddRange(Entity(db.StudentId, "apple", "a", 6.999), Entity(db.StudentId, "apple", "b", 21),
                Entity(db.StudentId, "phrase word", "m", 21), Entity(db.StudentId, "deleted", "m", 30),
                Entity(db.StudentId, "familiar", "m", 7), Entity(db.StudentId, "below", "m", 20.999),
                Entity(db.StudentId, "null", "m", null), Entity(db.StudentId, "a\nb", "c", 1),
                Entity(other, "foreign", "m", 99), Entity(db.StudentId, "future", "m", 1, Now.AddTicks(10)));
            await seed.SaveChangesAsync();
        }
        var before = await db.FingerprintAsync();
        var scope = new Scope();
        await using var context = db.Context();
        var result = await Service(context, scope).GetAsync(db.StudentId);
        Assert.NotNull(result);
        Assert.Equal(3, result.VocabularySize);
        Assert.Equal(new VocabularyOverviewStages(0, 104, 2, 3), result.Stages);
        Assert.Equal(109, result.DueReviews);
        Assert.Null(result.Plan);
        Assert.Equal(0, scope.Reads);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Null(context.Database.CurrentTransaction);
        Assert.Equal(before, await db.FingerprintAsync());
        var foreign = await Service(context, scope).GetAsync(other);
        Assert.NotNull(foreign);
        Assert.Equal(1, foreign.VocabularySize);
        Assert.Equal(1, foreign.DueReviews);
        Assert.Null(await Service(context, scope).GetAsync(Guid.NewGuid()));

        await db.AddPlanAsync();
        scope.Entries = [Entry("apple", "a"), Entry("apple", "new"), Entry("a", "b\nc"), Entry("new", "1"), Entry("new", "2")];
        var activeBefore = await db.FingerprintAsync();
        var active = await Service(context, scope).GetAsync(db.StudentId);
        Assert.NotNull(active);
        Assert.Equal(2, active.Stages.New);
        Assert.Equal(999, active.Plan?.TotalWords);
        Assert.Equal(activeBefore, await db.FingerprintAsync());
    }

    [Fact]
    public async Task ConcurrentPlanAndCardCommitCannotMixDatabaseSnapshots()
    {
        await using var db = await Database.CreateAsync();
        await db.AddPlanAsync();
        await using (var seed = db.Context())
        { seed.MemoryCards.Add(Entity(db.StudentId, "old", "m", 1)); await seed.SaveChangesAsync(); }
        var scope = new Scope { Entries = [Entry("new", "m")], BeforeRead = async _ =>
        {
            await using var writer = db.Context();
            var plan = await writer.VocabPlans.SingleAsync();
            plan.DailyNewWords = 50; plan.Version++;
            writer.MemoryCards.Add(Entity(db.StudentId, "new", "m", 21));
            await writer.SaveChangesAsync();
        } };
        await using var reader = db.Context();
        var result = await Service(reader, scope).GetAsync(db.StudentId);
        Assert.NotNull(result);
        Assert.Equal(20, result.Plan?.DailyNewWords);
        Assert.Equal(3, result.Plan?.Version);
        Assert.Equal(1, result.Stages.New);
        Assert.Equal(0, result.VocabularySize);
        Assert.Equal(1, result.DueReviews);
        scope.BeforeRead = null;
        var next = await Service(reader, scope).GetAsync(db.StudentId);
        Assert.NotNull(next);
        Assert.Equal(50, next.Plan?.DailyNewWords);
        Assert.Equal(4, next.Plan?.Version);
        Assert.Equal(0, next.Stages.New);
        Assert.Equal(1, next.VocabularySize);
        Assert.Equal(2, next.DueReviews);
    }

    [Fact]
    public async Task CatalogFailureAndInFlightDatabaseCancellationReleaseReadOnlyTransaction()
    {
        await using var db = await Database.CreateAsync();
        await db.AddPlanAsync();
        var before = await db.FingerprintAsync();
        var scope = new Scope { BeforeRead = _ => throw new VocabCatalogUnavailableException() };
        await using var context = db.Context();
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => Service(context, scope).GetAsync(db.StudentId));
        Assert.Null(context.Database.CurrentTransaction);
        var interceptor = new Counter { DelayCards = true };
        await using var delayed = db.Context(interceptor);
        scope.BeforeRead = null;
        using var cancel = new CancellationTokenSource();
        var operation = Service(delayed, scope).GetAsync(db.StudentId, 0, cancel.Token);
        await interceptor.CardQueryStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        Assert.Null(delayed.Database.CurrentTransaction);
        Assert.Equal(before, await db.FingerprintAsync());
        // The same context is usable after cancellation and has no ambient transaction.
        Assert.Equal(1, await delayed.StudentProfiles.CountAsync());
    }

    [Fact]
    public async Task CompleteHttpOverviewWith5000CardsAnd20000LogsHasConstantSqlAndBoundedLatency()
    {
        await using var db = await Database.CreateAsync();
        await db.AddPlanAsync();
        await db.ExecuteAsync($"""
            INSERT INTO vocab_memory_card(student_id,word_key,meaning_key,state,stability,difficulty,due_at,reps,lapses,last_reviewed_at,first_learned_at,version)
            SELECT '{db.StudentId}', 'word-'||i, 'm', 2, 21, 5, '2026-10-11T00:00:00Z', 4, 0, now(), now(), 1 FROM generate_series(1,5000) i;
            INSERT INTO vocab_review_log(student_id,word_key,meaning_key,rating,reviewed_at,stability_after,difficulty_after,due_after,elapsed_days)
            SELECT '{db.StudentId}', 'word-'||i, 'm', 3, now(), 21, 5, now(), 1 FROM generate_series(1,5000) i CROSS JOIN generate_series(1,4) j;
            """);
        await using var catalog = await Catalog.CreateAsync();
        var counter = new Counter();
        await using var host = await ApiHost.CreateAsync(services =>
        {
            services.AddScoped(_ => db.Context(counter));
            services.AddScoped<IVocabularyOverviewRepository, VocabularyOverviewRepository>();
            services.AddSingleton<TimeProvider>(new Clock());
            services.AddSingleton(Memory());
            services.AddSingleton<IVocabularyScopeEntryReader>(catalog.Reader);
            services.AddScoped<VocabularyOverviewService>();
        });
        var before = await db.FingerprintAsync();
        var measurements = new List<double>();
        for (var i = 0; i < 6; i++)
        {
            counter.Reset(); catalog.Reset();
            var timer = Stopwatch.StartNew();
            using var response = await host.Client.GetAsync($"/api/vocabulary/students/{db.StudentId}/overview");
            // GetAsync uses ResponseContentRead: the complete HTTP response body is buffered here.
            timer.Stop();
            var validation = Stopwatch.StartNew();
            var envelope = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(5000, envelope.GetProperty("data").GetProperty("vocabularySize").GetInt32());
            Assert.Equal(5000, envelope.GetProperty("data").GetProperty("dueReviews").GetInt32());
            Assert.Equal(100, envelope.GetProperty("data").GetProperty("stages").GetProperty("new").GetInt32());
            measurements.Add(timer.Elapsed.TotalMilliseconds);
            output.WriteLine($"{(i == 0 ? "cold request" : "warm request")} complete HTTP ms={timer.Elapsed.TotalMilliseconds:F2}; with client JSON/assertions ms={timer.Elapsed.TotalMilliseconds + validation.Elapsed.TotalMilliseconds:F2}; SQL={counter.Commands}; catalog pages={catalog.Requests}");
            Assert.Equal(3, counter.Commands); // SET READ ONLY + student/active plan + projected cards.
            Assert.Equal(2, catalog.Requests); // 200 scope entries, size=100, real HTTP client.
            Assert.True(timer.Elapsed.TotalMilliseconds < 500, $"Overview took {timer.Elapsed.TotalMilliseconds:F2} ms.");
        }
        Assert.Equal(5000, await db.CountAsync("vocab_memory_card"));
        Assert.Equal(20000, await db.CountAsync("vocab_review_log"));
        Assert.Equal(before, await db.FingerprintAsync());
        output.WriteLine($"CPU={Environment.ProcessorCount}; framework={System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}; OS={System.Runtime.InteropServices.RuntimeInformation.OSDescription}; range=200 entries/200 words, 100 existing+100 new; loopback catalog/PG15; no production latency inference.");
    }

    private static MemoryCardEntity Entity(Guid student, string word, string meaning, double? stability, DateTimeOffset? due = null) => new()
    {
        StudentId = student, WordKey = word, MeaningKey = meaning, Stability = stability, Difficulty = 5,
        State = 1, DueAt = due ?? Now, Reps = 1, Version = 1, LastReviewedAt = Now, FirstLearnedAt = Now,
    };
    private static VocabularyOverviewService Service(StudentDbContext context, Scope scope) => new(
        new VocabularyOverviewRepository(context), scope, Memory(), new Clock());

    private sealed class Counter : DbCommandInterceptor
    {
        public int Commands { get; private set; }
        public bool DelayCards { get; init; }
        public TaskCompletionSource CardQueryStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Reset() => Commands = 0;
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands++;
            if (DelayCards && command.CommandText.Contains("FROM vocab_memory_card", StringComparison.Ordinal))
            { command.CommandText = "SELECT pg_sleep(30); " + command.CommandText; CardQueryStarted.TrySetResult(); }
            return ValueTask.FromResult(result);
        }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { Commands++; return ValueTask.FromResult(result); }
    }

    private sealed class Catalog(WebApplication app, HttpClient client, string address) : IAsyncDisposable
    {
        public int Requests { get; private set; }
        public IVocabularyScopeEntryReader Reader => new LexarborScopeEntryReader(
            new LexarborClient(client, Options.Create(new LexarborOptions { BaseUrl = address })));
        public void Reset() => Requests = 0;
        public static async Task<Catalog> CreateAsync()
        {
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));
            var app = builder.Build();
            Catalog? fixture = null;
            // Prepare immutable pages before startup: a controlled fast catalog, no Student request warmup.
            var pages = new Dictionary<int, string>();
            for (var page = 1; page <= 2; page++)
            {
                var entries = Enumerable.Range((page - 1) * 100, 100).Select(i =>
                {
                    var word = i < 100 ? "word-" + (i + 1) : "new-" + i;
                    return new LexarborEntry("id-" + i, word, word, null, null, "meaning-" + i,
                        null, "m", "m", null, [new LexarborEntryPosition("u1", 1, "A", "word")]);
                }).ToList();
                pages[page] = JsonSerializer.Serialize(new { success = true, data = new LexarborEntryPage(entries, 2, 200, 200) },
                    new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            app.MapGet("/api/vocabulary-books/{book}/entries", (RequestDelegate)(async context =>
            {
                if (fixture is null) throw new InvalidOperationException("Catalog is not ready.");
                fixture.Requests++;
                var page = int.Parse(context.Request.Query["page"].ToString(), System.Globalization.CultureInfo.InvariantCulture);
                Assert.Equal("100", context.Request.Query["size"].ToString());
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(pages[page], context.RequestAborted);
            }));
            await app.StartAsync();
            var feature = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()
                ?? throw new InvalidOperationException("Server addresses are unavailable.");
            fixture = new Catalog(app, new HttpClient(), feature.Addresses.Single());
            return fixture;
        }
        public async ValueTask DisposeAsync() { client.Dispose(); await app.DisposeAsync(); }
    }

    private sealed class Database(string admin, string name) : IAsyncDisposable
    {
        private readonly string _connection = new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString;
        public Guid StudentId { get; } = Guid.NewGuid();
        public static async Task<Database> CreateAsync()
        {
            var admin = Environment.GetEnvironmentVariable("STUDENT_SCAN_TEST_CONNECTION");
            if (string.IsNullOrWhiteSpace(admin))
                throw Xunit.Sdk.SkipException.ForSkip("Set STUDENT_SCAN_TEST_CONNECTION to a dedicated PostgreSQL admin connection string.");
            var name = "student_overview_" + Guid.NewGuid().ToString("N");
            await using var connection = new NpgsqlConnection(admin);
            await connection.OpenAsync();
            await using (var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection)) await command.ExecuteNonQueryAsync();
            var db = new Database(admin, name);
            await using var context = db.Context();
            await context.Database.MigrateAsync();
            context.StudentProfiles.Add(new StudentProfileEntity { Id = db.StudentId, Name = "overview", Grade = 3 });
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
                Id = plan.Id, StudentId = StudentId, BookId = plan.BookId, UnitIds = JsonSerializer.Serialize(plan.UnitIds),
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
}
