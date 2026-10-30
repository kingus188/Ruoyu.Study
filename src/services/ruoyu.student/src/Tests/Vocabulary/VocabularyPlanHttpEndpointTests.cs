using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKLY0N plan endpoint HTTP tests (self-hosted Kestrel + InMemory DbContext): GET plan returns
/// active.teacherAdjustedAt (latest teacher update time, or null); latestFinished and the
/// create/update/adopt/release/end/batch-get responses keep the original plan shape; a failed
/// teacherAdjustedAt query fails the whole response; request cancellation reaches the query.
/// </summary>
public sealed class VocabularyPlanHttpEndpointTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid TeacherA = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid TeacherB = Guid.Parse("00000000-0000-0000-0000-0000000000b2");

    private static readonly string[] PlanFields =
    [
        "id", "studentId", "bookId", "unitIds", "segments", "dailyNewWords", "controller", "controllerTeacherId",
        "status", "startDate", "totalWords", "version", "createdAt", "updatedAt",
    ];

    [Fact]
    public async Task CurrentSettingsKeepNullWirePlaceholderWithoutExposingRetiredPlans()
    {
        await using var fixture = await Fixture.CreateAsync();
        var student = Guid.NewGuid();
        var retired = await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/students/{student}/plans",
            new { actor = new { type = "student" }, bookId = "retired-book", dailyNewWords = 20 });
        await fixture.SeedHistoricalEndAsync(retired.GetProperty("id").GetGuid());
        var empty = await fixture.GetPlanDataAsync(student);
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("active").ValueKind);
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("latestFinished").ValueKind);
        var current = await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/students/{student}/plans",
            new { actor = new { type = "student" }, segments = new[] { new { bookId = "current-book" } }, dailyNewWords = 12 });
        var data = await fixture.GetPlanDataAsync(student);
        Assert.Equal(current.GetProperty("id").GetGuid(), data.GetProperty("active").GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("latestFinished").ValueKind);
    }

    [Fact]
    public async Task EmptyScopeIsRejectedOnCreateAndUpdate()
    {
        await using var fixture = await Fixture.CreateAsync();
        var student = Guid.NewGuid();
        var rejected = await fixture.SendRawAsync(HttpMethod.Post, $"/api/vocabulary/students/{student}/plans", new
        {
            actor = new { type = "student" }, segments = Array.Empty<object>(), dailyNewWords = 12,
        });
        Assert.Equal((HttpStatusCode.BadRequest, "VOCAB_PLAN_SCOPE_INVALID"), rejected);
        Assert.Equal(JsonValueKind.Null, (await fixture.GetPlanDataAsync(student)).GetProperty("active").ValueKind);
        var created = await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/students/{student}/plans",
            new { actor = new { type = "student" }, bookId = "book-new", dailyNewWords = 12 });
        var cleared = await fixture.SendRawAsync(HttpMethod.Put, $"/api/vocabulary/plans/{created.GetProperty("id").GetGuid()}", new
        {
            actor = new { type = "teacher", teacherId = TeacherA }, version = 0, segments = Array.Empty<object>(),
        });
        Assert.Equal((HttpStatusCode.BadRequest, "VOCAB_PLAN_SCOPE_INVALID"), cleared);
        var active = (await fixture.GetPlanDataAsync(student)).GetProperty("active");
        Assert.Equal(["book-new"], active.GetProperty("segments").EnumerateArray().Select(segment => segment.GetProperty("bookId").GetString()));
        Assert.Equal(0, active.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task ActiveTeacherAdjustedAtFollowsOnlyTeacherUpdates()
    {
        await using var fixture = await Fixture.CreateAsync();
        var student = Guid.NewGuid();

        var created = await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/students/{student}/plans",
            new { actor = new { type = "student" }, bookId = "book-1", dailyNewWords = 20 });
        var planId = created.GetProperty("id").GetGuid();
        Assert.Null(await fixture.ReadActiveTeacherAdjustedAtAsync(student));

        // adopt / release are control changes, not parameter adjustments.
        await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/plans/{planId}/adopt", new { teacherId = TeacherA, version = 0 });
        await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/plans/{planId}/release", new { teacherId = TeacherA, version = 1 });
        Assert.Null(await fixture.ReadActiveTeacherAdjustedAtAsync(student));

        // A student's own update does not count.
        await fixture.SendAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}",
            new { actor = new { type = "student" }, version = 2, dailyNewWords = 25 });
        Assert.Null(await fixture.ReadActiveTeacherAdjustedAtAsync(student));

        // Teacher update on a student-created plan sets it to that change's created_at (UTC) and transfers control.
        await fixture.SendAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}",
            new { actor = new { type = "teacher", teacherId = TeacherA }, version = 3, dailyNewWords = 30 });
        var firstTeacherUpdate = await fixture.LatestTeacherUpdateRowAsync(planId);
        var afterTeacher = await fixture.ReadActiveTeacherAdjustedAtAsync(student);
        Assert.Equal(firstTeacherUpdate, afterTeacher);
        Assert.Equal(TimeSpan.Zero, afterTeacher!.Value.Offset);

        // A later student update keeps the teacher's time.
        await Task.Delay(5);
        await fixture.SendAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}",
            new { actor = new { type = "student" }, version = 4, dailyNewWords = 35 });
        Assert.Equal(firstTeacherUpdate, await fixture.ReadActiveTeacherAdjustedAtAsync(student));

        // Another teacher update moves it to the newest teacher update.
        await Task.Delay(5);
        await fixture.SendAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}",
            new { actor = new { type = "teacher", teacherId = TeacherB }, version = 5, bookId = "book-2" });
        var secondTeacherUpdate = await fixture.LatestTeacherUpdateRowAsync(planId);
        Assert.True(secondTeacherUpdate > firstTeacherUpdate);
        Assert.Equal(secondTeacherUpdate, await fixture.ReadActiveTeacherAdjustedAtAsync(student));

        Assert.Equal((HttpStatusCode.Conflict, "VOCAB_ROUTINE_CONTINUOUS"), await fixture.SendRawAsync(
            HttpMethod.Post, $"/api/vocabulary/plans/{planId}/end", new { actor = new { type = "teacher", teacherId = TeacherA } }));
        Assert.Equal(secondTeacherUpdate, await fixture.ReadActiveTeacherAdjustedAtAsync(student));
    }

    [Fact]
    public async Task SegmentsRoundTripAndLegacyFieldsMirrorTheFirstSegment()
    {
        await using var fixture = await Fixture.CreateAsync();
        var student = Guid.NewGuid();

        var created = await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/students/{student}/plans", new
        {
            actor = new { type = "teacher", teacherId = TeacherA },
            segments = new object[] { new { bookId = "book-a", unitIds = new[] { "u1" } } },
            dailyNewWords = 20,
        });
        var planId = created.GetProperty("id").GetGuid();
        Assert.Equal("book-a", created.GetProperty("bookId").GetString());
        Assert.Equal("u1", Assert.Single(created.GetProperty("unitIds").EnumerateArray()).GetString());

        // The student may append units and a book on the teacher-controlled plan (scenario 22).
        var expanded = await fixture.SendAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}", new
        {
            actor = new { type = "student" }, version = 0,
            segments = new object[] { new { bookId = "book-a", unitIds = new[] { "u1", "u2" } }, new { bookId = "book-b", unitIds = (string[]?)null } },
        });
        var segments = expanded.GetProperty("segments").EnumerateArray().ToArray();
        Assert.Equal(["book-a", "book-b"], segments.Select(segment => segment.GetProperty("bookId").GetString()));
        Assert.Equal(JsonValueKind.Null, segments[1].GetProperty("unitIds").ValueKind);
        Assert.Equal("book-a", expanded.GetProperty("bookId").GetString());
        Assert.Equal("Teacher", expanded.GetProperty("controller").GetString());

        // Removing a unit while appending is not an expansion (scenario 23); duplicate books are invalid.
        var forbidden = await fixture.SendRawAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}", new
        {
            actor = new { type = "student" }, version = 1,
            segments = new object[] { new { bookId = "book-a", unitIds = new[] { "u1" } }, new { bookId = "book-b" }, new { bookId = "book-c" } },
        });
        Assert.Equal((HttpStatusCode.Forbidden, "VOCAB_PLAN_FORBIDDEN"), forbidden);
        var duplicate = await fixture.SendRawAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}", new
        {
            actor = new { type = "teacher", teacherId = TeacherA }, version = 1,
            segments = new object[] { new { bookId = "book-a" }, new { bookId = "book-a" } },
        });
        Assert.Equal((HttpStatusCode.BadRequest, "VOCAB_PLAN_SCOPE_INVALID"), duplicate);
        var empty = await fixture.SendRawAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}", new
        {
            actor = new { type = "student" }, version = 1, segments = Array.Empty<object>(),
        });
        Assert.Equal((HttpStatusCode.BadRequest, "VOCAB_PLAN_SCOPE_INVALID"), empty);

        // A legacy bookId-only update changes the first segment and keeps the appended book.
        var legacy = await fixture.SendAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}",
            new { actor = new { type = "teacher", teacherId = TeacherA }, version = 1, bookId = "book-z" });
        Assert.Equal(["book-z", "book-b"], legacy.GetProperty("segments").EnumerateArray().Select(segment => segment.GetProperty("bookId").GetString()));

        // A student cannot end the teacher-controlled plan.
        Assert.Equal((HttpStatusCode.Conflict, "VOCAB_ROUTINE_CONTINUOUS"), await fixture.SendRawAsync(HttpMethod.Post,
            $"/api/vocabulary/plans/{planId}/end", new { actor = new { type = "student" } }));
    }

    [Fact]
    public async Task TeacherCreatedPlanStartsWithoutTeacherAdjustmentAndTeacherUpdateCounts()
    {
        await using var fixture = await Fixture.CreateAsync();
        var student = Guid.NewGuid();

        var created = await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/students/{student}/plans",
            new { actor = new { type = "teacher", teacherId = TeacherA }, bookId = "book-1", dailyNewWords = 20 });
        var planId = created.GetProperty("id").GetGuid();
        Assert.Null(await fixture.ReadActiveTeacherAdjustedAtAsync(student));

        await fixture.SendAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}",
            new { actor = new { type = "teacher", teacherId = TeacherA }, version = 0, dailyNewWords = 15 });
        Assert.Equal(await fixture.LatestTeacherUpdateRowAsync(planId), await fixture.ReadActiveTeacherAdjustedAtAsync(student));
    }

    [Fact]
    public async Task OtherPlanResponsesKeepTheirShapeWithoutTeacherAdjustedAt()
    {
        await using var fixture = await Fixture.CreateAsync();
        var student = Guid.NewGuid();

        var created = await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/students/{student}/plans",
            new { actor = new { type = "student" }, bookId = "book-1", dailyNewWords = 20 });
        var planId = created.GetProperty("id").GetGuid();
        var updated = await fixture.SendAsync(HttpMethod.Put, $"/api/vocabulary/plans/{planId}",
            new { actor = new { type = "teacher", teacherId = TeacherA }, version = 0, dailyNewWords = 30 });
        var adopted = await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/plans/{planId}/adopt", new { teacherId = TeacherA, version = 1 });
        var released = await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/plans/{planId}/release", new { teacherId = TeacherA, version = 2 });
        var batch = await fixture.SendAsync(HttpMethod.Post, "/api/vocabulary/plans/batch-get", new { planIds = new[] { planId } });

        // GET plan: active = the same fields plus teacherAdjustedAt (non-null after the teacher update).
        var active = (await fixture.GetPlanDataAsync(student)).GetProperty("active");
        Assert.Equal(PlanFields.Append("teacherAdjustedAt").ToArray(), PropertyNames(active));
        Assert.Equal(JsonValueKind.String, active.GetProperty("teacherAdjustedAt").ValueKind);

        Assert.Equal((HttpStatusCode.Conflict, "VOCAB_ROUTINE_CONTINUOUS"), await fixture.SendRawAsync(HttpMethod.Post, $"/api/vocabulary/plans/{planId}/end", new { actor = new { type = "student" } }));

        foreach (var plan in new[] { created, updated, adopted, released, Assert.Single(batch.GetProperty("plans").EnumerateArray()) })
        {
            Assert.Equal(PlanFields, PropertyNames(plan));
        }
    }

    [Fact]
    public async Task TeacherAdjustedAtQueryFailureFailsTheWholePlanResponse()
    {
        await using var fixture = await Fixture.CreateAsync();
        var student = Guid.NewGuid();
        await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/students/{student}/plans",
            new { actor = new { type = "student" }, bookId = "book-1", dailyNewWords = 20 });
        fixture.Changes.BeforeQuery = _ => throw new InvalidOperationException("query failed");

        using var response = await fixture.Client.GetAsync($"/api/vocabulary/students/{student}/plan");

        // GET plan has no domain error mapping: an unexpected failure stays a 500 without partial data.
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("\"active\"", raw, StringComparison.Ordinal);

        // Without an active plan the query is not issued at all.
        using var empty = await fixture.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/plan");
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
    }

    [Fact]
    public async Task RequestCancellationReachesTheTeacherAdjustedAtQuery()
    {
        await using var fixture = await Fixture.CreateAsync();
        var student = Guid.NewGuid();
        await fixture.SendAsync(HttpMethod.Post, $"/api/vocabulary/students/{student}/plans",
            new { actor = new { type = "student" }, bookId = "book-1", dailyNewWords = 20 });
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Changes.BeforeQuery = async token =>
        {
            started.SetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            catch (OperationCanceledException)
            {
                canceled.SetResult();
                throw;
            }
        };

        using var cancel = new CancellationTokenSource();
        var request = fixture.Client.GetAsync($"/api/vocabulary/students/{student}/plan", cancel.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancel.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static string[] PropertyNames(JsonElement element) =>
        element.EnumerateObject().Select(property => property.Name).ToArray();

    private sealed class FixedCountScopeReader : IVocabularyPlanScopeReader
    {
        public Task<VocabularyPlanScope> ReadScopeAsync(IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken = default) =>
            Task.FromResult(new VocabularyPlanScope(10));
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly StudentDbContext _dbContext;

        private Fixture(WebApplication app, HttpClient client, StudentDbContext dbContext, ProbeChangeRepository changes)
        {
            _app = app;
            _dbContext = dbContext;
            Client = client;
            Changes = changes;
        }

        public HttpClient Client { get; }

        public ProbeChangeRepository Changes { get; }

        public async Task SeedHistoricalEndAsync(Guid id)
        {
            var plan = await _dbContext.VocabPlans.SingleAsync(p => p.Id == id);
            plan.Status = (int)VocabPlanStatus.Ended;
            await _dbContext.SaveChangesAsync();
        }

        public static async Task<Fixture> CreateAsync()
        {
            var options = new DbContextOptionsBuilder<StudentDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var dbContext = new StudentDbContext(options);
            dbContext.Database.EnsureCreated();
            var changes = new ProbeChangeRepository(dbContext);

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Production",
                ContentRootPath = Path.GetTempPath(),
            });
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));
            builder.Services.AddSingleton<ILexarborClient>(_ => Moq.Mock.Of<ILexarborClient>());
            builder.Services.AddScoped<IVocabPlanRepository>(_ => new VocabPlanRepository(dbContext));
            builder.Services.AddScoped<IVocabPlanChangeRepository>(_ => changes);
            builder.Services.AddScoped<IVocabPlanDayRepository>(_ => new VocabPlanDayRepository(dbContext));
            builder.Services.AddScoped<IVocabularyPlanScopeReader>(_ => new FixedCountScopeReader());
            builder.Services.AddScoped<IUnitOfWork>(_ => new UnitOfWork(dbContext));
            builder.Services.AddScoped<VocabularyPlanService>();

            var app = builder.Build();
            app.MapVocabularyPlanHttpEndpoints();
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new Fixture(app, new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(5) }, dbContext, changes);
        }

        /// <summary>Sends a request and returns its status code and error code.</summary>
        public async Task<(HttpStatusCode Status, string? Code)> SendRawAsync(HttpMethod method, string path, object body)
        {
            using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
            using var response = await Client.SendAsync(request);
            var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
            return (response.StatusCode, envelope.TryGetProperty("code", out var code) ? code.GetString() : null);
        }

        /// <summary>Sends a request that must succeed and returns its data element.</summary>
        public async Task<JsonElement> SendAsync(HttpMethod method, string path, object body)
        {
            using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
            using var response = await Client.SendAsync(request);
            var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
            Assert.True(response.IsSuccessStatusCode, $"{method} {path} -> {(int)response.StatusCode} {envelope}");
            Assert.True(envelope.GetProperty("success").GetBoolean());
            return envelope.GetProperty("data").Clone();
        }

        public async Task<JsonElement> GetPlanDataAsync(Guid studentId)
        {
            using var response = await Client.GetAsync($"/api/vocabulary/students/{studentId}/plan");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
            return envelope.GetProperty("data").Clone();
        }

        public async Task<DateTimeOffset?> ReadActiveTeacherAdjustedAtAsync(Guid studentId)
        {
            var active = (await GetPlanDataAsync(studentId)).GetProperty("active");
            var value = active.GetProperty("teacherAdjustedAt");
            return value.ValueKind == JsonValueKind.Null ? null : value.GetDateTimeOffset();
        }

        public async Task<DateTimeOffset> LatestTeacherUpdateRowAsync(Guid planId) =>
            (await _dbContext.VocabPlanChanges.AsNoTracking()
                .Where(c => c.PlanId == planId && c.ActorType == (int)VocabPlanActorType.Teacher && c.Action == VocabPlanChangeActions.Update)
                .ToListAsync())
            .Max(c => c.CreatedAt);

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _app.DisposeAsync();
            await _dbContext.DisposeAsync();
        }
    }
}
