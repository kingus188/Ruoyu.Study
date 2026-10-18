using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure;
using Ruoyu.Study.MistakeBff.HttpClients;
using Xunit;

namespace Ruoyu.Study.MistakeUploadBff.Shared.Tests;

public sealed class BatchStatusLookupTests : TestBase
{
    public BatchStatusLookupTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ExactLookupsFindRecordsBeyond100And500WithStableDuplicatesAsync()
    {
        // A 601-record catalog includes records beyond Student's 100-record list cap and the old documented depth of 500.
        var records = Enumerable.Range(1, 601).Select(n => new UploadRecordDto
        {
            Id = RecordId(n), Status = (n - 1) % 5 + 1
        }).ToList();
        var requested = new[] { RecordId(501).ToUpperInvariant(), RecordId(101), RecordId(501), RecordId(602) }
            .Concat(records.Take(5).Select(r => r.Id)).ToArray();
        using var handler = new Handler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            path.Should().StartWith("/api/students/student-1/uploads/");
            var record = records.SingleOrDefault(r => Guid.Parse(r.Id) == Guid.Parse(path.Split('/').Last()));
            return Task.FromResult(record is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : Present(record));
        });
        using var student = Student(handler);
        using var host = Host(student);
        using var client = Authenticated(host.CreateClient());
        var response = await client.PostAsJsonAsync("/api/pending/batch-status?studentId=student-1", new { ids = requested });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = body.RootElement.GetProperty("data").EnumerateArray().ToArray();
        data.Select(item => item.GetProperty("id").GetString()).Should().Equal(requested);
        data.Select(item => item.GetProperty("exists").GetBoolean()).Should().Equal(true, true, true, false, true, true, true, true, true);
        data.Select(item => item.GetProperty("status").GetString()).Should().Equal(
            "processing", "processing", "processing", null, "processing", "processing", "completed", "failed", "returned");
        handler.Paths.Count.Should().Be(8);
        handler.Paths.Select(p => p.Split('/').Last()).Should().Equal(requested.Where((_, i) => i != 2));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    public async Task EmptyOrNullIdsSucceedWithoutStudentCallsAsync(string ids)
    {
        using var handler = new Handler((_, _) => throw new InvalidOperationException("Unexpected Student call."));
        using var student = Student(handler);
        using var host = Host(student);
        using var client = Authenticated(host.CreateClient());
        using var content = new StringContent("{\"ids\":" + ids + "}", System.Text.Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/api/pending/batch-status?studentId=student-1", content);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("success").GetBoolean().Should().BeTrue();
        body.RootElement.GetProperty("data").GetArrayLength().Should().Be(0);
        handler.Paths.Should().BeEmpty();
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    [InlineData("123")]
    public async Task InvalidEntryFailsWholeBatchBeforeAnyReadAsync(string invalid)
    {
        using var handler = new Handler((_, _) => throw new InvalidOperationException("Unexpected Student call."));
        using var student = Student(handler);
        using var host = Host(student);
        using var client = Authenticated(host.CreateClient());
        using var content = new StringContent("{\"ids\":[\"" + RecordId(1) + "\"," + invalid + "]}", System.Text.Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/api/pending/batch-status?studentId=student-1", content);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        handler.Paths.Should().BeEmpty();
    }

    [Theory]
    [InlineData(401)]
    [InlineData(429)]
    [InlineData(503)]
    [InlineData(200)]
    public async Task MidBatchFailureReturnsSafe502AndStopsWithoutPartialResultsAsync(int status)
    {
        using var handler = new Handler((request, _) => Task.FromResult(request.RequestUri!.AbsolutePath.EndsWith(RecordId(1))
            ? Present(new UploadRecordDto { Id = RecordId(1), Status = 1 })
            : new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent("synthetic-private-body") }));
        using var student = Student(handler);
        using var host = Host(student);
        using var client = Authenticated(host.CreateClient());
        var response = await client.PostAsJsonAsync("/api/pending/batch-status?studentId=student-1", new { ids = new[] { RecordId(1), RecordId(2), RecordId(3) } });
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("synthetic-private-body").And.NotContain("exists").And.NotContain("data");
        using var body = JsonDocument.Parse(text);
        body.RootElement.GetProperty("success").GetBoolean().Should().BeFalse();
        handler.Paths.Count.Should().Be(2);
    }

    [Theory]
    [InlineData("before")]
    [InlineData("during")]
    [InlineData("between")]
    public async Task CancellationDoesNotStartLaterReadsAsync(string phase)
    {
        using var caller = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new Handler(async (_, ct) =>
        {
            if (phase == "during")
            {
                entered.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            }
            if (phase == "between") caller.Cancel();
            return Present(new UploadRecordDto { Id = RecordId(1), Status = 1 });
        });
        using var student = Student(handler);
        using var host = Host(student);
        using var client = Authenticated(host.CreateClient());
        if (phase == "before") caller.Cancel();
        var task = client.PostAsJsonAsync("/api/pending/batch-status?studentId=student-1", new { ids = new[] { RecordId(1), RecordId(2) } }, caller.Token);
        if (phase == "during")
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            caller.Cancel();
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        handler.Paths.Count.Should().Be(phase == "before" ? 0 : 1);
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Host(HttpClient student) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IStudentHttpClient>();
            services.AddSingleton<IStudentHttpClient>(new StudentHttpClient(student, NullLogger<StudentHttpClient>.Instance));
        }));
    private HttpClient Authenticated(HttpClient client)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateJwtToken());
        return client;
    }
    private static string RecordId(int n) => $"cd77af7b-8d0e-449c-9078-{n:000000000000}";
    private static HttpClient Student(Handler handler) => new(handler) { BaseAddress = new Uri("https://student.fixture.invalid") };
    private static HttpResponseMessage Present(UploadRecordDto record) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new { success = true, data = record })
    };
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public List<string> Paths { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Paths.Add(request.RequestUri!.AbsolutePath);
            return send(request, ct);
        }
    }
}
