using Ruoyu.Study.PortalAuthBff.Shared;
using WebApi.Services;

namespace WebApi.Controllers;

public sealed class AnalysisReportsController(
    StudentAuthorizationService authorization, IHttpClientFactory clients, IConfiguration config)
    : AnalysisReportsControllerBase(clients, config, "student")
{
    protected override async Task<bool> MayReadAsync(Guid student, int? subject, CancellationToken ct) =>
        Guid.TryParse(await authorization.ValidateAsync(User, student.ToString("D"), ct), out var verified) && verified == student;
}
