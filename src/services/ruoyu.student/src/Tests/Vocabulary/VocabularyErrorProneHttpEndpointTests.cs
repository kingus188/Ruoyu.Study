using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static Ruoyu.Study.Student.Domain.Tests.ErrorProneTestSupport;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyErrorProneHttpEndpointTests
{
    [Theory]
    [InlineData("page=")] [InlineData("page=a")] [InlineData("page=0")] [InlineData("page=-1")]
    [InlineData("size=")] [InlineData("size=0")] [InlineData("size=101")] [InlineData("size=1.5")]
    [InlineData("page=1&page=1")] [InlineData("size=20&size=20")] [InlineData("page=2147483647&size=100")]
    public async Task InvalidPagingDoesNotOpenDatabase(string query)
    {
        var repo = new Repository(); await using var host = await ApiHost.CreateAsync(services => services.AddSingleton(BuildService(repo)));
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/error-prone?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VOCAB_PAGING_INVALID", json.GetProperty("code").GetString()); Assert.Equal(0, repo.Opens);
    }
    [Theory] [InlineData("invalid")] [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task InvalidStudentDoesNotOpenDatabase(string student)
    {
        var repo = new Repository(); await using var host = await ApiHost.CreateAsync(services => services.AddSingleton(BuildService(repo)));
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{student}/error-prone");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Equal(0, repo.Opens);
    }
    [Fact]
    public async Task HttpSerializationPublishesOnlyExplicitStatisticsAndMissingStudentEnvelope()
    {
        var secret = Guid.NewGuid(); var repo = new Repository { Rows = [Row(direction: 1, prompt: "Word", correct: secret,
            snapshot: JsonSerializer.Serialize(new[] { new { optionId = secret, text = "Meaning" } }))] };
        await using var host = await ApiHost.CreateAsync(services => services.AddSingleton(BuildService(repo)));
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/error-prone");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(secret.ToString(), text); foreach (var key in new[] { "optionId", "correctOption", "selectedOption", "options", "isCorrect", "account", "secret" }) Assert.DoesNotContain(key, text);
        var json = JsonDocument.Parse(text).RootElement.GetProperty("data"); Assert.Equal(1, json.GetProperty("total").GetInt32());
        Assert.Equal("Meaning", json.GetProperty("items")[0].GetProperty("meaning").GetString());
        repo.StudentExists = false; using var missing = await host.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/error-prone");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode); Assert.Contains("VOCAB_STUDENT_NOT_FOUND", await missing.Content.ReadAsStringAsync());
    }
    [Fact]
    public async Task QueryFailureReturnsFixedEnvelopeWithoutSensitiveExceptionText()
    {
        var repo = new Repository { BeforeRead = _ => throw new InvalidOperationException("private SQL password") };
        await using var host = await ApiHost.CreateAsync(services => services.AddSingleton(BuildService(repo)));
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/error-prone");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync(); Assert.DoesNotContain("private", text); Assert.DoesNotContain("password", text);
        Assert.Contains("VOCAB_STATISTICS_UNAVAILABLE", text); Assert.Equal(1, repo.Disposals);
    }
    [Fact]
    public async Task HttpCancellationReachesQueryAndDisposesTransaction()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var repo = new Repository { BeforeRead = async token => { started.TrySetResult(); try { await Task.Delay(30000, token); } finally { stopped.TrySetResult(); } } };
        await using var host = await ApiHost.CreateAsync(services => services.AddSingleton(BuildService(repo)));
        using var cancel = new CancellationTokenSource(); var request = host.Client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/error-prone", cancel.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5)); cancel.Cancel(); await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5)); for (var i = 0; i < 50 && repo.Disposals == 0; i++) await Task.Delay(10); Assert.Equal(1, repo.Disposals);
    }
}
