using System.Net;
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
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>Check-in calendar HTTP contract on a real loopback Kestrel host with a controlled repository.</summary>
public sealed class VocabularyCheckInHttpEndpointTests
{
    private const string Student = "00000000-0000-0000-0000-0000000000c1";

    [Theory]
    [InlineData("not-a-guid", "from=2026-10-01&to=2026-10-31", "VOCAB_STUDENT_ID_INVALID")]
    [InlineData(Student, "to=2026-10-31", "VOCAB_CHECKIN_RANGE_INVALID")]
    [InlineData(Student, "from=2026-10-1&to=2026-10-31", "VOCAB_CHECKIN_RANGE_INVALID")]
    [InlineData(Student, "from=2026-10-31&to=2026-10-01", "VOCAB_CHECKIN_RANGE_INVALID")]
    [InlineData(Student, "from=2026-10-01&to=2026-12-02", "VOCAB_CHECKIN_RANGE_INVALID")]
    [InlineData(Student, "from=2026-10-01&from=2026-10-02&to=2026-10-31", "VOCAB_CHECKIN_RANGE_INVALID")]
    [InlineData(Student, "from=2026-10-01&to=2026-10-31&tzOffsetMinutes=841", "VOCAB_TIMEZONE_INVALID")]
    [InlineData(Student, "from=2026-10-01&to=2026-10-31&tzOffsetMinutes=1.5", "VOCAB_TIMEZONE_INVALID")]
    public async Task InvalidRequestsReturn400WithoutReading(string student, string query, string code)
    {
        var repository = new Repository(new VocabularyCheckInHistory(true, [], []));
        await using var host = await Host.StartAsync(repository);
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{student}/check-ins?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());
        Assert.Equal(0, repository.Reads);
    }

    [Fact]
    public async Task SuccessReturnsDaysTotalsAndStreakAndMissingStudentIs404()
    {
        var plan = new VocabularyCheckInPlan(Guid.NewGuid(), VocabPlanStatus.Active,
            new DateTimeOffset(2026, 10, 18, 2, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 18, 2, 0, 0, TimeSpan.Zero), null);
        var repository = new Repository(new VocabularyCheckInHistory(true, [plan], [new DateOnly(2026, 10, 19)]));
        await using var host = await Host.StartAsync(repository);
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{Student}/check-ins?from=2026-10-17&to=2026-10-21&tzOffsetMinutes=480");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.True(root.GetProperty("success").GetBoolean());
        var data = root.GetProperty("data");
        Assert.Equal(new[] { "studentId", "today", "firstPlanDate", "totalCheckInDays", "currentStreak", "days" },
            data.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("2026-10-20", data.GetProperty("today").GetString());
        Assert.Equal("2026-10-18", data.GetProperty("firstPlanDate").GetString());
        Assert.Equal(1, data.GetProperty("totalCheckInDays").GetInt32());
        Assert.Equal(1, data.GetProperty("currentStreak").GetInt32());
        Assert.Equal(new[] { "noPlan", "missed", "checkedIn", "pending", "future" },
            data.GetProperty("days").EnumerateArray().Select(d => d.GetProperty("state").GetString()).ToArray());
        Assert.Equal("2026-10-17", data.GetProperty("days")[0].GetProperty("date").GetString());

        repository.History = new VocabularyCheckInHistory(false, [], []);
        using var missing = await host.Client.GetAsync($"/api/vocabulary/students/{Student}/check-ins?from=2026-10-17&to=2026-10-21");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private sealed class Repository(VocabularyCheckInHistory history) : IVocabularyCheckInRepository
    {
        public VocabularyCheckInHistory History { get; set; } = history;
        public int Reads { get; private set; }
        public Task<VocabularyCheckInHistory> ReadAsync(Guid studentId, CancellationToken cancellationToken = default)
        { Reads++; return Task.FromResult(History); }
    }

    // 2026-10-20 08:00 at +08:00.
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 10, 20, 0, 0, 0, TimeSpan.Zero);
    }

    private sealed class Host(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client => client;
        public static async Task<Host> StartAsync(IVocabularyCheckInRepository repository)
        {
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
            builder.Services.AddSingleton(repository);
            builder.Services.AddSingleton<TimeProvider>(new Clock());
            builder.Services.AddScoped<VocabularyCheckInService>();
            var app = builder.Build();
            app.MapVocabularyCheckInHttpEndpoints();
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new Host(app, new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(10) });
        }
        public async ValueTask DisposeAsync() { client.Dispose(); await app.DisposeAsync(); }
    }
}
