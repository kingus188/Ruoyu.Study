using System.Net;
using System.Net.Http.Json;

namespace WebApi.Tests;

internal sealed class LearnerMembershipHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = JsonContent.Create(new { isTeacher = false }) });
    }
}
