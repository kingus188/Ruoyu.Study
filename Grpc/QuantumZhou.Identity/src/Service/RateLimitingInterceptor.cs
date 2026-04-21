using System.Threading.RateLimiting;
using Grpc.Core;
using Grpc.Core.Interceptors;

namespace QuantumZhou.Identity.Service;

public class RateLimitingInterceptor : Interceptor
{
    private readonly RateLimiter _rateLimiter;

    public RateLimitingInterceptor()
    {
        _rateLimiter = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0
        });
    }

    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        var lease = await _rateLimiter.AcquireAsync(permitCount: 1, context.CancellationToken);
        if (!lease.IsAcquired)
        {
            throw new RpcException(new Status(StatusCode.ResourceExhausted, "Rate limit exceeded. Please try again later."));
        }

        try
        {
            return await continuation(request, context);
        }
        finally
        {
            lease.Dispose();
        }
    }
}
