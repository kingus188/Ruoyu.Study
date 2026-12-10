using System.Net;
using System.Net.Http.Json;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class ExamArchiveTests
{
    [Fact]
    public async Task ClosedJobReturnsTheArchiveSnapshotEvenWhenTheListIsStale()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid().ToString();
        var job = Guid.NewGuid();
        var path = $"/api/students/{student}/exams/{Guid.NewGuid()}";
        factory.Students.Add(new StudentInfo { Id = student });
        factory.OriginalsConfiguration["SharedOriginals:PortalKey"] = "fixture-key-for-exam-archive-with-32-bytes";
        factory.Originals.Respond = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content =
            JsonContent.Create(new { data = new { pageCount = 2, analysisJob = job, resultTotal = 4, resultIncorrect = 2, resultUncertain = 1 } }) });
        factory.Emenda.Setup(x => x.GetJobAsync(job, It.IsAny<CancellationToken>())).ThrowsAsync(new EmendaFailureException(404, "EMENDA_NOT_FOUND"));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        var response = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(path + "/analysis");
        var data = response.GetProperty("data");
        Assert.Equal("Closed", data.GetProperty("status").GetString());
        Assert.Equal(4, data.GetProperty("summary").GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task PhotoUploadForwardsOnePageOnlyAfterOwnershipCheck()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        var path = $"/api/students/{student}/worksheet-pages";
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        factory.OriginalsConfiguration["SharedOriginals:PortalKey"] = "fixture-key-for-exam-archive-with-32-bytes";
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        using var denied = new ByteArrayContent([1]);
        denied.Headers.ContentType = new("image/png");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsync($"/api/students/{Guid.NewGuid()}/worksheet-pages", denied)).StatusCode);
        Assert.Empty(factory.Originals.Calls);
        byte[] expected = [1, 2, 3];
        using var form = new ByteArrayContent(expected);
        form.Headers.ContentType = new("image/png");
        factory.Originals.Respond = async (request, ct) =>
        {
            Assert.Equal(path, request.RequestUri!.AbsolutePath);
            Assert.Equal(expected, await request.Content!.ReadAsByteArrayAsync(ct));
            return AiTutorFactory.Response("""{"success":true}""");
        };
        (await client.PutAsync(path, form)).EnsureSuccessStatusCode();
        Assert.Single(factory.Originals.Calls);
        Assert.Empty(factory.Emenda.Invocations);
    }

    [Fact]
    public async Task ExplicitAnalysisBindsVerifiedPagesBeforeStartingAndResumesOnRetry()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid().ToString();
        var path = $"/api/students/{student}/exams/{Guid.NewGuid()}";
        factory.Students.Add(new StudentInfo { Id = student });
        factory.OriginalsConfiguration["SharedOriginals:PortalKey"] = "fixture-key-for-exam-archive-with-32-bytes";
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        var job = new EmendaJob(Guid.NewGuid(), student, 8, "AwaitingStart", 0, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, [], []);
        var pages = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var bound = false;
        factory.Originals.Respond = (request, _) =>
        {
            var route = request.RequestUri!.AbsolutePath;
            if (route == path)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { data = new { pageCount = 2, analysisJob = bound ? job.Id : (Guid?)null } }) });
            if (route == path + "/page-ids")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { data = pages }) });
            Assert.Equal(path + "/analysis/" + job.Id, route);
            bound = true;
            return Task.FromResult(AiTutorFactory.Response("""{"success":true}"""));
        };
        factory.Emenda.Setup(x => x.SubmitPagesAsync(student, pages, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        factory.Emenda.Setup(x => x.GetJobAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(job with { Status = "Queued" });
        factory.Emenda.Setup(x => x.StartAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(() =>
        {
            Assert.True(bound);
            return job with { Status = "Queued" };
        });
        (await client.PostAsync(path + "/analysis", null)).EnsureSuccessStatusCode();
        (await client.PostAsync(path + "/analysis", null)).EnsureSuccessStatusCode();
        factory.Emenda.Verify(x => x.SubmitPagesAsync(student, pages, It.IsAny<CancellationToken>()), Times.Once);
        factory.Emenda.Verify(x => x.StartAsync(job.Id, It.IsAny<CancellationToken>()), Times.Once);
    }
}
