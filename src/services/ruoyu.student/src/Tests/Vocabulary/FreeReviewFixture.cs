using Microsoft.AspNetCore.Http;
using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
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

namespace Ruoyu.Study.Student.Domain.Tests;

internal sealed class FreeReviewFixture : IAsyncDisposable
{
    private readonly string _admin;
    private readonly string _name;
    private readonly string _connection;
    private WebApplication? _catalog;
    private WebApplication? _student;
    private HttpClient? _catalogClient;
    private IVocabularyQuestionGenerator? _generator;
    internal HttpClient Client { get; private set; } = null!;
    internal Guid StudentId { get; } = Guid.NewGuid();
    internal static readonly DateOnly Day = new(2026, 10, 11);
    internal LearningTestClock Clock { get; } = new(new DateTimeOffset(2026, 10, 11, 4, 0, 0, TimeSpan.Zero));
    internal ConcurrentQueue<JsonElement> Targets { get; } = new();
    internal int CatalogStatus { get; set; } = 200;
    internal bool CatalogNewUnavailable { get; set; }
    internal TimeSpan CatalogDelay { get; set; }
    /// <summary>Review responses default to ChineseToEnglish instead of EnglishToChinese.</summary>
    internal bool Flip { get; set; }
    internal List<VocabularyScopeEntry> ScopeEntries { get; } = [];
    internal VocabularyLearningOptions LearningOptions { get; } = new();
    /// <summary>The type the fake Lexarbor returns for review requests; new requests always get EnglishToChinese.</summary>
    internal string? CatalogType { get; set; }
    internal string? CatalogCorrectWord { get; set; }
    internal string? CatalogPrompt { get; set; }
    /// <summary>FillLetters pattern; by default every letter after the first scalar is blank.</summary>
    internal string?[]? CatalogPattern { get; set; }
    /// <summary>Raw success response data that replaces the generated question (contract violations).</summary>
    internal string? CatalogData { get; set; }
    /// <summary>Business code for a non-200 CatalogStatus; defaults to the documented code for 404/422.</summary>
    internal string? CatalogCode { get; set; }
    internal Dictionary<string, (string Book, string Meaning)> CatalogEntries { get; } = new();

    private FreeReviewFixture(string admin, string name)
    {
        _admin = admin; _name = name;
        _connection = new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString;
    }

