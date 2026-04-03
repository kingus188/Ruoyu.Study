using Grpc.Core;

namespace Ruoyu.Study.Library.TestClient;

public interface ILibraryGrpcClientFactory
{
    T Get<T>(string name) where T : ClientBase;
}
