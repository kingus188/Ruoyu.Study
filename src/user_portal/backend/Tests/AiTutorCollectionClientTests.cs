using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

public sealed class AiTutorCollectionClientTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LostRegistrationResponseQueriesTheSameOperationWithoutRepeatingTheWrite(bool timeout)
    {
        var student = Guid.NewGuid().ToString("D"); Guid original = default; var calls = 0;
        using var handler = new Handler(async (request, ct) =>
        {
            Assert.Null(request.Headers.Authorization); calls++;
            if (calls == 1)
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                using var input = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)); original = input.RootElement.GetProperty("operationId").GetGuid();
                if (timeout) throw new TaskCanceledException("Simulated transport timeout");
                throw new HttpRequestException("Simulated lost response");
            }
            Assert.Equal(HttpMethod.Get, request.Method); Assert.EndsWith(original.ToString("D"), request.RequestUri!.AbsolutePath);
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { success = true, data = new { operationId = original, studentId = student, status = "pending" } }) };
        });
        var client = Client(handler); var context = Context();
        var registered = await client.RegisterAsync(context, new StudentInfo { Id = student }, default);
        Assert.Equal(original, registered); Assert.Equal(2, calls);
    }

    [Fact]
    public async Task CallerCancellationDoesNotStartARecoveryRead()
    {
        var calls = 0; using var cancel = new CancellationTokenSource();
        using var handler = new Handler((_, _) => { calls++; cancel.Cancel(); throw new OperationCanceledException(cancel.Token); });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client(handler).RegisterAsync(Context(), new StudentInfo { Id = Guid.NewGuid().ToString("D") }, cancel.Token));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task RecoveryCannotAcceptAnotherStudentsReceipt()
    {
        Guid id = default; var calls = 0;
        using var handler = new Handler(async (request, ct) =>
        {
            if (++calls == 1) { using var input = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)); id = input.RootElement.GetProperty("operationId").GetGuid(); throw new IOException("Lost"); }
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { success = true, data = new { operationId = id, studentId = Guid.NewGuid(), status = "completed" } }) };
        });
        await Assert.ThrowsAsync<InvalidDataException>(() => Client(handler).RegisterAsync(Context(), new StudentInfo { Id = Guid.NewGuid().ToString("D") }, default));
    }
    [Fact]
    public async Task RegistrationUsesIndependentKeysAndServerDerivedActorOwnerWithoutBearer()
    {
        var student = new StudentInfo { Id = "11111111-1111-4111-8111-111111111111", Grade = 3 };
        using var transport = new Handler(async (request, ct) =>
        {
            Assert.Null(request.Headers.Authorization);
            Assert.Equal("product-fixture", request.Headers.GetValues("X-Emenda-Api-Key").Single());
            Assert.Equal("collection-fixture", request.Headers.GetValues("X-Question-Collection-Key").Single());
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var input = json.RootElement;
            Assert.Equal("account-canary", input.GetProperty("actorId").GetString());
            Assert.Equal(student.Id, input.GetProperty("studentId").GetString());
            Assert.Equal(AiTutorStudentContext.Owner(student), input.GetProperty("ownerId").GetString());
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { success = true, data = new { operationId = input.GetProperty("operationId").GetGuid() } }) };
        });
        using var handler = new Ruoyu.Study.MistakeBff.HttpClients.MistakeApiKeyHandler("product-fixture") { InnerHandler = transport };
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient("AiTutorCollection")).Returns(() =>
        {
            var client = new HttpClient(handler, false) { BaseAddress = new Uri("https://emenda.invalid/") };
            client.DefaultRequestHeaders.Add("X-Question-Collection-Key", "collection-fixture");
            return client;
        });
        var context = Context(); context.Request.Headers["X-Emenda-Api-Key"] = "browser-product";
        context.Request.Headers["X-Question-Collection-Key"] = "browser-collection";
        await new AiTutorCollectionClient(factory.Object).RegisterAsync(context, student, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnalysisAcknowledgesConditionalSaveWithoutInventingSuccess(bool saved)
    {
        using var handler = new Handler(async (request, ct) =>
        {
            Assert.Null(request.Headers.Authorization);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal("account-canary", body.RootElement.GetProperty("actorId").GetString());
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { success = true, data = new { saved } }) };
        });
        var input = JsonSerializer.SerializeToElement(new { evidenceHash = new string('a', 64), version = 1, model = "high", content = "Evidence-bound explanation" });
        var result = await Client(handler).SaveAnalysisAsync(Context(), Guid.NewGuid().ToString("D"), Guid.NewGuid(), input, default);
        Assert.Equal(saved, JsonSerializer.SerializeToElement(result).GetProperty("saved").GetBoolean());
    }

    [Theory]
    [InlineData(403, 404)]
    [InlineData(404, 404)]
    [InlineData(503, 502)]
    public async Task EmptyOrNonJsonFailuresAreClassifiedBeforeBodyValidation(int status, int expected)
    {
        foreach (var content in new HttpContent?[] { null, new StringContent("private upstream html") })
        {
            using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = content }));
            var error = await Assert.ThrowsAsync<AiTutorCollectionException>(() => Client(handler).StatusAsync(Context(), Guid.NewGuid().ToString("D"), Guid.NewGuid(), default));
            Assert.Equal(expected, error.StatusCode);
            Assert.DoesNotContain("private", error.Message);
        }
    }

    [Fact]
    public async Task StaleAnalysisPreservesEvidenceChangedEvenWithEmptyConflictBody()
    {
        using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)));
        var input = JsonSerializer.SerializeToElement(new { evidenceHash = new string('a', 64), version = 1, model = "high", content = "Explanation" });
        var error = await Assert.ThrowsAsync<AiTutorCollectionException>(() => Client(handler).SaveAnalysisAsync(Context(), Guid.NewGuid().ToString("D"), Guid.NewGuid(), input, default));
        Assert.Equal(409, error.StatusCode); Assert.Equal("EVIDENCE_CHANGED", error.Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BodyReadHonorsServiceDeadlineAndCallerCancellationAfterHeaders(bool callerCancels)
    {
        using var stalled = new StalledStream();
        using var handler = new Handler((_, _) =>
        {
            var content = new StreamContent(stalled); content.Headers.ContentType = new("application/json");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var cancellation = new CancellationTokenSource();
        var client = Client(handler, callerCancels ? TimeSpan.FromSeconds(10) : TimeSpan.FromMilliseconds(100));
        var pending = client.StatusAsync(Context(), Guid.NewGuid().ToString("D"), Guid.NewGuid(), cancellation.Token);
        await stalled.Entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
        if (callerCancels) cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.True(stalled.Cancelled);
    }

    private sealed class StalledStream : Stream
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal bool Cancelled { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            Entered.TrySetResult();
            try { await Task.Delay(Timeout.Infinite, ct); return 0; }
            catch (OperationCanceledException) { Cancelled = true; throw; }
        }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static DefaultHttpContext Context() { var result = new DefaultHttpContext { User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity([new System.Security.Claims.Claim("sub", "account-canary")], "fixture")) }; result.Request.Headers.Authorization = "Bearer fixture"; return result; }
    private static AiTutorCollectionClient Client(HttpMessageHandler handler, TimeSpan? timeout = null)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient("AiTutorCollection")).Returns(() => new HttpClient(handler, false) { BaseAddress = new Uri("https://mistake.invalid/") });
        return new(factory.Object) { OperationTimeout = timeout ?? TimeSpan.FromSeconds(10) };
    }
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => respond(request, ct);
    }
}
