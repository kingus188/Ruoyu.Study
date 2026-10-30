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
using ApiHost = Ruoyu.Study.Student.Domain.Tests.PlanStatsTestSupport.ApiHost;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyPlanStatsPostgresTests(ITestOutputHelper output)
{

    private static VocabularyPlanStatsService Service(StudentDbContext context, Scope scope) => new(
        new VocabularyPlanStatsRepository(context), scope, new Clock());

    private static async Task<Guid> SeedPlanAsync(Database db, Guid student, int status = 1, int total = 10,
        string created = "2026-10-09T00:00:00Z", string updated = "2026-10-11T00:00:00Z", string book = "book")
    {
        var id = Guid.NewGuid();
        await db.ExecuteAsync($"INSERT INTO vocab_plan(id,student_id,book_id,segments,daily_new_words,controller,status,start_date,total_words,version,created_at,updated_at) VALUES ('{id}','{student}','{book}','[{{\"bookId\":\"{book}\",\"unitIds\":null}}]',100,1,{status},'2026-10-01',{total},1,'{created}','{updated}')");
        return id;
    }
    private static async Task SeedCardAsync(Database db, Guid student, string word, string meaning, Guid? first)
    {
        await using var connection = new NpgsqlConnection(db.Connection); await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO vocab_memory_card(student_id,word_key,meaning_key,state,stability,difficulty,due_at,reps,lapses,last_reviewed_at,first_learned_at,version,first_learned_plan_id)
            VALUES (@student,@word,@meaning,2,21,5,now(),4,0,now(),now(),1,@first)
            """, connection);
        command.Parameters.AddWithValue("student", student); command.Parameters.AddWithValue("word", word);
        command.Parameters.AddWithValue("meaning", meaning);
        command.Parameters.AddWithValue("first", NpgsqlTypes.NpgsqlDbType.Uuid, first.HasValue ? first.Value : DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }
    private static Task SeedDayAsync(Database db, Guid plan, string day, bool complete = true) => db.ExecuteAsync($"""
        INSERT INTO vocab_plan_day(plan_id,local_date,new_words_target,new_words_learned,due_in_scope,reviewed_in_scope,completed_at,version,created_at,updated_at)
        VALUES ('{plan}','{day}',100,0,'[]','[]',{(complete ? "now()" : "NULL")},1,now(),now())
        """);

    [Fact]
    public async Task CatalogWaitRunsOutsideTheDatabaseTransaction()
    {
        await using var database = await Database.CreateAsync();
        var plan = await SeedPlanAsync(database, database.StudentId);
        await using var context = database.Context();
        var scope = new Scope { BeforeRead = _ =>
        {
            Assert.Null(context.Database.CurrentTransaction);
            Assert.Equal(System.Data.ConnectionState.Closed, context.Database.GetDbConnection().State);
            return Task.CompletedTask;
        } };
        Assert.False(Assert.Single(await Service(context, scope).GetAsync([plan])).Missing);
    }

    [Fact]
    public async Task ExactCompositeKeysFirstPlanAndCalendarWindowAreReadOnlyAndStudentIsolated()
    {
        await using var db = await Database.CreateAsync();
        var other = Guid.NewGuid();
        await db.ExecuteAsync($"INSERT INTO student_profile(id,name,grade,created_at,updated_at) VALUES ('{other}','other',3,now(),now())");
        var current = await SeedPlanAsync(db, db.StudentId, total: 2);
        var old = await SeedPlanAsync(db, db.StudentId, status: 2, created: "2026-10-09T23:30:00Z", updated: "2026-10-10T00:30:00Z", book: "second-book");
        var foreign = await SeedPlanAsync(db, other);
        await SeedCardAsync(db, db.StudentId, "apple", "a", old); await SeedCardAsync(db, db.StudentId, "apple", "b", old);
        await SeedCardAsync(db, db.StudentId, "phrase word", "m", current); await SeedCardAsync(db, db.StudentId, "null", "m", null);
        await SeedCardAsync(db, db.StudentId, "a\nb", "c", old); await SeedCardAsync(db, db.StudentId, "deleted", "m", old);
        await SeedCardAsync(db, other, "foreign", "m", current);
        foreach (var day in new[] { "2026-10-08", "2026-10-09", "2026-10-11", "2026-10-12" }) await SeedDayAsync(db, current, day);
        await SeedDayAsync(db, current, "2026-10-10", false);
        await SeedDayAsync(db, old, "2026-10-09"); await SeedDayAsync(db, old, "2026-10-10"); await SeedDayAsync(db, old, "2026-10-11");
        var scope = new Scope
        {
            Entries = [Entry("apple", "a"), Entry("apple", "a"), Entry("apple", "b"), Entry("phrase word", "m"),
            Entry("null", "m"), Entry("a", "b\nc"), Entry("foreign", "m"), Entry("unlearned", "m")]
        };
        var before = await db.FingerprintAsync(); var counter = new Counter();
        await using var context = db.Context(counter);
        var results = await Service(context, scope).GetAsync([foreign, old, current, Guid.NewGuid(), current]);
        Assert.Equal(4, results.Count); Assert.Equal(1, results[0].LearnedWords); Assert.Equal(1, results[0].PreviouslyLearnedWords);
        Assert.Equal(3, results[2].LearnedWords); Assert.Equal(1, results[2].PreviouslyLearnedWords); Assert.Equal(1.5, results[2].LearningProgress);
        Assert.Equal(2, results[2].CheckInDays); Assert.Equal(3, results[2].ElapsedDays); Assert.Equal(2d / 3, results[2].CheckInRate);
        Assert.Equal(1, results[1].ElapsedDays); Assert.Equal(1, results[1].CheckInDays); Assert.True(results[3].Missing);
        Assert.Equal(4, counter.Selects); Assert.Equal(6, counter.Commands); Assert.Equal(2, scope.Reads);
        Assert.Empty(context.ChangeTracker.Entries()); Assert.Null(context.Database.CurrentTransaction);
        Assert.Equal(before, await db.FingerprintAsync());
        var east = await Service(context, scope).GetAsync([old], 840); Assert.Equal(1, east[0].ElapsedDays); Assert.Equal(1, east[0].CheckInDays);
        var west = await Service(context, scope).GetAsync([old], -720); Assert.Equal(1, west[0].ElapsedDays); Assert.Equal(1, west[0].CheckInDays);
    }
    [Fact]
    public async Task SharedScopesCountMixedFirstOwnersWithoutCrossingStudents()
    {
        await using var db = await Database.CreateAsync();
        var other = Guid.NewGuid();
        await db.ExecuteAsync($"INSERT INTO student_profile(id,name,grade,created_at,updated_at) VALUES ('{other}','other',3,now(),now())");
        var first = await SeedPlanAsync(db, db.StudentId, status: 3);
        var second = await SeedPlanAsync(db, db.StudentId, status: 3);
        var foreign = await SeedPlanAsync(db, other, status: 3);
        await SeedCardAsync(db, db.StudentId, "mixed", "a", first);
        await SeedCardAsync(db, db.StudentId, "mixed", "b", second);
        await SeedCardAsync(db, db.StudentId, "own", "a", first);
        await SeedCardAsync(db, db.StudentId, "own", "b", null);
        await SeedCardAsync(db, db.StudentId, "legacy", "a", null);
        await SeedCardAsync(db, db.StudentId, "outside", "a", second);
        await SeedCardAsync(db, other, "mixed", "a", foreign);
        var scope = new Scope { Entries = [Entry("mixed", "a"), Entry("mixed", "b"),
            Entry("own", "a"), Entry("own", "b"), Entry("legacy", "a")] };
        var before = await db.FingerprintAsync();
        var counter = new Counter();
        await using var context = db.Context(counter);
        var results = await Service(context, scope).GetAsync([first, second, foreign]);
        Assert.Equal(new int?[] { 3, 3, 1 }, results.Select(result => result.LearnedWords));
        Assert.Equal(new int?[] { 1, 2, 0 }, results.Select(result => result.PreviouslyLearnedWords));
        Assert.Equal(1, scope.Reads);
        Assert.Equal(4, counter.Selects); Assert.Equal(6, counter.Commands);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(before, await db.FingerprintAsync());
    }

    [Fact]
    public async Task ArchivedCheckInsDeduplicateBeforeCreationAndRespectStudentStatusAndToday()
    {
        await using var db = await Database.CreateAsync();
        var other = Guid.NewGuid();
        await db.ExecuteAsync($"INSERT INTO student_profile(id,name,grade,created_at,updated_at) VALUES ('{other}','other',3,now(),now())");
        var current = await SeedPlanAsync(db, db.StudentId);
        var ended = await SeedPlanAsync(db, db.StudentId, status: 3);
        var foreign = await SeedPlanAsync(db, other);
        await SeedDayAsync(db, current, "2026-10-09");
        await SeedDayAsync(db, current, "2026-10-11");
        await SeedDayAsync(db, ended, "2026-10-09");
        await db.ExecuteAsync($$"""
            INSERT INTO vocab_plan_legacy_history(source_plan_id,student_id,target_plan_id,status,started_at,ended_at,completed_days)
            VALUES ('{{Guid.NewGuid()}}','{{db.StudentId}}','{{current}}',2,'2026-10-07T00:00:00Z','2026-10-12T00:00:00Z',
              '[{"date":"2026-10-08","completedAt":"2026-10-08T12:00:00Z"},{"date":"2026-10-09","completedAt":"2026-10-09T12:00:00Z"},{"date":"2026-10-12","completedAt":"2026-10-12T12:00:00Z"}]'),
            ('{{Guid.NewGuid()}}','{{other}}','{{foreign}}',2,'2026-10-07T00:00:00Z','2026-10-08T00:00:00Z',
              '[{"date":"2026-10-07","completedAt":"2026-10-07T12:00:00Z"}]');
            """);
        var before = await db.FingerprintAsync();
        await using var context = db.Context();
        var results = await Service(context, new Scope()).GetAsync([current, ended, foreign]);
        Assert.Equal(3, results[0].CheckInDays);
        Assert.Equal(3, results[0].ElapsedDays);
        Assert.Equal(1, results[1].CheckInDays);
        Assert.Equal(1, results[2].CheckInDays);
        Assert.Equal(before, await db.FingerprintAsync());
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task ConcurrentCommitDuringScopeReadCannotMixPlanCardsAndDaysAcrossSnapshot()
    {
        await using var db = await Database.CreateAsync(); var plan = await SeedPlanAsync(db, db.StudentId);
        await SeedCardAsync(db, db.StudentId, "old", "m", plan); await SeedDayAsync(db, plan, "2026-10-09");
        var scope = new Scope
        {
            Entries = [Entry("old", "m"), Entry("new", "m")],
            BeforeRead = async _ =>
            {
                await db.ExecuteAsync($"UPDATE vocab_plan SET total_words=20,version=2 WHERE id='{plan}'");
                await SeedCardAsync(db, db.StudentId, "new", "m", plan); await SeedDayAsync(db, plan, "2026-10-11");
            }
        };
        await using var context = db.Context(); var first = Assert.Single(await Service(context, scope).GetAsync([plan]));
        Assert.Equal(20, first.TotalWords); Assert.Equal(2, first.LearnedWords); Assert.Equal(2, first.CheckInDays);
        scope.BeforeRead = null; var second = Assert.Single(await Service(context, scope).GetAsync([plan]));
        Assert.Equal(20, second.TotalWords); Assert.Equal(2, second.LearnedWords); Assert.Equal(2, second.CheckInDays);
    }
    [Fact]
    public async Task CatalogFailureMissingPlansAndInFlightSqlCancellationReleaseSnapshotWithoutWrites()
    {
        await using var db = await Database.CreateAsync(); var plan = await SeedPlanAsync(db, db.StudentId);
        var before = await db.FingerprintAsync(); var scope = new Scope { Entries = [Entry("old", "m")], BeforeRead = _ => throw new VocabCatalogUnavailableException() };
        await using var context = db.Context();
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => Service(context, scope).GetAsync([plan]));
        Assert.Null(context.Database.CurrentTransaction);
        var count = new Counter(); await using var missingContext = db.Context(count);
        Assert.True(Assert.Single(await Service(missingContext, scope).GetAsync([Guid.NewGuid()])).Missing);
        Assert.Equal(1, count.Selects); Assert.Equal(1, scope.Reads);
        scope.BeforeRead = null; var interceptor = new Counter { DelayCards = true }; await using var delayed = db.Context(interceptor);
        using var cancel = new CancellationTokenSource(); var task = Service(delayed, scope).GetAsync([plan], 0, cancel.Token);
        await interceptor.CardQueryStarted.Task.WaitAsync(TimeSpan.FromSeconds(5)); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task); Assert.Null(delayed.Database.CurrentTransaction);
        Assert.Equal(1, await delayed.StudentProfiles.CountAsync()); Assert.Equal(before, await db.FingerprintAsync());
    }
    [Fact]
    public Task ColdSinglePlanCompleteHttpUnder500ms() => PerformanceAsync(1);
    [Fact]
    public Task Cold100PlansCompleteHttpUnder500ms() => PerformanceAsync(100);
    private async Task PerformanceAsync(int size)
    {
        await using var db = await Database.CreateAsync();
        var plans = new List<Guid>();
        for (var i = 0; i < size; i++) plans.Add(await SeedPlanAsync(db, db.StudentId, status: 3, total: 200));
        await db.ExecuteAsync($"""
            INSERT INTO vocab_memory_card(student_id,word_key,meaning_key,state,stability,difficulty,due_at,reps,lapses,last_reviewed_at,first_learned_at,version,first_learned_plan_id)
            SELECT '{db.StudentId}', 'word-'||i, 'm', 2,21,5,now(),4,0,now(),now(),1,'{plans[0]}' FROM generate_series(1,5000) i;
            INSERT INTO vocab_review_log(student_id,word_key,meaning_key,rating,reviewed_at,stability_after,difficulty_after,due_after,elapsed_days)
            SELECT '{db.StudentId}', 'word-'||i, 'm',3,now(),21,5,now(),1 FROM generate_series(1,5000) i CROSS JOIN generate_series(1,4) j;
            """);
        foreach (var plan in plans) await SeedDayAsync(db, plan, "2026-10-09");
        await using var catalog = await Catalog.CreateAsync(); var counter = new Counter();
        await using var host = await ApiHost.CreateAsync(services =>
        {
            services.AddScoped(_ => db.Context(counter)); services.AddScoped<IVocabularyPlanStatsRepository, VocabularyPlanStatsRepository>();
            services.AddSingleton<TimeProvider>(new Clock()); services.AddSingleton<IVocabularyScopeEntryReader>(catalog.Reader);
            services.AddScoped<VocabularyPlanStatsService>();
        });
        var before = await db.FingerprintAsync();
        for (var iteration = 0; iteration < 6; iteration++)
        {
            counter.Reset(); catalog.Reset(); var timer = Stopwatch.StartNew();
            using var response = await host.Client.PostAsJsonAsync("/api/vocabulary/plans/stats", new { planIds = plans });
            // Default completion buffers the entire response body, with request serialization included.
            timer.Stop(); var validation = Stopwatch.StartNew();
            var data = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Equal(size, data.GetArrayLength());
            for (var i = 0; i < size; i++)
            {
                Assert.Equal(plans[i], data[i].GetProperty("planId").GetGuid());
                Assert.Equal(100, data[i].GetProperty("learnedWords").GetInt32());
                Assert.Equal(i == 0 ? 0 : 100, data[i].GetProperty("previouslyLearnedWords").GetInt32());
                Assert.Equal(.5, data[i].GetProperty("learningProgress").GetDouble());
            }
            output.WriteLine($"plans={size}; {(iteration == 0 ? "cold" : "warm")} complete HTTP ms={timer.Elapsed.TotalMilliseconds:F2}; with JSON/assertions ms={timer.Elapsed.TotalMilliseconds + validation.Elapsed.TotalMilliseconds:F2}; SELECT={counter.Selects}; commands={counter.Commands}; scopes=1; catalog pages={catalog.Requests}; SQLms=[{string.Join(",", counter.SqlMilliseconds.Select(t => t.ToString("F2")))}]");
            Assert.Equal(4, counter.Selects); Assert.Equal(6, counter.Commands); Assert.Equal(2, catalog.Requests);
            Assert.True(timer.Elapsed.TotalMilliseconds < 500, $"Complete HTTP took {timer.Elapsed.TotalMilliseconds:F2} ms.");
        }
        Assert.Equal(before, await db.FingerprintAsync()); Assert.Equal(5000, await db.CountAsync("vocab_memory_card")); Assert.Equal(20000, await db.CountAsync("vocab_review_log"));
        output.WriteLine($"CPU={Environment.ProcessorCount}; {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}; {System.Runtime.InteropServices.RuntimeInformation.OSDescription}; isolated loopback PG15/catalog; 200 scope entries / 2 pages, 100 matching words; no production SLO claim.");
    }
    private sealed class Counter : DbCommandInterceptor
    {
        public int Commands { get; private set; }
        public int Selects { get; private set; }
        public List<double> SqlMilliseconds { get; } = [];
        public bool DelayCards { get; init; }
        public TaskCompletionSource CardQueryStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Reset() { Commands = 0; Selects = 0; SqlMilliseconds.Clear(); }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands++; Selects++;
            if (DelayCards && command.CommandText.Contains("JOIN vocab_memory_card", StringComparison.Ordinal))
            { command.CommandText = "SELECT pg_sleep(30); " + command.CommandText; CardQueryStarted.TrySetResult(); }
            return ValueTask.FromResult(result);
        }
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        { SqlMilliseconds.Add(eventData.Duration.TotalMilliseconds); return ValueTask.FromResult(result); }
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
        public readonly string Connection = new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString;
        public Guid StudentId { get; } = Guid.NewGuid();
        public static async Task<Database> CreateAsync()
        {
            var admin = Environment.GetEnvironmentVariable("STUDENT_SCAN_TEST_CONNECTION");
            if (string.IsNullOrWhiteSpace(admin))
                throw Xunit.Sdk.SkipException.ForSkip("Set STUDENT_SCAN_TEST_CONNECTION to a dedicated PostgreSQL admin connection string.");
            var name = "student_planstats_" + Guid.NewGuid().ToString("N");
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
            var builder = new DbContextOptionsBuilder<StudentDbContext>().UseNpgsql(Connection);
            if (interceptor is not null) builder.AddInterceptors(interceptor);
            return new StudentDbContext(builder.Options);
        }
        public async Task AddPlanAsync()
        {
            await using var context = Context();
            var plan = Plan();
            context.VocabPlans.Add(new VocabPlanEntity
            {
                Id = plan.Id,
                StudentId = StudentId,
                BookId = plan.BookId,
                UnitIds = JsonSerializer.Serialize(plan.UnitIds),
                DailyNewWords = plan.DailyNewWords,
                Controller = (int)plan.Controller,
                ControllerTeacherId = plan.ControllerTeacherId,
                Status = 1,
                StartDate = plan.StartDate,
                TotalWords = plan.TotalWords,
                Version = plan.Version,
                CreatedAt = Now,
                UpdatedAt = Now,
            });
            await context.SaveChangesAsync();
        }
        public async Task ExecuteAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(Connection); await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection); await command.ExecuteNonQueryAsync();
        }
        public async Task<int> CountAsync(string table)
        {
            await using var connection = new NpgsqlConnection(Connection); await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT count(*) FROM " + table, connection);
            return Convert.ToInt32(await command.ExecuteScalarAsync());
        }
        public async Task<string> FingerprintAsync()
        {
            var values = new List<string>();
            await using var connection = new NpgsqlConnection(Connection); await connection.OpenAsync();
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
