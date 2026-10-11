using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;

namespace Ruoyu.Study.Student.Domain.Tests;

internal static class OverviewTestSupport
{
    public static readonly DateTimeOffset Now = new(2026, 10, 11, 0, 0, 0, TimeSpan.Zero);
    public static readonly Guid TestStudent = Guid.NewGuid();
    public static MemoryCardModel Card(string word, string meaning, double? stability, DateTimeOffset? due = null) => new()
    { StudentId = TestStudent, WordKey = word, MeaningKey = meaning, Stability = stability, DueAt = due ?? Now };
    public static VocabularyScopeEntry Entry(string word, string meaning) => new("id", word, "meaning-id", meaning, "u");
    public static VocabPlanModel Plan() => new()
    {
        Id = Guid.NewGuid(), StudentId = TestStudent, BookId = "book", UnitIds = ["u2", "u1"],
        Controller = VocabPlanController.Teacher, ControllerTeacherId = Guid.NewGuid(),
        Status = VocabPlanStatus.Active, TotalWords = 999, DailyNewWords = 20,
        StartDate = new DateOnly(2026, 10, 1), CreatedAt = Now, UpdatedAt = Now, Version = 3,
    };
    public static VocabularyMemoryService Memory(VocabularyFsrsOptions? options = null) => new(
        Mock.Of<IMemoryCardRepository>(), Mock.Of<IMemoryReviewLogRepository>(), Mock.Of<IUnitOfWork>(),
        Options.Create(options ?? new VocabularyFsrsOptions()));
    internal sealed class Clock : TimeProvider
    {
        public int Reads { get; private set; }
        public override DateTimeOffset GetUtcNow() { Reads++; return Now; }
    }
    internal sealed class Repository : IVocabularyOverviewRepository, IVocabularyOverviewSnapshot
    {
        public bool StudentExists { get; set; } = true;
        public VocabPlanModel? ActivePlan { get; set; }
        public IReadOnlyList<MemoryCardModel> Cards { get; set; } = [];
        public int Disposals { get; private set; }
        public int Opens { get; private set; }
        public Task<IVocabularyOverviewSnapshot> OpenAsync(Guid studentId, CancellationToken cancellationToken = default)
        { cancellationToken.ThrowIfCancellationRequested(); Opens++; return Task.FromResult<IVocabularyOverviewSnapshot>(this); }
        public Task<IReadOnlyList<MemoryCardModel>> ReadCardsAsync(CancellationToken cancellationToken = default)
        { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(Cards); }
        public ValueTask DisposeAsync() { Disposals++; return ValueTask.CompletedTask; }
    }
    internal sealed class Scope : IVocabularyScopeEntryReader
    {
        public IReadOnlyList<VocabularyScopeEntry> Entries { get; set; } = [];
        public Func<CancellationToken, Task>? BeforeRead { get; set; }
        public int Reads { get; private set; }
        public async Task<IReadOnlyList<VocabularyScopeEntry>> ReadOrderedScopeEntriesAsync(string bookId,
            IReadOnlyList<string>? unitIds, CancellationToken cancellationToken = default)
        { Reads++; if (BeforeRead is not null) await BeforeRead(cancellationToken); return Entries; }
    }
    internal sealed class ApiHost(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client => client;
        public static async Task<ApiHost> CreateAsync(Action<IServiceCollection> register)
        {
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));
            register(builder.Services);
            var app = builder.Build();
            app.MapVocabularyOverviewHttpEndpoints();
            await app.StartAsync();
            var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()
                ?? throw new InvalidOperationException("Server addresses are unavailable.");
            return new ApiHost(app, new HttpClient { BaseAddress = new Uri(addresses.Addresses.Single()), Timeout = TimeSpan.FromSeconds(10) });
        }
        public async ValueTask DisposeAsync() { client.Dispose(); await app.DisposeAsync(); }
    }
}
