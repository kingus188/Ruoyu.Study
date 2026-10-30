using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using static Ruoyu.Study.Student.Domain.Tests.OverviewTestSupport;
using static Ruoyu.Study.Student.Domain.Tests.PlanStatsTestSupport;
using Repository = Ruoyu.Study.Student.Domain.Tests.PlanStatsTestSupport.Repository;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyPlanStatsHttpEndpointTests
{
    private static Task<PlanStatsTestSupport.ApiHost> StartAsync(Repository repository, Scope scope) => PlanStatsTestSupport.ApiHost.CreateAsync(services => {
        services.AddSingleton<IVocabularyPlanStatsRepository>(repository);
        services.AddSingleton<IVocabularyScopeEntryReader>(scope); services.AddSingleton<TimeProvider>(new Clock());
        services.AddScoped<VocabularyPlanStatsService>();
    });
    [Fact]
    public async Task RepeatedPlanChangesReturnFixedUnavailableResponse()
    {
        var plan = Plan();
        var repository = new Repository { OnOpen = _ => { plan.Version++; return [plan]; } };
        await using var host = await StartAsync(repository, new Scope());
        using var response = await host.Client.PostAsJsonAsync("/api/vocabulary/plans/stats", new { planIds = new[] { plan.Id } });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VOCAB_STATISTICS_UNAVAILABLE", body.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"planIds\":[]}")]
    [InlineData("{\"planIds\":[\"bad\"]}")]
    [InlineData("{\"planIds\":[\"00000000-0000-0000-0000-000000000000\"]}")]
    [InlineData("{\"planIds\":[null]}")]
    [InlineData("[]")]
    [InlineData("{")]
    public async Task InvalidInputsReturn400BeforeAnyDatabaseRead(string body)
    {
        var repository = new Repository(); await using var host = await StartAsync(repository, new Scope());
        using var response = await host.Client.PostAsync("/api/vocabulary/plans/stats", new StringContent(body, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Equal(0, repository.Opens);
    }
    [Theory]
    [InlineData("841")][InlineData("-721")][InlineData("1.5")][InlineData("null")][InlineData("\"0\"")]
    public async Task InvalidTimezoneReturns400(string offset)
    {
        var repository = new Repository(); await using var host = await StartAsync(repository, new Scope());
        using var response = await host.Client.PostAsync("/api/vocabulary/plans/stats", new StringContent($"{{\"planIds\":[\"{Guid.NewGuid()}\"],\"tzOffsetMinutes\":{offset}}}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Equal(0, repository.Opens);
    }
    [Fact]
    public async Task RawInputLimitPrecedesDedupAndResponsesDistinguishMissingAndCatalogFailure()
    {
        var p = Plan(); var repository = new Repository { Plans = [p] }; var scope = new Scope();
        await using var host = await StartAsync(repository, scope);
        using var tooMany = await host.Client.PostAsJsonAsync("/api/vocabulary/plans/stats", new { planIds = Enumerable.Repeat(p.Id, 101) });
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode); Assert.Equal(0, repository.Opens);
        var missing = Guid.NewGuid();
        using var ok = await host.Client.PostAsJsonAsync("/api/vocabulary/plans/stats", new { planIds = new[] { missing.ToString(), p.Id.ToString("B").ToUpperInvariant(), p.Id.ToString("D") }, tzOffsetMinutes = -720 });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var raw = await ok.Content.ReadAsStringAsync(); var data = JsonSerializer.Deserialize<JsonElement>(raw).GetProperty("data");
        Assert.Equal(2, data.GetArrayLength()); Assert.Equal(2, data[0].EnumerateObject().Count());
        Assert.True(data[0].GetProperty("missing").GetBoolean());
        Assert.Equal("Active", data[1].GetProperty("status").GetString()); Assert.Equal(11, data[1].EnumerateObject().Count());
        Assert.DoesNotContain("teacherAdjustedAt", raw, StringComparison.OrdinalIgnoreCase); // IKLY0N: not part of plan-stats
        Assert.DoesNotContain("correct", raw, StringComparison.OrdinalIgnoreCase);
        scope.BeforeRead = _ => throw new VocabCatalogUnavailableException();
        using var fail = await host.Client.PostAsJsonAsync("/api/vocabulary/plans/stats", new { planIds = new[] { p.Id } });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, fail.StatusCode);
        Assert.Equal("VOCAB_CATALOG_UNAVAILABLE", (await fail.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }
    [Fact]
    public async Task HttpCancellationPropagatesToScopeAndReleasesSnapshot()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var p = Plan(); var repository = new Repository { Plans = [p] };
        var scope = new Scope { BeforeRead = async token => { started.SetResult(); try { await Task.Delay(Timeout.Infinite, token); } finally { ended.SetResult(); } } };
        await using var host = await StartAsync(repository, scope); using var cancel = new CancellationTokenSource();
        var request = host.Client.PostAsJsonAsync("/api/vocabulary/plans/stats", new { planIds = new[] { p.Id } }, cancel.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5)); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request); await ended.Task.WaitAsync(TimeSpan.FromSeconds(5));
        for (var i = 0; i < 100 && repository.Disposals == 0; i++) await Task.Delay(10);
        Assert.Equal(1, repository.Disposals);
    }
}
