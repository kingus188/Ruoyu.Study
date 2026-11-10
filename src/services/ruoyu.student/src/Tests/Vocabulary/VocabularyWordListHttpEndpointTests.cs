using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.Student.Domain.Models;
using Xunit;
using static Ruoyu.Study.Student.Domain.Tests.WordListTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyWordListHttpEndpointTests
{
    [Theory]
    [InlineData("", "VOCAB_WORD_VIEW_INVALID")]
    [InlineData("view=", "VOCAB_WORD_VIEW_INVALID")]
    [InlineData("view=Mastered", "VOCAB_WORD_VIEW_INVALID")]
    [InlineData("view=due&view=due", "VOCAB_WORD_VIEW_INVALID")]
    [InlineData("view=due&q=a&q=a", "VOCAB_WORD_QUERY_INVALID")]
    [InlineData("view=due&q=123456789012345678901234567890123456789012345678901", "VOCAB_WORD_QUERY_INVALID")]
    [InlineData("view=due&page=0", "VOCAB_PAGING_INVALID")]
    [InlineData("view=due&size=101", "VOCAB_PAGING_INVALID")]
    [InlineData("view=due&size=20&size=20", "VOCAB_PAGING_INVALID")]
    public async Task InvalidQueryDoesNotOpenDatabase(string query, string code)
    {
        var repo = new Repository(); await using var host = await ApiHost.CreateAsync(services => services.AddSingleton(BuildService(repo)));
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/words?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(0, repo.Opens);
    }

    [Theory] [InlineData("invalid")] [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task InvalidStudentDoesNotOpenDatabase(string student)
    {
        var repo = new Repository(); await using var host = await ApiHost.CreateAsync(services => services.AddSingleton(BuildService(repo)));
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{student}/words?view=due");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Equal(0, repo.Opens);
    }

    [Fact]
    public async Task SerializesExplicitFieldsOnlyAndMissingStudentEnvelope()
    {
        var repo = new Repository { Cards = [Card("light", "lamp", stability: 30)] };
        var display = Display("Light", "n. 灯");
        repo.Displays[new CardKey("light", "lamp")] = display;
        await using var host = await ApiHost.CreateAsync(services => services.AddSingleton(BuildService(repo)));
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/words?view=mastered&q=lig&page=1&size=5");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(display.CorrectOptionId!.Value.ToString(), text);
        foreach (var key in new[] { "optionId", "options", "difficulty", "version", "planId" }) Assert.DoesNotContain(key, text);
        var data = JsonDocument.Parse(text).RootElement.GetProperty("data");
        Assert.Equal("mastered", data.GetProperty("view").GetString());
        Assert.Equal("lig", data.GetProperty("query").GetString());
        Assert.Equal(5, data.GetProperty("size").GetInt32());
        Assert.Equal(1, data.GetProperty("counts").GetProperty("mastered").GetInt32());
        var item = data.GetProperty("items")[0];
        Assert.Equal("Light", item.GetProperty("word").GetString());
        var meaning = item.GetProperty("meanings")[0];
        Assert.Equal("n. 灯", meaning.GetProperty("meaning").GetString());
        Assert.Equal("mastered", meaning.GetProperty("stage").GetString());
        foreach (var field in new[] { "meaningKey", "snapshotIncomplete", "dueAt", "reps", "lapses", "firstLearnedAt", "lastReviewedAt" })
            Assert.True(meaning.TryGetProperty(field, out _), field);
        repo.StudentExists = false;
        using var missing = await host.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/words?view=due");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains("VOCAB_STUDENT_NOT_FOUND", await missing.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task QueryFailureReturnsFixedEnvelopeAndReleasesSnapshot()
    {
        var repo = new Repository { BeforeRead = _ => throw new InvalidOperationException("private SQL password") };
        await using var host = await ApiHost.CreateAsync(services => services.AddSingleton(BuildService(repo)));
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/words?view=due");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", text); Assert.Contains("VOCAB_STATISTICS_UNAVAILABLE", text);
        Assert.Equal(1, repo.Disposals);
    }

    [Fact]
    public async Task HttpCancellationReachesQueryAndDisposesSnapshot()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var repo = new Repository { BeforeRead = async token => { started.TrySetResult(); try { await Task.Delay(30000, token); } finally { stopped.TrySetResult(); } } };
        await using var host = await ApiHost.CreateAsync(services => services.AddSingleton(BuildService(repo)));
        using var cancel = new CancellationTokenSource();
        var request = host.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/words?view=due", cancel.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5)); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5));
        for (var i = 0; i < 50 && repo.Disposals == 0; i++) await Task.Delay(20);
        Assert.Equal(1, repo.Disposals);
    }
}
