using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Tests;

internal sealed class TestSourceObjectProtection : ISourceObjectProtection
{
    public Task<bool> DeleteIfUnreferencedAsync(string key, IOssService oss, CancellationToken cancellationToken = default) => oss.DeleteAsync(key);
    public Task<IAsyncDisposable> LockForPublicationAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default) =>
        Task.FromResult<IAsyncDisposable>(new Lease());
    private sealed class Lease : IAsyncDisposable { public ValueTask DisposeAsync() => ValueTask.CompletedTask; }
}
