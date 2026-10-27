using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;
using static Ruoyu.Study.Student.Domain.Tests.OverviewTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyOverviewHttpEndpointTests
{
    private static Task<ApiHost> StartAsync(Repository repository, Scope scope) => ApiHost.CreateAsync(services =>
    {
        services.AddSingleton<IVocabularyOverviewRepository>(repository);
        services.AddSingleton<IVocabularyScopeEntryReader>(scope);
        services.AddSingleton(Memory());
        services.AddSingleton<TimeProvider>(new Clock());
        services.AddScoped<VocabularyOverviewService>();
    });

    [Fact]
    public async Task SuccessSerializesFullPlanAndDocumentedCountersWithoutSensitiveFields()
    {
        var repository = new Repository { ActivePlan = Plan(), Cards = [Card("old", "meaning", 21)] };
        await using var host = await StartAsync(repository, new Scope { Entries = [Entry("new", "m")] });
        var response = await host.Client.GetAsync($"/api/vocabulary/students/{TestStudent}/overview?tzOffsetMinutes=840");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        var root = JsonSerializer.Deserialize<JsonElement>(raw);
        Assert.True(root.GetProperty("success").GetBoolean());
        var data = root.GetProperty("data");
        Assert.Equal(1, data.GetProperty("vocabularySize").GetInt32());
        Assert.Equal(1, data.GetProperty("stages").GetProperty("new").GetInt32());
        Assert.Equal(1, data.GetProperty("dueReviews").GetInt32());
        Assert.Equal("2026-10-11", data.GetProperty("localDate").GetString());
        Assert.Equal(Now, data.GetProperty("requestNow").GetDateTimeOffset());
        var plan = data.GetProperty("plan");
        Assert.Equal(14, plan.EnumerateObject().Count());
        // IKLY0N: teacherAdjustedAt is only returned by GET plan (active) and GET today.
        Assert.DoesNotContain("teacherAdjustedAt", raw, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(repository.ActivePlan.Id, plan.GetProperty("id").GetGuid());
        Assert.Equal("Teacher", plan.GetProperty("controller").GetString());
        Assert.Equal("Active", plan.GetProperty("status").GetString());
        Assert.Equal(new[] { "u2", "u1" }, plan.GetProperty("unitIds").EnumerateArray().Select(x => x.GetString()).ToArray());
        // bookId / unitIds mirror the first of the ordered segments.
        var segment = Assert.Single(plan.GetProperty("segments").EnumerateArray());
        Assert.Equal(plan.GetProperty("bookId").GetString(), segment.GetProperty("bookId").GetString());
        Assert.Equal(new[] { "u2", "u1" }, segment.GetProperty("unitIds").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.DoesNotContain("meaning", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("correct", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("bad-id", "", "VOCAB_STUDENT_ID_INVALID")]
    [InlineData("00000000-0000-0000-0000-000000000000", "", "VOCAB_STUDENT_ID_INVALID")]
    [InlineData("valid", "?tzOffsetMinutes=841", "VOCAB_TIMEZONE_INVALID")]
    [InlineData("valid", "?tzOffsetMinutes=-721", "VOCAB_TIMEZONE_INVALID")]
    [InlineData("valid", "?tzOffsetMinutes=1.0", "VOCAB_TIMEZONE_INVALID")]
    [InlineData("valid", "?tzOffsetMinutes=", "VOCAB_TIMEZONE_INVALID")]
    [InlineData("valid", "?tzOffsetMinutes=0&tzOffsetMinutes=1", "VOCAB_TIMEZONE_INVALID")]
    [InlineData("valid", "?tzOffsetMinutes=0&tzOffsetMinutes=0", "VOCAB_TIMEZONE_INVALID")]
    public async Task InvalidAndRepeatedInputsReturn400BeforeOpeningSnapshot(string id, string query, string code)
    {
        var repository = new Repository();
        await using var host = await StartAsync(repository, new Scope());
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{(id == "valid" ? TestStudent.ToString() : id)}/overview{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(0, repository.Opens);
    }

    [Fact]
    public async Task MissingStudentUnavailableCatalogAndNoPlanReturnDistinctEnvelopes()
    {
        var repository = new Repository { StudentExists = false };
        var scope = new Scope();
        await using var host = await StartAsync(repository, scope);
        using var missing = await host.Client.GetAsync($"/api/vocabulary/students/{TestStudent}/overview");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("VOCAB_STUDENT_NOT_FOUND", (await missing.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        repository.StudentExists = true;
        using var empty = await host.Client.GetAsync($"/api/vocabulary/students/{TestStudent}/overview?tzOffsetMinutes=-720");
        var data = (await empty.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(JsonValueKind.Null, data.GetProperty("plan").ValueKind);
        Assert.Equal("2026-10-11", data.GetProperty("localDate").GetString());
        Assert.Equal(0, scope.Reads);
        repository.ActivePlan = Plan();
        scope.BeforeRead = _ => throw new VocabCatalogUnavailableException();
        using var failed = await host.Client.GetAsync($"/api/vocabulary/students/{TestStudent}/overview");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Equal("VOCAB_CATALOG_UNAVAILABLE", (await failed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(3, repository.Disposals);
    }

    [Fact]
    public async Task ClientCancellationReachesScopeAndDisposesRequestSnapshot()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var repository = new Repository { ActivePlan = Plan() };
        var scope = new Scope
        {
            BeforeRead = async token =>
        { started.SetResult(); try { await Task.Delay(Timeout.Infinite, token); } finally { ended.SetResult(); } }
        };
        await using var host = await StartAsync(repository, scope);
        using var cancel = new CancellationTokenSource();
        var request = host.Client.GetAsync($"/api/vocabulary/students/{TestStudent}/overview", cancel.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(5));
        for (var i = 0; i < 100 && repository.Disposals == 0; i++) await Task.Delay(10);
        Assert.Equal(1, repository.Disposals);
    }
}
