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
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;
using static Ruoyu.Study.Student.Service.VocabularyCatalogErrorCodes;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// IKKT4V 学习编排端点的 HTTP 层回归用例（自建 Kestrel + InMemory DbContext + 端口 stub）：
/// 出题响应序列化不含对错字段（isCorrect / wordId / 正确选项标记）；
/// 参数校验（时区 -720..840、localDate、mode、elapsedMs）与错误信封映射
/// （404/409/410/503 固定 code）。领域行为见 VocabularyLearningServiceTests。
/// </summary>
public sealed class VocabularyLearningHttpEndpointTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly DateOnly Day = new(2026, 10, 11);

    [Fact]
    public async Task QuestionResponseNeverLeaksCorrectnessFields()
    {
        await using var fixture = await Fixture.CreateAsync();
        var plan = await fixture.CreatePlanAsync(dailyNewWords: 1, scopeWordCount: 1);
        fixture.Scope.Entries = [ScopeEntry("w1", "m1")];

        using var response = await fixture.Client.PostAsJsonAsync(
            $"/api/vocabulary/students/{plan.StudentId}/questions/next?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=480",
            new { mode = "new" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        using var body = JsonDocument.Parse(raw);

        // 契约断言：题目视图只含 id/kind/direction/prompt/options[{optionId,text}]/expiresAt。
        var question = body.RootElement.GetProperty("data").GetProperty("question");
        foreach (var property in question.EnumerateObject())
        {
            Assert.False(property.NameEquals("isCorrect"));
            Assert.False(property.NameEquals("wordId"));
            Assert.False(property.NameEquals("correctOptionId"));
            Assert.False(property.NameEquals("correct"));
        }
        Assert.DoesNotContain("isCorrect", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("wordId", raw, StringComparison.Ordinal);

        var options = question.GetProperty("options");
        Assert.Equal(4, options.GetArrayLength());
        foreach (var option in options.EnumerateArray())
        {
            Assert.Equal(2, option.EnumerateObject().Count());
            Assert.True(option.TryGetProperty("optionId", out _));
            Assert.True(option.TryGetProperty("text", out _));
        }

        // 答对后返回正确选项 ID（作答后揭示属于契约）。
        var optionId = options[1].GetProperty("optionId").GetGuid();
        using var answer = await fixture.Client.PostAsJsonAsync(
            $"/api/vocabulary/questions/{question.GetProperty("id").GetGuid()}/answer",
            new { studentId = plan.StudentId, optionId, elapsedMs = 500, localDate = Day.ToString("yyyy-MM-dd"), tzOffsetMinutes = 480 });
        var answerEnvelope = await answer.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.True(answerEnvelope.GetProperty("success").GetBoolean());
        Assert.Equal("Correct", answerEnvelope.GetProperty("data").GetProperty("result").GetString());
        Assert.Equal("Good", answerEnvelope.GetProperty("data").GetProperty("rating").GetString());
    }

    [Theory]
    [InlineData("correct", false)]
    [InlineData("wrong", false)]
    [InlineData("unknown", false)]
    [InlineData("correct", true)]
    [InlineData("wrong", true)]
    [InlineData("unknown", true)]
    public async Task EverySavedAnswerUnlocksChinesePronunciationIncludingFreeReview(string result, bool free)
    {
        await using var fixture = await Fixture.CreateAsync();
        var plan = await fixture.CreatePlanAsync(1, 1);
        fixture.Scope.Entries = [ScopeEntry("w1", "m1")];
        using var next = await fixture.Client.PostAsJsonAsync(
            $"/api/vocabulary/students/{plan.StudentId}/questions/next?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=0", new { mode = "new" });
        using var nextBody = JsonDocument.Parse(await next.Content.ReadAsStringAsync());
        var question = nextBody.RootElement.GetProperty("data").GetProperty("question");
        var id = question.GetProperty("id").GetGuid();
        await fixture.MakeChineseReviewAsync(id, free);
        var audioPath = $"/api/vocabulary/questions/{id}/audio?studentId={plan.StudentId}&locale=en-GB";
        using (var locked = await fixture.Client.GetAsync(audioPath))
            Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        Guid? option = result == "unknown" ? null : question.GetProperty("options")[result == "correct" ? 1 : 0].GetProperty("optionId").GetGuid();
        using var answer = await fixture.Client.PostAsJsonAsync($"/api/vocabulary/questions/{id}/answer", new
        {
            studentId = plan.StudentId,
            optionId = option,
            unknown = result == "unknown",
            elapsedMs = 500,
            localDate = Day.ToString("yyyy-MM-dd"),
            tzOffsetMinutes = 0,
        });
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        using var answerBody = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
        Assert.Equal(result, answerBody.RootElement.GetProperty("data").GetProperty("result").GetString()!.ToLowerInvariant());
        await fixture.ExpireQuestionAsync(id);
        using var unlocked = await fixture.Client.GetAsync(audioPath);
        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        Assert.True(unlocked.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task InvalidTimezoneLocalDateOrModeIsRejectedWith400()
    {
        await using var fixture = await Fixture.CreateAsync();
        var plan = await fixture.CreatePlanAsync(dailyNewWords: 1, scopeWordCount: 1);

        using var badTz = await fixture.Client.GetAsync(
            $"/api/vocabulary/students/{plan.StudentId}/today?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=999");
        Assert.Equal(HttpStatusCode.BadRequest, badTz.StatusCode);
        await AssertEnvelopeAsync(badTz, "VOCAB_LOCAL_DATE_INVALID");

        using var badDate = await fixture.Client.GetAsync(
            $"/api/vocabulary/students/{plan.StudentId}/today?localDate=not-a-date&tzOffsetMinutes=0");
        Assert.Equal(HttpStatusCode.BadRequest, badDate.StatusCode);

        using var badMode = await fixture.Client.PostAsJsonAsync(
            $"/api/vocabulary/students/{plan.StudentId}/questions/next?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=0",
            new { mode = "typo" });
        Assert.Equal(HttpStatusCode.BadRequest, badMode.StatusCode);
        await AssertEnvelopeAsync(badMode, "VOCAB_MODE_INVALID");
    }

    [Fact]
    public async Task NoActivePlanMapsTo404Envelope()
    {
        await using var fixture = await Fixture.CreateAsync();

        using var response = await fixture.Client.GetAsync(
            $"/api/vocabulary/students/{Guid.NewGuid()}/today?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=0");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertEnvelopeAsync(response, "VOCAB_PLAN_NOT_FOUND");
    }

    [Fact]
    public async Task TodayCarriesTeacherAdjustedAtOfItsPlan()
    {
        await using var fixture = await Fixture.CreateAsync();
        var plan = await fixture.CreatePlanAsync(dailyNewWords: 1, scopeWordCount: 1);
        var path = $"/api/vocabulary/students/{plan.StudentId}/today?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=0";

        using (var before = await fixture.Client.GetAsync(path))
        {
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
            var data = (await before.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("data");
            Assert.Equal(plan.Id, data.GetProperty("planId").GetGuid());
            Assert.Equal(JsonValueKind.Null, data.GetProperty("teacherAdjustedAt").ValueKind);
            // The fixture's scope has no catalog entries, so the day already has no new words to learn.
            Assert.Equal(JsonValueKind.True, data.GetProperty("newWords").GetProperty("exhausted").ValueKind);
        }

        await fixture.UpdateAsTeacherAsync(plan, dailyNewWords: 2);
        var expected = await fixture.LatestTeacherUpdateRowAsync(plan.Id);

        using var after = await fixture.Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        var adjusted = (await after.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("data").GetProperty("teacherAdjustedAt");
        Assert.Equal(expected, adjusted.GetDateTimeOffset());
        Assert.Equal(TimeSpan.Zero, adjusted.GetDateTimeOffset().Offset);
    }

    [Fact]
    public async Task TodayTeacherAdjustedAtQueryFailureMapsTo500WithoutPartialData()
    {
        await using var fixture = await Fixture.CreateAsync();
        var plan = await fixture.CreatePlanAsync(dailyNewWords: 1, scopeWordCount: 1);
        fixture.Changes.BeforeQuery = _ => throw new InvalidOperationException("query failed");

        using var response = await fixture.Client.GetAsync(
            $"/api/vocabulary/students/{plan.StudentId}/today?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=0");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.False(envelope.TryGetProperty("data", out _));
        Assert.Equal("VOCAB_LEARNING_INTERNAL", envelope.GetProperty("code").GetString());
    }

    [Fact]
    public async Task TodayRequestCancellationReachesTheTeacherAdjustedAtQuery()
    {
        await using var fixture = await Fixture.CreateAsync();
        var plan = await fixture.CreatePlanAsync(dailyNewWords: 1, scopeWordCount: 1);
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
        var request = fixture.Client.GetAsync(
            $"/api/vocabulary/students/{plan.StudentId}/today?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=0", cancel.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancel.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task CatalogUnavailableMapsTo503Envelope()
    {
        await using var fixture = await Fixture.CreateAsync();
        var plan = await fixture.CreatePlanAsync(dailyNewWords: 1, scopeWordCount: 1);
        fixture.Scope.Unavailable = true;

        using var response = await fixture.Client.GetAsync(
            $"/api/vocabulary/students/{plan.StudentId}/today?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=0");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        await AssertEnvelopeAsync(response, CatalogUnavailable);
    }

    [Fact]
    public async Task ExtraBeforeCheckInMapsTo409AndExpiredAnswerTo410()
    {
        await using var fixture = await Fixture.CreateAsync();
        var plan = await fixture.CreatePlanAsync(dailyNewWords: 1, scopeWordCount: 1);
        fixture.Scope.Entries = [ScopeEntry("w1", "m1")];

        using var extra = await fixture.Client.PostAsJsonAsync(
            $"/api/vocabulary/students/{plan.StudentId}/questions/next?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=0",
            new { mode = "extra" });
        Assert.Equal(HttpStatusCode.Conflict, extra.StatusCode);
        await AssertEnvelopeAsync(extra, "VOCAB_DAY_NOT_COMPLETED");

        using var next = await fixture.Client.PostAsJsonAsync(
            $"/api/vocabulary/students/{plan.StudentId}/questions/next?localDate={Day:yyyy-MM-dd}&tzOffsetMinutes=0",
            new { mode = "new" });
        var questionId = (await next.Content.ReadFromJsonAsync<JsonElement>(Json))
            .GetProperty("data").GetProperty("question").GetProperty("id").GetGuid();

        // 题目过期后作答 → 410。
        await fixture.ExpireQuestionAsync(questionId);
        using var answer = await fixture.Client.PostAsJsonAsync(
            $"/api/vocabulary/questions/{questionId}/answer",
            new { studentId = plan.StudentId, optionId = Guid.NewGuid(), elapsedMs = 100, localDate = Day.ToString("yyyy-MM-dd"), tzOffsetMinutes = 0 });
        Assert.Equal(HttpStatusCode.Gone, answer.StatusCode);
        await AssertEnvelopeAsync(answer, "VOCAB_QUESTION_EXPIRED");
    }

    [Fact]
    public async Task InvalidAnswerPayloadIsRejectedWith400()
    {
        await using var fixture = await Fixture.CreateAsync();

        using var both = await fixture.Client.PostAsJsonAsync(
            $"/api/vocabulary/questions/{Guid.NewGuid()}/answer",
            new { studentId = Guid.NewGuid(), optionId = Guid.NewGuid(), unknown = true, elapsedMs = 100, localDate = Day.ToString("yyyy-MM-dd"), tzOffsetMinutes = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, both.StatusCode);
        await AssertEnvelopeAsync(both, "VOCAB_OPTION_INVALID");

        using var elapsed = await fixture.Client.PostAsJsonAsync(
            $"/api/vocabulary/questions/{Guid.NewGuid()}/answer",
            new { studentId = Guid.NewGuid(), unknown = true, elapsedMs = -5, localDate = Day.ToString("yyyy-MM-dd"), tzOffsetMinutes = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, elapsed.StatusCode);
        await AssertEnvelopeAsync(elapsed, "VOCAB_ELAPSED_INVALID");

        using var timezone = await fixture.Client.PostAsJsonAsync(
            $"/api/vocabulary/questions/{Guid.NewGuid()}/answer",
            new { studentId = Guid.NewGuid(), unknown = true, elapsedMs = 100, localDate = Day.ToString("yyyy-MM-dd"), tzOffsetMinutes = 10000 });
        Assert.Equal(HttpStatusCode.BadRequest, timezone.StatusCode);
        await AssertEnvelopeAsync(timezone, "VOCAB_TIMEZONE_INVALID");
    }

    private static async Task AssertEnvelopeAsync(HttpResponseMessage response, string code)
    {
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.False(envelope.GetProperty("success").GetBoolean());
        Assert.Equal(code, envelope.GetProperty("code").GetString());
    }

    private static VocabularyScopeEntry ScopeEntry(string word, string meaning) =>
        new($"wid-{word}-{meaning}", word, $"mid-{word}-{meaning}", $"mk-{word}-{meaning}", null);

    private sealed class StubScope : IVocabularyScopeEntryReader
    {
        public List<VocabularyScopeEntry> Entries { get; set; } = [];

        public bool Unavailable { get; set; }

        public Task<IReadOnlyList<VocabularyScopeEntry>> ReadOrderedScopeEntriesAsync(
            string bookId, IReadOnlyList<string>? unitIds, CancellationToken cancellationToken = default) =>
            Unavailable
                ? Task.FromException<IReadOnlyList<VocabularyScopeEntry>>(new VocabCatalogUnavailableException())
                : Task.FromResult((IReadOnlyList<VocabularyScopeEntry>)Entries);
    }

    private sealed class StubGenerator : IVocabularyQuestionGenerator
    {
        private int _counter;

        public Task<VocabGeneratedQuestion?> CreateAsync(VocabQuestionSpec spec, CancellationToken cancellationToken = default)
        {
            var counter = _counter++;
            return Task.FromResult<VocabGeneratedQuestion?>(new VocabGeneratedQuestion(
                VocabQuestionDirection.EnglishToChinese,
                $"prompt-{spec.WordId}",
                Enumerable.Range(0, 4).Select(index => new VocabGeneratedOption($"option-{counter}-{index}", index == 1)).ToList()));
        }
    }

    private sealed class FixedCountScopeReader(int wordCount) : IVocabularyPlanScopeReader
    {
        public Task<VocabularyPlanScope> ReadScopeAsync(IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken = default) =>
            Task.FromResult(new VocabularyPlanScope(wordCount));
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly StudentDbContext _dbContext;

        private Fixture(WebApplication app, HttpClient client, StudentDbContext dbContext, StubScope scope, ProbeChangeRepository changes)
        {
            _app = app;
            _dbContext = dbContext;
            Client = client;
            Scope = scope;
            Changes = changes;
        }

        public HttpClient Client { get; }

        public StubScope Scope { get; }

        public ProbeChangeRepository Changes { get; }

        public static async Task<Fixture> CreateAsync()
        {
            var options = new DbContextOptionsBuilder<StudentDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var dbContext = new StudentDbContext(options);
            dbContext.Database.EnsureCreated();
            var scope = new StubScope();
            var generator = new StubGenerator();
            var changes = new ProbeChangeRepository(dbContext);

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Production",
                ContentRootPath = Path.GetTempPath(),
            });
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));

            // 学习编排及其依赖全部指向同一 InMemory DbContext；端口用 stub。
            builder.Services.AddSingleton(dbContext);
            builder.Services.AddScoped<IVocabPlanRepository>(_ => new VocabPlanRepository(dbContext));
            builder.Services.AddScoped<IVocabPlanDayRepository>(_ => new VocabPlanDayRepository(dbContext));
            builder.Services.AddScoped<IVocabIssuedQuestionRepository>(_ => new VocabIssuedQuestionRepository(dbContext));
            builder.Services.AddScoped<IVocabAttemptRepository>(_ => new VocabAttemptRepository(dbContext));
            builder.Services.AddScoped<IVocabPlanChangeRepository>(_ => changes);
            builder.Services.AddScoped<IStudentProfileRepository>(_ => new StudentProfileRepository(dbContext));
            builder.Services.AddScoped<IMemoryCardRepository>(_ => new MemoryCardRepository(dbContext));
            builder.Services.AddScoped<IMemoryReviewLogRepository>(_ => new MemoryReviewLogRepository(dbContext));
            builder.Services.AddScoped<IUnitOfWork>(_ => new UnitOfWork(dbContext));
            builder.Services.AddScoped<VocabularyMemoryService>();
            builder.Services.AddScoped<VocabularyPlanService>();
            builder.Services.AddScoped<IVocabularyPlanScopeReader>(_ => new FixedCountScopeReader(1));
            builder.Services.AddScoped<IVocabularyScopeEntryReader>(_ => scope);
            builder.Services.AddScoped<IVocabularyQuestionGenerator>(_ => generator);
            builder.Services.AddSingleton(Options.Create(new VocabularyLearningOptions()));
            builder.Services.AddScoped<VocabularyLearningService>();
            builder.Services.AddSingleton<TimeProvider>(new LearningTestClock(new DateTimeOffset(2026, 10, 11, 4, 0, 0, TimeSpan.Zero)));
            builder.Services.AddScoped<VocabularyAudioService>();
            var audio = new Moq.Mock<IVocabularyAudioSource>();
            audio.Setup(x => x.GetAsync(Moq.It.IsAny<string>(), Moq.It.IsAny<string>(), Moq.It.IsAny<string>(), Moq.It.IsAny<string>(), Moq.It.IsAny<CancellationToken>()))
                .Returns(Task.FromResult(new VocabAudio("en-GB", "missing", null, null)));
            builder.Services.AddSingleton(audio.Object);

            var app = builder.Build();
            app.MapVocabularyLearningHttpEndpoints();
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new Fixture(app, new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(5) }, dbContext, scope, changes);
        }

        public async Task<VocabPlanModel> CreatePlanAsync(int dailyNewWords, int scopeWordCount)
        {
            var service = new VocabularyPlanService(
                new VocabPlanRepository(_dbContext),
                new VocabPlanChangeRepository(_dbContext),
                new VocabPlanDayRepository(_dbContext),
                new FixedCountScopeReader(scopeWordCount),
                new UnitOfWork(_dbContext));
            return await service.CreateAsync(Guid.NewGuid(), VocabPlanActor.AsStudent(), "book-1", null, dailyNewWords);
        }

        public async Task<VocabPlanModel> UpdateAsTeacherAsync(VocabPlanModel plan, int dailyNewWords)
        {
            var service = new VocabularyPlanService(
                new VocabPlanRepository(_dbContext),
                new VocabPlanChangeRepository(_dbContext),
                new VocabPlanDayRepository(_dbContext),
                new FixedCountScopeReader(1),
                new UnitOfWork(_dbContext));
            return await service.UpdateAsync(plan.Id, VocabPlanActor.AsTeacher(Guid.NewGuid()), plan.Version, null, null, dailyNewWords);
        }

        public async Task<DateTimeOffset> LatestTeacherUpdateRowAsync(Guid planId) =>
            (await _dbContext.VocabPlanChanges.AsNoTracking()
                .Where(c => c.PlanId == planId && c.ActorType == (int)VocabPlanActorType.Teacher && c.Action == VocabPlanChangeActions.Update)
                .ToListAsync())
            .Max(c => c.CreatedAt);

        public async Task MakeChineseReviewAsync(Guid questionId, bool free)
        {
            var entity = await _dbContext.VocabIssuedQuestions.SingleAsync(q => q.Id == questionId);
            entity.Direction = (int)VocabQuestionDirection.ChineseToEnglish;
            entity.Kind = (int)VocabQuestionKind.Review;
            if (free) entity.PlanId = null;
            await _dbContext.SaveChangesAsync();
        }

        public async Task ExpireQuestionAsync(Guid questionId)
        {
            var entity = await _dbContext.VocabIssuedQuestions.SingleAsync(question => question.Id == questionId);
            entity.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await _dbContext.SaveChangesAsync();
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _app.DisposeAsync();
            await _dbContext.DisposeAsync();
        }
    }
}
