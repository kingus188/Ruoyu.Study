using System.Net;
using System.Net.Http.Headers;

namespace Ruoyu.Study.PortalBoundary.Tests;

public sealed class BoundaryBlockedContent : HttpContent
{
    private readonly TaskCompletionSource entered; private readonly TaskCompletionSource canceled;
    public BoundaryBlockedContent(TaskCompletionSource entered, TaskCompletionSource canceled)
    {
        this.entered = entered; this.canceled = canceled;
        Headers.ContentType = new MediaTypeHeaderValue("application/json");
    }
    protected override bool TryComputeLength(out long length) { length = 0; return false; }
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => SerializeToStreamAsync(stream, context, default);
    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken ct)
    {
        entered.TrySetResult();
        try { await Task.Delay(Timeout.InfiniteTimeSpan, ct); }
        finally { if (ct.IsCancellationRequested) canceled.TrySetResult(); }
    }
}
