using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;

namespace Ruoyu.Study.Student.Domain.Tests;

internal static class ErrorProneTestSupport
{
    public static readonly DateTimeOffset Now = OverviewTestSupport.Now;
    public static VocabularyErrorProneRow Row(string word = "word", string meaning = "meaning", long attempts = 5, long errors = 2,
        long forgets = 0, double? stability = 1, VocabularyHistoryCoverage? coverage = null, int? direction = null,
        string? prompt = null, string? snapshot = null, Guid? correct = null) =>
        new(word, meaning, stability, attempts, errors, attempts, errors, 0, 0, attempts > 0 ? Now : null, forgets,
            coverage ?? new(Now.AddDays(-31), Now.AddDays(-31), 3, 0), direction, prompt, snapshot, correct);
    public static VocabularyErrorProneService BuildService(Repository repository, VocabularyErrorProneOptions? options = null,
        VocabularyFsrsOptions? fsrs = null) => new(repository, OverviewTestSupport.Memory(fsrs), Options.Create(options ?? new()), new OverviewTestSupport.Clock());
    internal sealed class Repository : IVocabularyErrorProneRepository, IVocabularyErrorProneSnapshot
    {
        public bool StudentExists { get; set; } = true;
        public VocabularyHistoryCoverage Coverage { get; set; } = new(null, null, 0, 0);
        public IReadOnlyList<VocabularyErrorProneRow> Rows { get; set; } = [];
        public Func<CancellationToken, Task>? BeforeRead { get; set; }
        public int Opens { get; private set; }
        public int Disposals { get; private set; }
        public Task<IVocabularyErrorProneSnapshot> OpenAsync(Guid studentId, CancellationToken cancellationToken = default)
        { cancellationToken.ThrowIfCancellationRequested(); Opens++; return Task.FromResult<IVocabularyErrorProneSnapshot>(this); }
        public Task<VocabularyHistoryCoverage> ReadCoverageAsync(DateTimeOffset now, DateTimeOffset windowStart, CancellationToken cancellationToken = default)
        { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(Coverage); }
        public async Task<IReadOnlyList<VocabularyErrorProneRow>> ReadCardsAsync(DateTimeOffset now, DateTimeOffset windowStart, CancellationToken cancellationToken = default)
        { if (BeforeRead is not null) await BeforeRead(cancellationToken); cancellationToken.ThrowIfCancellationRequested(); return Rows; }
        public Task<IReadOnlyDictionary<CardKey, VocabularyErrorProneDisplay>> ReadSnapshotsAsync(IReadOnlyList<CardKey> keys, DateTimeOffset now, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyDictionary<CardKey, VocabularyErrorProneDisplay> displays = Rows.Where(row => row.SnapshotDirection is not null && row.Prompt is not null && row.OptionsSnapshot is not null && row.CorrectOptionId is not null)
                .ToDictionary(row => new CardKey(row.WordKey, row.MeaningKey), row => new VocabularyErrorProneDisplay(row.SnapshotDirection!.Value, row.Prompt!, row.OptionsSnapshot!, row.CorrectOptionId!.Value));
            return Task.FromResult(displays);
        }
        public ValueTask DisposeAsync() { Disposals++; return ValueTask.CompletedTask; }
    }
    internal sealed class ApiHost(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client => client;
        public static async Task<ApiHost> CreateAsync(Action<IServiceCollection> register)
        {
            var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));
            register(builder.Services); var app = builder.Build(); app.MapVocabularyErrorProneHttpEndpoints(); await app.StartAsync();
            var feature = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>() ?? throw new InvalidOperationException("Addresses are unavailable.");
            return new(app, new HttpClient { BaseAddress = new Uri(feature.Addresses.Single()), Timeout = TimeSpan.FromSeconds(10) });
        }
        public async ValueTask DisposeAsync() { client.Dispose(); await app.DisposeAsync(); }
    }
}
