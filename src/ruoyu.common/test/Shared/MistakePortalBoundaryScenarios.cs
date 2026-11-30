using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
#if !BOUNDARY_USER
using Ruoyu.Study.MistakeReviewBff.Shared;
#endif
using Xunit;

namespace Ruoyu.Study.PortalBoundary.Tests;

// Source-linked into the existing test projects; no new dependency or test host protocol.
public abstract class MistakePortalBoundaryScenarios
{
    protected abstract bool IsUser { get; }
    protected abstract BoundarySession Open(MistakeBoundaryWire wire);
    private IEnumerable<string> Actions => IsUser
        ? new[] { "list", "detail", "delete", "image" }
        : new[] { "list", "detail", "reanalyze", "jobs", "active-jobs", "image" };

    [Fact]
    public async Task EveryActualActionUsesSafeFailureStatusAndStopsTheFlowAsync()
    {
        var wire = new MistakeBoundaryWire(); using var session = Open(wire);
        foreach (var action in Actions)
        foreach (var fault in new[] { "transport", "schema", "media", "empty", "401", "403", "429", "500", "302", "400", "409", "problem", "timeout" })
        foreach (var at in new[] { 1, 2 }.Where(at => at == 1 || at == 2 && action is ("delete" or "reanalyze")))
        {
            wire.Reset(fault, at); session.Student.Invocations.Clear(); session.Logs.Entries.Clear();
            using var response = await SendAsync(session.Client, action);
            Assert.Equal(fault == "400" ? 400 : fault == "409" ? 409 : 502, (int)response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain(MistakeBoundaryWire.Canary, body + string.Join("", session.Logs.Entries));
            Assert.Empty(session.Logs.Exceptions); Assert.Empty(session.Student.Invocations);
            Assert.Equal(at, wire.Calls); Assert.True(wire.UnsafeCalls <= 1);
            Assert.DoesNotContain("\"success\":true", body);
        }
    }

    [Fact]
    public async Task EveryActualActionPropagatesRequestAbortedDuringSendAndReadAsync()
    {
        var wire = new MistakeBoundaryWire(); using var session = Open(wire);
        foreach (var action in Actions)
        foreach (var phase in new[] { "cancel-send", "cancel-read" })
        foreach (var at in new[] { 1, 2 }.Where(at => at == 1 || at == 2 && action is ("delete" or "reanalyze")))
        {
            wire.Reset(phase, at); session.Student.Invocations.Clear();
            using var caller = new CancellationTokenSource();
            var pending = SendAsync(session.Client, action, caller.Token);
            await wire.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); caller.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            await wire.Canceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(at, wire.Calls); Assert.Empty(session.Student.Invocations);
        }
    }

    [Fact]
    public async Task EveryActualActionHonorsAlreadyCanceledRequestAbortedBeforeIoAsync()
    {
        var wire = new MistakeBoundaryWire(); using var session = Open(wire);
        foreach (var action in Actions)
        {
            wire.Reset("transport", 1); session.Student.Invocations.Clear();
            // The request enters MVC with an already canceled server RequestAborted.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SendAsync(session.Client, action, preCanceled: true));
            Assert.Equal(0, wire.Calls); Assert.Empty(session.Student.Invocations);
        }
    }

    [Fact]
    public async Task LegalEmptyDetail404FalseAndRedirectKeepTheirShapesAsync()
    {
        var wire = new MistakeBoundaryWire(); using var session = Open(wire);
        wire.Reset("success", int.MaxValue);
        using (var list = await SendAsync(session.Client, "list"))
        {
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            Assert.Contains("\"success\":true", await list.Content.ReadAsStringAsync());
        }
        wire.Reset("404", 1);
        using (var detail = await SendAsync(session.Client, "detail"))
            Assert.Equal(IsUser ? HttpStatusCode.OK : HttpStatusCode.NotFound, detail.StatusCode);
        wire.Reset("success", int.MaxValue);
        using (var image = await SendAsync(session.Client, "image"))
        {
            Assert.Equal(HttpStatusCode.Found, image.StatusCode);
            Assert.Equal("https://oss.example.invalid/safe", image.Headers.Location!.AbsoluteUri);
        }
        wire.Reset("empty-presign", int.MaxValue);
        using (var image = await SendAsync(session.Client, "image")) Assert.Equal(HttpStatusCode.NotFound, image.StatusCode);
        if (!IsUser) return; // Only the User Portal deletes mistakes.
        wire.Reset("false", int.MaxValue);
        using var falseResult = await SendAsync(session.Client, "delete");
        Assert.Equal(HttpStatusCode.OK, falseResult.StatusCode);
        Assert.Contains("\"success\":false", await falseResult.Content.ReadAsStringAsync());
        Assert.Empty(session.Student.Invocations);
    }

