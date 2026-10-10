using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ruoyu.Study.Mistake.Service.Tests;

// A timing gate around the actual S3 server: every unblocked request and byte is forwarded.
internal sealed class LegacyS3Proxy : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly HttpClient _client = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });
    internal Action? ReleaseWaiters { get; set; }
    internal Func<HttpContext, Task>? BeforeRequest { get; set; }
    internal bool CompleteAbortedCopy { get; set; }
    internal string Endpoint { get; private set; } = "";
    private LegacyS3Proxy(WebApplication app) { _app = app; }
    internal static async Task<LegacyS3Proxy> StartAsync(string target)
    {
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        var proxy = new LegacyS3Proxy(builder.Build());
        proxy._app.Run(async context =>
        {
            byte[]? copyBytes = null;
            var copy = IsReturnCopy(context);
            if (copy)
            {
                using var buffer = new MemoryStream();
                await context.Request.Body.CopyToAsync(buffer, context.RequestAborted);
                copyBytes = buffer.ToArray();
            }
            if (proxy.BeforeRequest is not null) await proxy.BeforeRequest(context);
            using var request = new HttpRequestMessage(new HttpMethod(context.Request.Method), "http://" + target + context.Request.Path + context.Request.QueryString);
            if (copyBytes is not null) request.Content = new ByteArrayContent(copyBytes);
            else if (context.Request.ContentLength > 0 || context.Request.Headers.ContainsKey("Transfer-Encoding")) request.Content = new StreamContent(context.Request.Body);
            foreach (var header in context.Request.Headers)
                if (!request.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray())) request.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
            var cancellation = proxy.CompleteAbortedCopy && copy ? CancellationToken.None : context.RequestAborted;
            using var response = await proxy._client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
            if (context.RequestAborted.IsCancellationRequested) return;
            context.Response.StatusCode = (int)response.StatusCode;
            foreach (var header in response.Headers.Concat(response.Content.Headers)) context.Response.Headers[header.Key] = header.Value.ToArray();
            context.Response.Headers.Remove("transfer-encoding");
            await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
        });
        await proxy._app.StartAsync();
        proxy.Endpoint = new Uri(proxy._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()).Authority;
        return proxy;
    }
    internal static bool IsReturnCopy(HttpContext context) => context.Request.Method == "PUT" && context.Request.Path.Value!.Contains("/uploads/mistake-returns/", StringComparison.Ordinal);
    public async ValueTask DisposeAsync() { ReleaseWaiters?.Invoke(); await _app.DisposeAsync(); _client.Dispose(); }
}
