using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace Ruoyu.Study.PortalBoundary.Tests;

public sealed class BoundarySession(HttpClient client, IDisposable factory, Mock<IStudentHttpClient> student, BoundaryLogCapture logs) : IDisposable
{
    public HttpClient Client { get; } = client; public Mock<IStudentHttpClient> Student { get; } = student; public BoundaryLogCapture Logs { get; } = logs;
    public void Dispose() { Client.Dispose(); factory.Dispose(); }
}
