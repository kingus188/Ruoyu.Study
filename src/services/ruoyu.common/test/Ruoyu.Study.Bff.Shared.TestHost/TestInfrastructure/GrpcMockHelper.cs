using Grpc.Core;

namespace Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure;

public static class GrpcMockHelper
{
    public static AsyncUnaryCall<TResponse> CreateAsyncUnaryCall<TResponse>(TResponse response)
    {
        return new AsyncUnaryCall<TResponse>(
            Task.FromResult(response),
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { });
    }

    /// <summary>
    /// Creates an AsyncUnaryCall that throws RpcException with the specified status when awaited.
    /// Used to simulate gRPC error responses (e.g., NotFound, Unavailable).
    /// </summary>
    public static AsyncUnaryCall<TResponse> CreateAsyncUnaryCall<TResponse>(TResponse response, Status status)
    {
        var tcs = new TaskCompletionSource<TResponse>();
        if (status.StatusCode == StatusCode.OK)
        {
            tcs.SetResult(response!);
        }
        else
        {
            tcs.SetException(new RpcException(status));
        }

        return new AsyncUnaryCall<TResponse>(
            tcs.Task,
            Task.FromResult(new Metadata()),
            () => status,
            () => new Metadata(),
            () => { });
    }
}
