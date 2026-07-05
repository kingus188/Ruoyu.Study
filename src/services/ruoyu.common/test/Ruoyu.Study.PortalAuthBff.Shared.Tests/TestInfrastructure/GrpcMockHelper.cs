using Grpc.Core;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;

/// <summary>
/// Helper to build an <see cref="AsyncUnaryCall{TResponse}"/> from a plain
/// response object so gRPC client mocks can return canned data in tests.
/// </summary>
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
}