    internal static async Task<FreeReviewFixture> CreateAsync(bool migrate = true)
    {
        var admin = Environment.GetEnvironmentVariable("STUDENT_SCAN_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(admin)) throw Xunit.Sdk.SkipException.ForSkip("A dedicated PostgreSQL admin connection is required.");
        var name = "student_free_review_" + Guid.NewGuid().ToString("N");
        await using var connection = new NpgsqlConnection(admin);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
        await command.ExecuteNonQueryAsync();
        var fixture = new FreeReviewFixture(admin, name);
        if (migrate)
        {
            await using var context = fixture.Context();
            await context.Database.MigrateAsync();
            await fixture.SeedStudentAsync(fixture.StudentId);
        }
        return fixture;
    }

    internal StudentDbContext Context() => new(new DbContextOptionsBuilder<StudentDbContext>().UseNpgsql(_connection).Options);

    internal async Task StartHttpAsync(Func<StudentDbContext, IVocabularyNotebookSource>? notebookSource = null)
    {
        var catalogBuilder = Builder();
        _catalog = catalogBuilder.Build();
        _catalog.MapPost("/api/vocabulary/learning-question", async (HttpRequest request, CancellationToken token) =>
        {
            using var body = await JsonDocument.ParseAsync(request.Body, cancellationToken: token);
            var target = body.RootElement.Clone();
            Targets.Enqueue(target);
            if (CatalogDelay > TimeSpan.Zero) await Task.Delay(CatalogDelay, token);
            if (CatalogStatus != 200)
            {
                var code = CatalogCode ?? CatalogStatus switch { 404 => "QUESTION_TARGET_NOT_FOUND", 422 => "QUESTION_UNAVAILABLE", _ => null };
                return string.IsNullOrEmpty(code) ? Results.Json(new { success = false }, statusCode: CatalogStatus)
                    : Results.Json(new { success = false, code, message = "fixed" }, statusCode: CatalogStatus);
            }
            var word = target.GetProperty("wordId").GetString()!;
            if (!CatalogEntries.TryGetValue(word, out var entry)
                || entry.Book != target.GetProperty("bookId").GetString()
                || entry.Meaning != target.GetProperty("meaningId").GetString())
                return Results.Json(new { success = false, code = "QUESTION_TARGET_NOT_FOUND", message = "fixed" }, statusCode: 404);
            if (CatalogNewUnavailable && target.GetProperty("mode").GetString() == "new")
                return Results.Json(new { success = false, code = "QUESTION_UNAVAILABLE", message = "fixed" }, statusCode: 422);
            if (CatalogData is not null) return Results.Text("{\"success\":true,\"data\":" + CatalogData + "}", "application/json");
            var type = target.GetProperty("mode").GetString() == "new" ? "EnglishToChinese"
                : CatalogType ?? (Flip ? "ChineseToEnglish" : "EnglishToChinese");
            if (type == "FillLetters")
            {
                var answer = CatalogCorrectWord ?? word;
                return Results.Ok(new
                {
                    success = true,
                    data = new { type, prompt = CatalogPrompt ?? "中文释义", pattern = CatalogPattern ?? DefaultPattern(answer), answerWord = answer },
                });
            }
            return Results.Ok(new
            {
                success = true,
                data = new
                {
                    type,
                    prompt = type == "ChineseToEnglish" ? CatalogPrompt ?? word : word,
                    options = Enumerable.Range(0, 4).Select(i => new { text = i == 0 && CatalogCorrectWord is not null ? CatalogCorrectWord : "option-" + i, isCorrect = i == 0 }).ToArray(),
                },
            });
        });
        await _catalog.StartAsync();
        var address = Address(_catalog);
        _catalogClient = new HttpClient { Timeout = TimeSpan.FromMilliseconds(500) };
        _generator = new LexarborQuestionGenerator(new LexarborClient(_catalogClient, Options.Create(new LexarborOptions { BaseUrl = address })));
        var builder = Builder();
        builder.Services.AddSingleton<TimeProvider>(Clock);
        builder.Services.AddDbContext<StudentDbContext>(options => options.UseNpgsql(_connection));
        builder.Services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
        builder.Services.AddScoped<IVocabPlanRepository, VocabPlanRepository>();
        builder.Services.AddScoped<IVocabPlanChangeRepository, VocabPlanChangeRepository>();
        builder.Services.AddScoped<IVocabPlanDayRepository, VocabPlanDayRepository>();
        builder.Services.AddScoped<IVocabIssuedQuestionRepository, VocabIssuedQuestionRepository>();
        builder.Services.AddScoped<IVocabAttemptRepository, VocabAttemptRepository>();
        builder.Services.AddScoped<IMemoryCardRepository, MemoryCardRepository>();
        builder.Services.AddScoped<IMemoryReviewLogRepository, MemoryReviewLogRepository>();
        builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
        builder.Services.AddSingleton(Options.Create(new VocabularyFsrsOptions()));
        builder.Services.AddSingleton(Options.Create(new VocabularyLearningOptions()));
        builder.Services.AddScoped<VocabularyMemoryService>();
        builder.Services.AddScoped<VocabularyPlanService>();
        builder.Services.AddSingleton<IVocabularyPlanScopeReader, EmptyScope>();
        builder.Services.AddSingleton<IVocabularyScopeEntryReader, EmptyScope>();
        builder.Services.AddSingleton(_generator);
        builder.Services.AddScoped<VocabularyLearningService>(services =>
        {
            var context = services.GetRequiredService<StudentDbContext>();
            return Service(context, notebookSource: notebookSource?.Invoke(context));
        });
        _student = builder.Build();
        _student.MapVocabularyLearningHttpEndpoints();
        await _student.StartAsync();
        Client = new HttpClient { BaseAddress = new Uri(Address(_student)), Timeout = TimeSpan.FromSeconds(10) };
    }

    internal Task StopCatalogAsync() => _catalog!.StopAsync();

    private static string?[] DefaultPattern(string answer) => answer.EnumerateRunes()
        .Select((rune, index) => index > 0 && System.Text.Rune.IsLetter(rune) ? null : rune.ToString()).ToArray();

    private static WebApplicationBuilder Builder()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production", ContentRootPath = Path.GetTempPath() });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        return builder;
    }
    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();

    internal VocabularyMemoryService Memory(StudentDbContext context, IUnitOfWork? unit = null) => new(new MemoryCardRepository(context), new MemoryReviewLogRepository(context), unit ?? new UnitOfWork(context), Options.Create(new VocabularyFsrsOptions()));
    internal VocabularyLearningService Service(StudentDbContext context, IUnitOfWork? unit = null, IVocabularyNotebookSource? notebookSource = null)
    {
        unit ??= new UnitOfWork(context);
        return new(new StudentProfileRepository(context), new VocabPlanRepository(context), new VocabPlanDayRepository(context),
            new VocabIssuedQuestionRepository(context), new VocabAttemptRepository(context), new MemoryCardRepository(context), Memory(context, unit),
            new VocabularyPlanService(new VocabPlanRepository(context), new VocabPlanChangeRepository(context), new VocabPlanDayRepository(context), new EmptyScope(ScopeEntries), unit),
            new EmptyScope(ScopeEntries), _generator ?? new UnusedGenerator(), unit, Options.Create(LearningOptions), notebookSource: notebookSource);
    }