    [Fact]
    public async Task ConfirmedDeleteNeverContinuesIntoWritesAsync()
    {
        if (!IsUser) return; // Only the User Portal deletes mistakes.
        var wire = new MistakeBoundaryWire(); using var session = Open(wire);
        wire.Reset("confirmed", int.MaxValue);
        using var response = await SendAsync(session.Client, "delete");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, wire.Calls); Assert.Equal(0, wire.UnsafeCalls); Assert.Empty(session.Student.Invocations);
    }

    [Fact]
    public async Task ActualConcurrentRequestsKeepSuccessFailureAndCancellationSeparateAsync()
    {
        var wire = new MistakeBoundaryWire(); using var session = Open(wire);
        wire.Reset("concurrent", int.MaxValue);
        await Task.WhenAll(Enumerable.Range(0, 30).Select(async i =>
        {
            var ct = i % 3 == 2 ? new CancellationToken(true) : default;
            var task = session.Client.GetAsync("/api/mistake/list?studentId=" + (i % 3 == 1 ? "bad" : "good"), ct);
            if (i % 3 == 2) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
            else
            {
                using var response = await task; Assert.Equal(i % 3 == 1 ? 502 : 200, (int)response.StatusCode);
                Assert.DoesNotContain(MistakeBoundaryWire.Canary, await response.Content.ReadAsStringAsync());
            }
        }));
        Assert.Equal(20, wire.Calls); Assert.Empty(session.Student.Invocations);
    }

    [Fact]
    public async Task ActualDeleteWireDisconnectDoesNotReplayOrContinueStudentWritesAsync()
    {
        if (!IsUser) return; // Only the User Portal deletes mistakes.
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); listener.Start();
        try
        {
            var endpoint = (IPEndPoint)listener.LocalEndpoint;
            var wire = new MistakeBoundaryWire { DeleteEndpoint = new Uri($"http://127.0.0.1:{endpoint.Port}/api/mistakes/item") };
            using var session = Open(wire); wire.Reset("success", int.MaxValue);
            var server = Task.Run(async () =>
            {
                using var socket = await listener.AcceptTcpClientAsync(); using var stream = socket.GetStream();
                var buffer = new byte[4096]; var text = "";
                while (!text.Contains("\r\n\r\n")) { var read = await stream.ReadAsync(buffer); Assert.True(read > 0); text += Encoding.ASCII.GetString(buffer, 0, read); }
                Assert.StartsWith("DELETE ", text);
                var length = text.Split("\r\n").SingleOrDefault(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
                if (length != null) Assert.Equal("0", length.Split(':', 2)[1].Trim());
                Assert.DoesNotContain("Transfer-Encoding:", text, StringComparison.OrdinalIgnoreCase);
            });
            using var response = await SendAsync(session.Client, "delete");
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode); await server.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(listener.Pending()); Assert.Equal(1, wire.UnsafeCalls); Assert.Equal(2, wire.Calls); Assert.Empty(session.Student.Invocations);
            Assert.DoesNotContain("未提交", await response.Content.ReadAsStringAsync());
        }
        finally { listener.Stop(); }
    }

    protected static void ConfigureBoundary(IServiceCollection services, MistakeBoundaryWire wire, Mock<IStudentHttpClient> student, BoundaryLogCapture logs, bool sharedHost)
    {
        services.RemoveAll<IMistakeHttpClient>();
        if (sharedHost) services.AddMistakeHttpClient("https://mistake.fixture.invalid");
        services.AddHttpClient<IMistakeHttpClient, MistakeHttpClient>().ConfigurePrimaryHttpMessageHandler(() => wire);
        services.RemoveAll<IStudentHttpClient>(); services.AddSingleton(student.Object);
#if !BOUNDARY_USER
        var resolver = new Mock<ISubjectResolver>(); resolver.Setup(r => r.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns(new List<int> { 1, 2 });
        services.RemoveAll<ISubjectResolver>(); services.AddSingleton(resolver.Object);
#endif
        services.AddSingleton<IStartupFilter, BoundaryAbortFilter>();
        services.AddLogging(b => b.AddProvider(logs));
    }

    protected static string Token()
    {
        var token = new JwtSecurityToken("QuantumZhou.Identity", "QuantumZhou.microservices",
            new[] { new Claim(ClaimTypes.NameIdentifier, "actor"), new Claim("sub", "actor"), new Claim("role", "teacher") },
            expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes("a-very-long-secret-key-for-testing-purposes-only")), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string action, CancellationToken ct = default, bool preCanceled = false)
    {
        var path = action switch
        {
            "list" => "/api/mistake/list?studentId=student", "detail" or "delete" => "/api/mistake/10000000-0000-0000-0000-000000000001",
            "reanalyze" => "/api/mistake/10000000-0000-0000-0000-000000000001/reanalyze?studentId=student", "jobs" => "/api/mistake/reanalyze/jobs?ids=job",
            "active-jobs" => "/api/mistake/reanalyze/active-jobs", "image" => "/api/image?path=mistakes/safe.png",
            _ => "/api/mistake/" + action
        };
        var method = action == "delete" ? HttpMethod.Delete : action == "reanalyze" ? HttpMethod.Post : HttpMethod.Get;
        var request = new HttpRequestMessage(method, path);
        if (method == HttpMethod.Post)
            request.Content = JsonContent.Create(new { teacherDescription = "Reason" });
        if (preCanceled) request.Headers.Add("X-Boundary-Precancel", "true");
        return client.SendAsync(request, ct);
    }
}
