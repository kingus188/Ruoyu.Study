using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using TeacherWebApi.Services;
using Xunit;

namespace TeacherWebApi.Tests;

public sealed class StudentStatisticsBudgetTests
{
    private static IConfiguration Configuration(int concurrency, int queue = 64) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Teacher:Statistics:MaxConcurrency"] = concurrency.ToString(),
            ["Teacher:Statistics:QueueLimit"] = queue.ToString(),
        }).Build();

    [Fact]
    public async Task SeparateClientsShareOneConcurrencyBudgetAsync()
    {
        using var budget = new StudentStatisticsBudget(Configuration(2));
        var state = new State();
        using var first = new HttpMessageInvoker(new StudentStatisticsHandler(budget, NullLogger<StudentStatisticsHandler>.Instance) { InnerHandler = new Handler(state) });
        using var second = new HttpMessageInvoker(new StudentStatisticsHandler(budget, NullLogger<StudentStatisticsHandler>.Instance) { InnerHandler = new Handler(state) });
        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(i =>
            (i % 2 == 0 ? first : second).SendAsync(new HttpRequestMessage(HttpMethod.Get, "http://fixture/statistics"), default)));
        foreach (var response in responses) { Assert.Equal(HttpStatusCode.OK, response.StatusCode); response.Dispose(); }
        Assert.Equal(2, state.Peak);
    }

    [Fact]
    public async Task FullQueueRejectsAndCancelledWaiterDoesNotConsumeAPermitAsync()
    {
        using var budget = new StudentStatisticsBudget(Configuration(1, 1));
        using var first = await budget.TryAcquireAsync(default);
        using var cancelled = new CancellationTokenSource();
        var waiting = budget.TryAcquireAsync(cancelled.Token);
        Assert.Null(await budget.TryAcquireAsync(default));
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        first!.Dispose();
        using var next = await budget.TryAcquireAsync(default);
        Assert.NotNull(next);
    }

    [Fact]
    public async Task CancelledRequestStillPropagatesCancellationWhenTheQueueIsFullAsync()
    {
        using var budget = new StudentStatisticsBudget(Configuration(1, 1));
        using var active = await budget.TryAcquireAsync(default);
        using var cancellation = new CancellationTokenSource();
        var waiting = budget.TryAcquireAsync(cancellation.Token);
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => budget.TryAcquireAsync(new CancellationToken(true)));
        }
        finally
        {
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        }
    }

    [Fact]
    public async Task TransportFailureReleasesTheSharedPermitAsync()
    {
        using var budget = new StudentStatisticsBudget(Configuration(1));
        using var client = new HttpMessageInvoker(new StudentStatisticsHandler(budget, NullLogger<StudentStatisticsHandler>.Instance) { InnerHandler = new ThrowingHandler() });
        await Assert.ThrowsAsync<HttpRequestException>(() => client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "http://fixture/statistics"), default));
        using var next = await budget.TryAcquireAsync(default);
        Assert.NotNull(next);
    }

    private sealed class State { public int Active; public int Peak; }
    private sealed class Handler(State state) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var active = Interlocked.Increment(ref state.Active);
            int peak; while ((peak = state.Peak) < active && Interlocked.CompareExchange(ref state.Peak, active, peak) != peak) { }
            try { await Task.Delay(10, ct); return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") }; }
            finally { Interlocked.Decrement(ref state.Active); }
        }
    }
    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => throw new HttpRequestException("Fixture failure");
    }
}