    internal async Task SeedStudentAsync(Guid id)
    {
        await using var context = Context();
        context.StudentProfiles.Add(new StudentProfileEntity { Id = id, Name = "free-review", Grade = 3, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
        await context.SaveChangesAsync();
    }
    internal async Task<Guid> PlanAsync(VocabPlanStatus status, string book = "book-A")
    {
        await using var context = Context();
        var plan = new VocabPlanModel
        {
            Id = Guid.NewGuid(),
            StudentId = StudentId,
            BookId = book,
            DailyNewWords = 5,
            Status = status,
            Controller = VocabPlanController.Student,
            StartDate = Day,
            TotalWords = 10,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await new VocabPlanRepository(context).AddAsync(plan); await context.SaveChangesAsync(); return plan.Id;
    }
    /// <summary>Inserts a plan with only the columns that existed before multi-book scopes (older schema versions).</summary>
    internal async Task<Guid> LegacyPlanAsync(VocabPlanStatus status, string book = "book-A")
    {
        var id = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO vocab_plan(id,student_id,book_id,daily_new_words,controller,status,start_date,total_words,version,created_at,updated_at)
            VALUES ('{id}','{StudentId}','{book}',5,1,{(int)status},'{Day:yyyy-MM-dd}',10,0,now(),now());
            """);
        return id;
    }
    internal async Task CardAsync(string word = "take\na", string meaning = "a\nmeaning", Guid? firstPlan = null, Guid? student = null, DateTimeOffset? due = null,
        MemoryCardState state = MemoryCardState.Review)
    {
        ScopeEntries.Add(new VocabularyScopeEntry("missing-word", word, "missing-meaning", meaning, null));
        await using var context = Context();
        var now = DateTimeOffset.UtcNow;
        await new MemoryCardRepository(context).AddAsync(new MemoryCardModel
        {
            StudentId = student ?? StudentId,
            WordKey = word,
            MeaningKey = meaning,
            State = state,
            Stability = 3,
            Difficulty = 5,
            DueAt = due ?? now.AddDays(-1),
            LastReviewedAt = now.AddDays(-2),
            FirstLearnedAt = now.AddDays(-5),
            FirstLearnedPlanId = firstPlan,
            Reps = 4
        });
        await context.SaveChangesAsync();
    }
    internal async Task<VocabIssuedQuestionModel> QuestionAsync(Guid? plan, string book = "book-A", string word = "take\na", string meaning = "a\nmeaning",
        string wordId = "word-A", string meaningId = "meaning-A", bool answered = true, Guid? student = null, DateTimeOffset? issued = null,
        bool legacySchema = false)
    {
        var now = issued ?? DateTimeOffset.UtcNow.AddDays(-2);
        var q = new VocabIssuedQuestionModel
        {
            Id = Guid.NewGuid(),
            StudentId = student ?? StudentId,
            PlanId = plan,
            Kind = VocabQuestionKind.Review,
            WordKey = word,
            MeaningKey = meaning,
            BookId = book,
            WordId = wordId,
            MeaningId = meaningId,
            Direction = VocabQuestionDirection.EnglishToChinese,
            Prompt = "take a",
            CorrectOptionId = Guid.NewGuid(),
            IssuedAt = now,
            ExpiresAt = answered ? now.AddMinutes(30) : DateTimeOffset.UtcNow.AddMinutes(30),
            AnsweredAt = answered ? now.AddSeconds(1) : null
        };
        q.Options = [new(q.CorrectOptionId!.Value, "meaning"), new(Guid.NewGuid(), "distractor")];
        await using var context = Context();
        if (legacySchema)
        {
            var options = JsonSerializer.Serialize(q.Options.Select(option => new { optionId = option.OptionId.ToString("N"), text = option.Text }));
            await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO vocab_issued_question (id,student_id,plan_id,kind,word_key,meaning_key,book_id,word_id,meaning_id,
                    direction,prompt,options_snapshot,correct_option_id,issued_at,expires_at,answered_at)
                VALUES ({q.Id},{q.StudentId},{q.PlanId},{(short)q.Kind},{q.WordKey},{q.MeaningKey},{q.BookId},{q.WordId},{q.MeaningId},
                    {(short)q.Direction},{q.Prompt},{options},{q.CorrectOptionId},{q.IssuedAt},{q.ExpiresAt},{q.AnsweredAt})
                """);
        }
        else
        {
            await new VocabIssuedQuestionRepository(context).AddRangeAsync([q]);
            await context.SaveChangesAsync();
        }
        ScopeEntries.RemoveAll(entry => entry.NormalizedWord == word && entry.MeaningKey == meaning);
        ScopeEntries.Add(new VocabularyScopeEntry(wordId, word, meaningId, meaning, null));
        CatalogEntries[wordId] = (book, meaningId); return q;
    }
    internal string Reviews(Guid? id = null, string? query = null) => $"/api/vocabulary/students/{id ?? StudentId}/reviews?{query ?? "localDate=2026-10-11&tzOffsetMinutes=480"}";
    internal string Next(Guid? id = null, string? query = null) => Reviews(id, query).Replace("/reviews?", "/reviews/next?");
    internal async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connection); await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection); await command.ExecuteNonQueryAsync();
    }
    internal async Task<string> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connection); await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection); return (await command.ExecuteScalarAsync())?.ToString() ?? string.Empty;
    }
    /// <summary>includeFillLetters=false compares only columns that predate fill letters (and the later continuous-plan columns).</summary>
    internal Task<string> FingerprintAsync(bool includeFillLetters = true, bool includeLinkedReview = true) => ScalarAsync(includeFillLetters
        ? includeLinkedReview ? FingerprintSql : FingerprintSql.Replace("to_jsonb(x) ORDER BY id) FROM vocab_issued_question",
            "(to_jsonb(x) - 'relation_type' - 'family_source_word' - 'family_source_relation_type' - 'family_source_direction') ORDER BY id) FROM vocab_issued_question")
        : FingerprintSql
        .Replace("to_jsonb(x) ORDER BY id) FROM vocab_plan x", "(to_jsonb(x) - 'segments') ORDER BY id) FROM vocab_plan x")
        .Replace("to_jsonb(x) ORDER BY plan_id,local_date) FROM vocab_plan_day", "(to_jsonb(x) - 'new_words_exhausted') ORDER BY plan_id,local_date) FROM vocab_plan_day")
        .Replace("to_jsonb(x) ORDER BY id) FROM vocab_issued_question", "(to_jsonb(x) - 'letter_pattern' - 'answer_word' - 'anchor_word' - 'part_of_speech' - 'relation_type' - 'family_source_word' - 'family_source_relation_type' - 'family_source_direction') ORDER BY id) FROM vocab_issued_question")
        .Replace("to_jsonb(x) ORDER BY issued_question_id) FROM vocab_attempt", "(to_jsonb(x) - 'filled_letters') ORDER BY issued_question_id) FROM vocab_attempt"));
    private const string FingerprintSql = """
        SELECT jsonb_build_array(
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY id) FROM vocab_plan x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY id) FROM vocab_plan_change x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY plan_id,local_date) FROM vocab_plan_day x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY id) FROM vocab_issued_question x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY issued_question_id) FROM vocab_attempt x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY student_id,word_key,meaning_key) FROM vocab_memory_card x),
          (SELECT jsonb_agg(to_jsonb(x) ORDER BY id) FROM vocab_review_log x))::text
        """;
    internal Task<string> PlanFactsAsync() => ScalarAsync("SELECT jsonb_build_array((SELECT jsonb_agg(to_jsonb(x) ORDER BY id) FROM vocab_plan x),(SELECT jsonb_agg(to_jsonb(x) ORDER BY id) FROM vocab_plan_change x),(SELECT jsonb_agg(to_jsonb(x) ORDER BY plan_id,local_date) FROM vocab_plan_day x))::text");

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (_student is not null) await _student.DisposeAsync();
        _catalogClient?.Dispose();
        if (_catalog is not null) await _catalog.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(_admin); await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE \"{_name}\" WITH (FORCE)", connection); await command.ExecuteNonQueryAsync();
    }
    private sealed class EmptyScope(List<VocabularyScopeEntry> entries) : IVocabularyScopeEntryReader, IVocabularyPlanScopeReader
    {
        public Task<IReadOnlyList<VocabularyScopeEntry>> ReadOrderedScopeEntriesAsync(string bookId, IReadOnlyList<string>? unitIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<VocabularyScopeEntry>>(entries);
        public Task<VocabularyPlanScope> ReadScopeAsync(IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken = default) => Task.FromResult(new VocabularyPlanScope(10));
    }
    private sealed class UnusedGenerator : IVocabularyQuestionGenerator
    {
        public Task<VocabGeneratedQuestion?> CreateAsync(VocabQuestionSpec spec, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Start the HTTP catalog fixture first.");
    }
}
