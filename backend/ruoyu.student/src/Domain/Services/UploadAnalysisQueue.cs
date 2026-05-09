using System.Threading.Channels;
using System.Threading.Tasks;

namespace Ruoyu.Study.Student.Domain.Services;

public interface IUploadAnalysisQueue
{
    bool Enqueue(Guid recordId);
    ValueTask<Guid> DequeueAsync(System.Threading.CancellationToken cancellationToken);
}

public class UploadAnalysisQueue : IUploadAnalysisQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false
    });

    public bool Enqueue(Guid recordId)
    {
        return _channel.Writer.TryWrite(recordId);
    }

    public ValueTask<Guid> DequeueAsync(System.Threading.CancellationToken cancellationToken)
    {
        return _channel.Reader.ReadAsync(cancellationToken);
    }
}
