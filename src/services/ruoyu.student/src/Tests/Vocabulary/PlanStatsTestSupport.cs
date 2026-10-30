using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Service;

namespace Ruoyu.Study.Student.Domain.Tests;

internal static class PlanStatsTestSupport
{
    internal sealed class Repository : IVocabularyPlanStatsRepository, IVocabularyPlanStatsSnapshot
    {
        public IReadOnlyList<VocabPlanModel> Plans { get; set; } = [];
        public IReadOnlyDictionary<Guid, VocabularyPlanReactivation> Reactivations { get; set; } = new Dictionary<Guid, VocabularyPlanReactivation>();
        public IReadOnlyList<Guid> Requested { get; private set; } = [];
        public IReadOnlyList<VocabularyPlanStatsScope> Scopes { get; private set; } = [];
        public IReadOnlyDictionary<Guid, VocabularyPlanStatsCounts> Counts { get; set; } = new Dictionary<Guid, VocabularyPlanStatsCounts>();
        public Func<int, IReadOnlyList<VocabPlanModel>>? OnOpen { get; set; }
        public int Opens { get; private set; }
        public int Disposals { get; private set; }
        public Task<IVocabularyPlanStatsSnapshot> OpenAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default)
        { cancellationToken.ThrowIfCancellationRequested(); Opens++; if (OnOpen is not null) Plans = OnOpen(Opens); Requested = ids; return Task.FromResult<IVocabularyPlanStatsSnapshot>(this); }
        public Task<IReadOnlyDictionary<Guid, VocabularyPlanStatsCounts>> ReadCountsAsync(IReadOnlyList<VocabularyPlanStatsScope> scopes, CancellationToken cancellationToken = default)
        { cancellationToken.ThrowIfCancellationRequested(); Scopes = scopes; return Task.FromResult(Counts); }
        public ValueTask DisposeAsync() { Disposals++; return ValueTask.CompletedTask; }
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
            app.MapVocabularyPlanStatsHttpEndpoints();
            await app.StartAsync();
            var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()
                ?? throw new InvalidOperationException("Server addresses are unavailable.");
            return new ApiHost(app, new HttpClient { BaseAddress = new Uri(addresses.Addresses.Single()), Timeout = TimeSpan.FromSeconds(10) });
        }
        public async ValueTask DisposeAsync() { client.Dispose(); await app.DisposeAsync(); }
    }
}
