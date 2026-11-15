using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;

namespace Ruoyu.Study.Student.Domain.Tests;

internal static class WordListTestSupport
{
    public static readonly DateTimeOffset Now = OverviewTestSupport.Now;

    public static VocabularyWordListCard Card(string word, string meaning = "m", double? stability = 1, int dueDays = 1,
        int reviewedDays = -1, int reps = 3, int lapses = 0) =>
        new(word, meaning, stability, Now.AddDays(dueDays), reps, lapses, Now.AddDays(-30), Now.AddDays(reviewedDays));

    /// <summary>A choice-question snapshot whose correct option names the meaning.</summary>
    public static VocabularyErrorProneDisplay Display(string word, string meaning)
    {
        var id = Guid.NewGuid();
        return new(1, word, JsonSerializer.Serialize(new[] { new { optionId = id, text = meaning } }), id, null);
    }

    public static VocabularyWordListService BuildService(Repository repository, VocabularyFsrsOptions? fsrs = null) =>
        new(repository, OverviewTestSupport.Memory(fsrs), new OverviewTestSupport.Clock());

    internal sealed class Repository : IVocabularyWordListRepository, IVocabularyWordListSnapshot
    {
        public bool StudentExists { get; set; } = true;
        public IReadOnlyList<VocabularyWordListCard> Cards { get; set; } = [];
        public Dictionary<CardKey, VocabularyErrorProneDisplay> Displays { get; } = [];
        public Func<CancellationToken, Task>? BeforeRead { get; set; }
        public List<IReadOnlyList<CardKey>> SnapshotRequests { get; } = [];
        public int Opens { get; private set; }
        public int Disposals { get; private set; }

        public Task<IVocabularyWordListSnapshot> OpenAsync(Guid studentId, CancellationToken cancellationToken = default)
        { cancellationToken.ThrowIfCancellationRequested(); Opens++; return Task.FromResult<IVocabularyWordListSnapshot>(this); }

        public async Task<IReadOnlyList<VocabularyWordListCard>> ReadCardsAsync(CancellationToken cancellationToken = default)
        { if (BeforeRead is not null) await BeforeRead(cancellationToken); cancellationToken.ThrowIfCancellationRequested(); return Cards; }

        public Task<IReadOnlyDictionary<CardKey, VocabularyErrorProneDisplay>> ReadSnapshotsAsync(IReadOnlyList<CardKey> keys,
            DateTimeOffset now, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SnapshotRequests.Add(keys);
            IReadOnlyDictionary<CardKey, VocabularyErrorProneDisplay> result = keys.Where(Displays.ContainsKey)
                .ToDictionary(key => key, key => Displays[key]);
            return Task.FromResult(result);
        }

        public ValueTask DisposeAsync() { Disposals++; return ValueTask.CompletedTask; }
    }

    internal sealed class ApiHost(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client => client;

        public static async Task<ApiHost> CreateAsync(Action<IServiceCollection> register, Action<WebApplication>? map = null)
        {
            var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));
            register(builder.Services);
            var app = builder.Build();
            if (map is null) app.MapVocabularyWordListHttpEndpoints();
            else map(app);
            await app.StartAsync();
            var feature = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()
                ?? throw new InvalidOperationException("Addresses are unavailable.");
            return new(app, new HttpClient { BaseAddress = new Uri(feature.Addresses.Single()), Timeout = TimeSpan.FromSeconds(10) });
        }

        public async ValueTask DisposeAsync() { client.Dispose(); await app.DisposeAsync(); }
    }
}
