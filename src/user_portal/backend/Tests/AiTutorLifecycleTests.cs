using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class AiTutorLifecycleTests
{
    private static DefaultHttpContext Context(CancellationToken ct = default)
    {
        var context = new DefaultHttpContext { RequestAborted = ct };
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("{\"text\":\"input-canary\"}"));
        return context;
    }
    private static AiTutorClient Service(AiTutorFactory factory) => factory.Services.GetRequiredService<AiTutorClient>();
    private static void SafeStatus(IActionResult result, int status)
    {
        var content = Assert.IsType<ContentResult>(result); Assert.Equal(status, content.StatusCode); Assert.DoesNotContain("canary", content.Content);
    }

    [Theory]
    [InlineData("send")] [InlineData("body")] [InlineData("input")]
    public async Task EveryAsyncPhaseSharesTheFiniteApplicationDeadlineAsync(string phase)
    {
        using var f = new AiTutorFactory { Timeout = TimeSpan.FromMilliseconds(250) };
        using var client = f.CreateClient(); var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stream = new GateStream(); using var contextBody = new MemoryStream();
        f.Handler.Respond = async (_, ct) =>
        {
            if (phase == "send") { entered.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) { Headers = { ContentType = new("application/json") } } };
        };
        var context = Context(); if (phase == "input") context.Request.Body = stream;
        var watch = Stopwatch.StartNew(); var result = await Service(f).ExecuteAsync(context.Request, false).WaitAsync(TimeSpan.FromSeconds(4));
        SafeStatus(result, 504); Assert.InRange(watch.Elapsed.TotalMilliseconds, 100, 3500);
        if (phase == "send") Assert.True(entered.Task.IsCompleted);
        else { Assert.True(stream.Entered.Task.IsCompleted); Assert.True(stream.Cancelled.Task.IsCompleted); }
        if (phase == "body") Assert.True(stream.Disposed);
        Assert.Equal(phase == "input" ? 0 : 1, f.Handler.Calls.Count);
    }

    [Fact]
    public async Task BodyBudgetDoesNotRestartAfterHeadersAsync()
    {
        using var f = new AiTutorFactory { Timeout = TimeSpan.FromMilliseconds(800) }; using var client = f.CreateClient();
        using var stream = new GateStream();
        f.Handler.Respond = async (_, ct) =>
        {
            await Task.Delay(500, ct);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) { Headers = { ContentType = new("application/json") } } };
        };
        var watch = Stopwatch.StartNew(); SafeStatus(await Service(f).ExecuteAsync(Context().Request, false).WaitAsync(TimeSpan.FromSeconds(4)), 504);
        Assert.True(stream.Entered.Task.IsCompleted); Assert.True(stream.Cancelled.Task.IsCompleted);
        Assert.InRange(watch.Elapsed.TotalMilliseconds, 600, 1150); Assert.True(stream.Disposed); Assert.Single(f.Handler.Calls);
    }

    [Theory]
    [InlineData("before")] [InlineData("send")] [InlineData("body")] [InlineData("wrapped-send")] [InlineData("wrapped-body")]
    [InlineData("input")] [InlineData("wrapped-input")]
    public async Task CallerCancellationWinsIncludingWrappedTransportErrorsAsync(string phase)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient(); using var cancel = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); using var stream = new GateStream { WrapCancellation = phase is "wrapped-body" or "wrapped-input" };
        f.Handler.Respond = async (_, ct) =>
        {
            if (phase is "send" or "wrapped-send")
            {
                entered.TrySetResult(); try { await Task.Delay(Timeout.Infinite, ct); }
                catch (OperationCanceledException) when (phase == "wrapped-send") { throw new HttpRequestException("exception-canary", new IOException("nested-canary")); }
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) { Headers = { ContentType = new("application/json") } } };
        };
        if (phase == "before") cancel.Cancel();
        var context = Context(cancel.Token); if (phase.Contains("input")) context.Request.Body = stream;
        var operation = Service(f).ExecuteAsync(context.Request, false);
        if (phase != "before") { await (phase.Contains("body") || phase.Contains("input") ? stream.Entered.Task : entered.Task).WaitAsync(TimeSpan.FromSeconds(3)); cancel.Cancel(); }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await operation.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(phase == "before" || phase.Contains("input") ? 0 : 1, f.Handler.Calls.Count);
        if (phase.Contains("body")) Assert.True(stream.Disposed);
        Assert.DoesNotContain(f.Logs.Messages, x => x.Contains("AI Tutor request failed") || x.Contains("exception-canary") || x.Contains("nested-canary"));
    }

    [Fact]
    public async Task CancellingOneOperationCannotCancelAnotherAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient(); using var cancel = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Handler.Respond = async (_, ct) =>
        {
            if (f.Handler.Calls.Count == 1) { entered.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); }
            return AiTutorFactory.Response("{\"subject\":\"\",\"question\":\"q\"}");
        };
        var first = Service(f).ExecuteAsync(Context(cancel.Token).Request, false); await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        var second = Service(f).ExecuteAsync(Context().Request, false); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await first.WaitAsync(TimeSpan.FromSeconds(3)));
        SafeStatus(await second.WaitAsync(TimeSpan.FromSeconds(3)), 200); Assert.Equal(2, f.Handler.Calls.Count);
    }

    [Fact]
    public async Task NoSuccessHeadersOrBodyStartBeforeCompleteUpstreamJsonAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        using var stream = new GateStream { Result = Encoding.UTF8.GetBytes("{\"subject\":\"\",\"question\":\"q\"}") };
        f.Handler.Respond = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) { Headers = { ContentType = new("application/json") } } });
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/ai-tutor/problems/recognize") { Content = new StringContent("{\"text\":\"q\"}", Encoding.UTF8, "application/json") };
        request.Headers.Authorization = new("Bearer", AiTutorFactory.Token());
        var operation = client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        await stream.Entered.Task.WaitAsync(TimeSpan.FromSeconds(3)); Assert.False(operation.IsCompleted);
        stream.Release.TrySetResult(); using var response = await operation.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(200, (int)response.StatusCode); Assert.True(stream.Disposed); Assert.Single(f.Handler.Calls);
    }

    [Fact]
    public async Task ActualNonemptyLogsExcludeAllSensitiveCanariesAndExceptionTextAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        foreach (var kind in new[] { "success", "public", "network", "io", "connect-timeout", "malformed" })
        {
            f.Handler.Respond = (_, _) => kind switch
            {
                "network" => throw new HttpRequestException("exception-canary"), "io" => throw new IOException("exception-canary"),
                "connect-timeout" => throw new HttpRequestException("exception-canary", new TimeoutException("nested-canary")),
                "public" => Task.FromResult(AiTutorFactory.Response("{\"error\":{\"code\":\"INVALID_REQUEST\",\"message\":\"message-canary\",\"details\":\"details-canary\"}}", 400)),
                "malformed" => Task.FromResult(AiTutorFactory.Response("malformed-canary")),
                _ => Task.FromResult(AiTutorFactory.Response("{\"answer\":\"answer-canary\",\"steps\":\"steps-canary\",\"points\":\"points-canary\",\"token\":\"token-canary\",\"unknown\":\"response-canary\"}"))
            };
            var context = Context(); context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("{\"subject\":\"subject-canary\",\"question\":\"question-canary\",\"image\":\"data:image/png;base64,image-canary\",\"unknown\":\"unknown-canary\"}"));
            var result = Assert.IsType<ContentResult>(await Service(f).ExecuteAsync(context.Request, true));
            Assert.Equal(kind switch { "success" => 200, "public" => 400, "connect-timeout" => 504, _ => 502 }, result.StatusCode);
        }
        Assert.NotEmpty(f.Logs.Messages); Assert.Contains(f.Logs.Messages, x => x.Contains("AI Tutor request failed"));
        foreach (var canary in new[] { "subject-canary", "question-canary", "image-canary", "unknown-canary", "answer-canary", "steps-canary", "points-canary", "token-canary", "response-canary", "message-canary", "details-canary", "exception-canary", "nested-canary", "malformed-canary", "ai-secret-canary" })
            Assert.DoesNotContain(f.Logs.Messages, x => x.Contains(canary));
        Assert.Equal(6, f.Handler.Calls.Count);
    }

    [Fact]
    public async Task BoundedReaderNeverObservesMoreThanLimitPlusOneAsync()
    {
        using var stream = new RepeatedStream(AiTutorJson.MaxBytes + 1000);
        Assert.Null(await AiTutorJson.ReadAsync(stream, null, CancellationToken.None)); Assert.Equal(AiTutorJson.MaxBytes + 1, stream.ReadBytes);
        using var known = new RepeatedStream(AiTutorJson.MaxBytes + 1000);
        Assert.Null(await AiTutorJson.ReadAsync(known, AiTutorJson.MaxBytes + 1000, CancellationToken.None)); Assert.Equal(0, known.ReadBytes);
    }

    private sealed class RepeatedStream(int length) : Stream
    {
        internal int ReadBytes;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        { var count = Math.Min(buffer.Length, length - ReadBytes); buffer.Span[..count].Fill((byte)'a'); ReadBytes += count; return ValueTask.FromResult(count); }
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] b, int o, int c) => throw new NotSupportedException(); public override void Flush() => throw new NotSupportedException(); public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }

    private sealed class GateStream : Stream
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal bool Disposed; internal bool WrapCancellation; internal byte[] Result = []; private bool read;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (read) return 0; Entered.TrySetResult();
            try { await Release.Task.WaitAsync(ct); }
            catch (OperationCanceledException) { Cancelled.TrySetResult(); if (WrapCancellation) throw new IOException("exception-canary"); throw; }
            Result.CopyTo(buffer); read = true; return Result.Length;
        }
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] b, int o, int c) => throw new NotSupportedException(); public override void Flush() => throw new NotSupportedException(); public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }
}
