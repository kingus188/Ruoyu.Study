using System.Net;
using System.Text;

namespace TeacherWebApi.Services;

public sealed class StudentStatisticsHandler(StudentStatisticsBudget budget, ILogger<StudentStatisticsHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using var lease = await budget.TryAcquireAsync(ct).ConfigureAwait(false);
        if (lease is null)
        {
            logger.LogWarning("Student statistics request rejected: request queue budget exhausted");
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("{\"success\":false,\"code\":\"VOCAB_STATISTICS_UNAVAILABLE\"}", Encoding.UTF8, "application/json")
            };
        }
        var response = await base.SendAsync(request, ct).ConfigureAwait(false);
        try
        {
            await response.Content.LoadIntoBufferAsync(ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                logger.LogWarning("Student statistics upstream read failed: StatusCode={StatusCode}", (int)response.StatusCode);
            return response;
        }
        catch { response.Dispose(); throw; }
    }
}
